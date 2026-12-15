using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Pen.Core;
using System.IO.Compression;
using WinPenKit.Diagnostics;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    private sealed partial class Page
    {
        public string? Path,Backup;
        public AtomicFile.Stamp? Stamp;
        public Document? LastSnapshot;
        public bool Saving;
        public long LastSeen=-1,BackedUp=-1,Changed,LastWrite=Environment.TickCount64;
        public readonly SemaphoreSlim Writer=new(1);
    }
    private readonly MenuItem recent=new(){Header="Open recent"};
    private readonly List<string> history=[];
    private readonly HashSet<string> writing=new(StringComparer.OrdinalIgnoreCase);
    private static string StorageRoot=>Path.GetDirectoryName(Preference)!;
    private static string RecentFile=>Path.Combine(StorageRoot,"recent.txt");
    private RecoveryStore? store;
    private readonly DispatcherTimer backupTimer=new(){Interval=TimeSpan.FromSeconds(1)};
    private static bool Same(string? path,string? other)=>string.Equals(path,other,StringComparison.OrdinalIgnoreCase);
    private void StorageCommands(MenuItem file)
    {
        Register("save","Save","Ctrl+S",async ()=>{if(front!=null)await SavePage(front,false);});
        Register("saveAs","Save as…","Ctrl+Shift+S",async ()=>{if(front!=null)await SavePage(front,true);});
        file.Items.Add(recent);file.Items.Add(CommandItem("save"));file.Items.Add(CommandItem("saveAs"));
    }
    private void SetupStorage(MenuItem help)
    {
        help.Items.Add(Item("Storage",async ()=>{
            var drive=new DriveInfo(Path.GetPathRoot(StorageRoot)!);
            var total=Directory.EnumerateFiles(StorageRoot,"*.ora",SearchOption.AllDirectories).Sum(f=>new FileInfo(f).Length);
            await Dialog("Recovery storage",new TextBlock{Text=$"{StorageRoot}\nSnapshots {total/1048576d:F1} MB · free {drive.AvailableFreeSpace/1048576} MB"}).ShowDialog(this);
        }));
        if(testing)return;
        Opened+=async (_,_)=>{
            try
            {
                store=new(Path.Combine(StorageRoot,"Recovery"));
                backupTimer.Tick+=(_,_)=>BackupPages();backupTimer.Start();
                if(File.Exists(RecentFile))history.AddRange(File.ReadLines(RecentFile).Take(10));
                RecentMenu();await RecoveryDialog(store.Candidates().ToArray());
            }
            catch(Exception ex){notice.Text="Recovery storage: "+ex.Message;}
        };
        Closed+=(_,_)=>{backupTimer.Stop();store?.Dispose();};
    }

    private static Image PreviewFile(string path)
    {
        var image=new Image{Width=44,Height=32};
        try
        {
            using var z=ZipFile.OpenRead(path);
            if(z.GetEntry("Thumbnails/thumbnail.png") is {Length:>0 and <1048576} e)
            {
                using var input=e.Open();var bytes=new byte[e.Length];input.ReadExactly(bytes);
                Png.Read(bytes,65536);
                image.Source=new Bitmap(new MemoryStream(bytes));
            }
        }
        catch(Exception){ /* The full open command reports missing or corrupt files. */ }
        return image;
    }
    private void RecentMenu(string? path=null)
    {
        if(testing)return;
        if(path!=null)
        {
            history.RemoveAll(f=>Same(f,path));history.Insert(0,path);
            if(history.Count>10)history.RemoveAt(10);
            try {File.WriteAllLines(RecentFile,history);}catch(IOException ex){notice.Text=ex.Message;}
        }
        recent.Items.Clear();recent.IsEnabled=history.Count>0;
        foreach(var f in history)
        {
            var item=Item(Path.GetFileName(f),async ()=>await OpenPage(false,f));
            item.Icon=PreviewFile(f);ToolTip.SetTip(item,f);recent.Items.Add(item);
        }
    }
    private async Task OpenArchive(string path,bool recovery=false)
    {
        path=Path.GetFullPath(path);
        if(pages.FirstOrDefault(p=>Same(p.Path,path)) is {} existing){SwitchTo(existing);return;}
        var warnings=new List<string>();
        var stamp=AtomicFile.Version(path);
        var free=Limit-Used;
        notice.Text="Opening "+Path.GetFileName(path);
        var data=await Task.Run(()=>{
            using var file=File.OpenRead(path);
            #if STAGE5A
            return Document.ReadOra(file,free,warnings);
#else
            return Document.ReadOra(file,free,warnings,vectors:false);
#endif
        });
        if(pages.Any(p=>Same(p.Path,path)) || writing.Contains(path))return;
        var page=new Page(recovery?"Recovered "+Path.GetFileNameWithoutExtension(path).Substring(33):Path.GetFileName(path),data,new());
        if(recovery){page.Saved=-1;page.Backup=path;}
        else {page.Path=path;page.Stamp=stamp;}
        InsertPage(page);
        if(front!=page)return;
        if(!recovery)RecentMenu(path);
        else if(store!=null)
        {
            var live=store.Allocate(page.Name);
            File.Move(path,live);
            page.Backup=live;page.BackedUp=page.Data.StateId;
        }
        notice.Text=string.Join(" · ",warnings.Distinct());
    }

    private static void Forget(Page p)
    {
        if(p.Backup==null)return;
        try{File.Delete(p.Backup);p.Backup=null;p.BackedUp=-1;}
        catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){ /* Keep the last complete backup if deletion is blocked. */ }
    }

    private async Task<bool> SavePage(Page p,bool choose,bool backup=false,string? testPath=null)
    {
        await p.Writer.WaitAsync();
        string? destination=null;
        try
        {
            if(!pages.Contains(p) || p.Data.Active || front==p && Busy)return false;
            p.Saving=true;
            var path=testPath??(backup?p.Backup??store!.Allocate(p.Name):choose?null:p.Path);
            if(path==null)
            {
                var file=await StorageProvider.SaveFilePickerAsync(new(){Title="Save layered painting",DefaultExtension="ora",
                    SuggestedFileName=Path.GetFileNameWithoutExtension(p.Name)+".ora",FileTypeChoices=[new("OpenRaster"){Patterns=["*.ora"]}]});
                if(file==null)return false;
                path=file.TryGetLocalPath()??throw new IOException("Choose a local folder.");
                if(!path.EndsWith(".ora",StringComparison.OrdinalIgnoreCase))throw new IOException("Save with the .ora extension.");
            }
            if(pages.Any(q=>q!=p && Same(q.Path,path)) || !writing.Add(path))throw new IOException("This file is already open or being written.");
            destination=path;
            var expected=Same(path,p.Path)?p.Stamp:AtomicFile.Version(path);
            var id=p.Data.StateId;
            var snapshot=p.Data.Snapshot(p.LastSnapshot);
            var progress=new Progress<int>(v=>{if(!backup && p.Saving)status.Text=$"Saving {Path.GetFileName(path)}… {v}%";});
            await Task.Run(()=>AtomicFile.Write(path,expected,s=>snapshot.WriteOra(s,((IProgress<int>)progress).Report)));
            p.LastSnapshot=snapshot;
            if(backup)
            {
                p.Backup=path;p.BackedUp=id;p.LastWrite=Environment.TickCount64;
                if(!p.Dirty)Forget(p);
            }
            else
            {
                p.Path=path;p.Stamp=AtomicFile.Version(path);p.Saved=id;p.Name=Path.GetFileName(path);
                Forget(p);
                RefreshTabs(true);RecentMenu(path);notice.Text="Saved "+p.Name;
            }
            return true;
        }
        catch(Exception ex){notice.Text=(backup?"Recovery failed. ":"Save failed. ")+ex.Message;return false;}
        finally
        {
            if(destination!=null)writing.Remove(destination);
            p.Saving=false;p.Writer.Release();UpdateStatus();
        }
    }

    private void BackupPages()
    {
        var now=Environment.TickCount64;
        foreach(var p in pages)
        {
            if(p.Saving || p.Data.Active || front==p && Busy)continue;
            if(!p.Dirty){Forget(p);continue;}
            if(p.LastSeen!=p.Data.StateId){p.LastSeen=p.Data.StateId;p.Changed=now;}
            if(p.BackedUp!=p.LastSeen && (now-p.Changed>=3000 || now-p.LastWrite>=60000))
                _=SavePage(p,false,true);
        }
    }

    private async Task RecoveryDialog(string[] files)
    {
        if(files.Length==0)return;
        var form=new StackPanel{Spacing=6};
        var dialog=Dialog("Recover paintings",form);
        var entries=new StackPanel();
        var selected=new List<(CheckBox,string)>();
        foreach(string path in files)
        {
            var row=Row();
            var box=new CheckBox{IsChecked=true,Content=Path.GetFileNameWithoutExtension(path).Substring(33)+" · "+File.GetLastWriteTime(path)};
            row.Children.Add(PreviewFile(path));row.Children.Add(box);entries.Children.Add(row);selected.Add((box,path));
        }
        form.Children.Add(new ScrollViewer{Content=entries,MaxHeight=390,MaxWidth=600});
        var actions=Row();form.Children.Add(actions);
        actions.Children.Add(ButtonFor("Recover selected","Recover",()=>dialog.Close(1)));
        actions.Children.Add(ButtonFor("Discard all…","Confirm discard",()=>dialog.Close(2)));
        actions.Children.Add(ButtonFor("Later","Leave snapshots intact",()=>dialog.Close(0)));
        int result=await dialog.ShowDialog<int>(this);
        if(result==1)
        {
            foreach(var (check,path) in selected)if(check.IsChecked==true)
                try{await OpenArchive(path,true);}catch(Exception ex){notice.Text=ex.Message;}
        }
        if(result==2)
        {
            var row=Row();var confirm=Dialog("Permanently discard recovery copies?",row);
            row.Children.Add(ButtonFor("Discard","Delete snapshots",()=>confirm.Close(true)));
            row.Children.Add(ButtonFor("Cancel","Keep snapshots",()=>confirm.Close(false)));
            if(await confirm.ShowDialog<bool>(this))foreach(string path in files)File.Delete(path);
        }
    }

    private async Task CheckStorage(SelfTest test)
    {
        var dir=Directory.CreateTempSubdirectory();
        try
        {
            var p=new Page("Sketch",new Document(81,62),new());InsertPage(p);
            var path=Path.Combine(dir.FullName,"test.ora");
            p.Data.Rename(p.Data.Current,"Ink");
            var pending=SavePage(p,false,false,path);
            p.Data.Rename(p.Data.Current,"Later");
            bool saved=await pending;
            test.Check("ORA.Concurrent",saved && p.Dirty,"painting after capture stays dirty");
            p.Data.Undo();await OpenArchive(path);
            test.Check("ORA.Saved",front==p && !p.Dirty,"undo and duplicate open");
            await ClosePage(p);await OpenArchive(path);
            test.Check("ORA.Open",Doc.Current.Name=="Ink" && !front!.Dirty,"read from disk");
            await ClosePage(front!);
            await CheckCrash(test);
        }
        finally{dir.Delete(true);}
    }
}
