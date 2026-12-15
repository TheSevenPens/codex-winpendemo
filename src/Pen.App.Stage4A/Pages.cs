using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Pen.Core;
using Pen.Interaction;
using WinPenKit.Diagnostics;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    private sealed partial class Page(string name,Document data,View view)
    {
        public string Name=name;
        public readonly Document Data=data;
        public readonly View View=view;
        public long Saved=0;
        public bool Dirty=>Data.StateId!=Saved;
        public string Caption=>Name+(Dirty?" •":"");
        public double W,H;
        public double X=double.NaN,Y=double.NaN;
    }

    private const long Limit=2048L*1024*1024;
    private readonly List<Page> pages=[];
    private Page? front;
    private readonly StackPanel tabRow=Row(),empty=Row();
    private readonly ScrollViewer scroller=new(){HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
    private readonly List<MenuItem> fileItems=[];
    private int untitled=1;
    private long Used=>pages.Sum(p=>p.Data.Memory);
    private bool Fits(int w,int h,int count)=>w is >0 and <=16384 && h is >0 and <=16384 && 4L*w*h*count<=Limit-Used;
    private bool Busy=>painter.Swipe.Count!=0 || Doc.Active || mouseDown || mouseQueue.Count!=0 || floating!=null || regionDown;
    private void AddPaint(bool duplicate)
    {
        long size=duplicate?Doc.Layers.Where(l=>l==Doc.Current || l.Inside(Doc.Current)).Sum(l=>4L*l.Pixels.Length+(l.Mask?.Length??0)):4L*Doc.Width*Doc.Height;
        if(Used+size>Limit){notice.Text="Not enough space for another layer.";return;}
        if(duplicate)Edit(Doc.Duplicate);else Edit(()=>Doc.Add());
    }

    private void PageCommands(MenuItem file)
    {
        Register("newPage","New…","Ctrl+N",NewPage);
        Register("openPage","Open…","Ctrl+O",async ()=>await OpenPage(false));
        Register("closePage","Close","Ctrl+W",async ()=>{if(front!=null)await ClosePage(front);});
        file.Items.Add(CommandItem("newPage"));
        file.Items.Add(CommandItem("openPage"));
#if STAGE4B
        StorageCommands(file);
#endif
        file.Items.Add(CommandItem("closePage"));
    }

    private void SetupPages(MenuItem view,MenuItem help)
    {
        Register("nextPage","Next document","Ctrl+Tab",()=>Cycle(1));
        Register("prevPage","Previous document","Ctrl+Shift+Tab",()=>Cycle(-1));
        view.Items.Add(CommandItem("nextPage"));view.Items.Add(CommandItem("prevPage"));
        var bar=new DockPanel();
        var more=ButtonFor("▾","All documents",()=>{});
        more.Click+=(_,_)=>{
            var popup=new ContextMenu();
            foreach(var p in pages)popup.Items.Add(Item(p.Caption,()=>SwitchTo(p)));
            popup.Open(more);
        };
        scroller.ScrollChanged+=(_,_)=>more.IsVisible=scroller.Extent.Width>scroller.Viewport.Width;
        more.IsVisible=false;
        DockPanel.SetDock(more,Dock.Right);bar.Children.Add(more);
        var add=Icon("+","newPage");DockPanel.SetDock(add,Dock.Right);bar.Children.Add(add);
        scroller.Content=tabRow;bar.Children.Add(scroller);tabs.Child=bar;
        empty.Children.Add(Icon("New…","newPage"));empty.Children.Add(Icon("Open image…","openPage"));
        empty.HorizontalAlignment=HorizontalAlignment.Center;empty.IsVisible=false;Put(empty,1,2);
        pages.Add(front=new("Untitled 1",Doc,board.View));
        var file=(MenuItem)menu.Items[0]!;
        fileItems.AddRange(file.Items.OfType<MenuItem>().Where(i=>i.Header?.ToString() is "Close" or "Import layer…" or "Export flat PNG (layers lost)" or "Save" or "Save as…"));
        RefreshTabs(true);
        DropFiles(board,false);DropFiles(layers,true);
#if STAGE4B
        SetupStorage(help);
#endif
    }

    private void Cycle(int direction)
    {
        if(front!=null)SwitchTo(pages[(pages.IndexOf(front)+direction+pages.Count)%pages.Count]);
    }
    private long lastState=-1;
    private void RefreshTabs(bool force=false)
    {
        if(!force && (front==null || lastState==Doc.StateId))return;
        lastState=Doc.StateId;
        while(Used>Limit && pages.MinBy(p=>p.Data.Oldest)?.Data is {} d && d.Oldest<long.MaxValue)d.Trim();
        Title=front==null?"Pen painter":front.Caption+" · Pen painter";
        tabRow.Children.Clear();
        foreach(var p in pages)
        {
            var row=Row();
            var label=ButtonFor(p.Caption,p.Caption,()=>SwitchTo(p));label.MaxWidth=175;
            var close=ButtonFor("×","Close "+p.Name,async ()=>await ClosePage(p));
            label.Background=close.Background=Brushes.Transparent;
            row.Children.Add(label);row.Children.Add(close);
            if(p==front)
            {
                row.Background=root.Background;label.FontWeight=FontWeight.SemiBold;
                Dispatcher.UIThread.Post(()=>row.BringIntoView());
            }
            tabRow.Children.Add(row);
        }
        bool on=front!=null;
        empty.IsVisible=!on;dock.IsEnabled=layers.IsEnabled=layerActions.IsEnabled=board.IsVisible=overlay.IsVisible=status.IsEnabled=on;
        foreach(var item in menu.Items.OfType<MenuItem>().Skip(1))item.IsEnabled=on || item.Header?.ToString()=="_Help";
        foreach(var item in fileItems)item.IsEnabled=on;
    }

    private void SwitchTo(Page page)
    {
        if(page==front || !pages.Contains(page))return;
        if(Busy){notice.Text="Finish the stroke or apply or cancel the transform first.";return;}
        #if STAGE5B
        ResetObjects();
#endif
        layerOpacity.Cancel();settingsPanel.Dismiss();Cancel();
        if(front!=null)
        {
            front.W=board.W;front.H=board.H;front.X=painter.CenterX;front.Y=painter.CenterY;
        }
        Doc.ReleaseDisplay();
        page.Data.Clipboard=Doc.Clipboard;
        Doc.Clipboard=null;
        front=page;painter.Switch(page.Data);painter.CenterX=page.X;painter.CenterY=page.Y;
        board.IsVisible=true;UpdateLayout();
        if(page.W>0)page.View.Pan((board.W-page.W)/2,(board.H-page.H)/2);
        board.ShowPage(Doc,page.View,page.W==0);
        notice.Text="";RefreshTabs(true);RebuildLayers();UpdateOutline();Flush();board.Focus();
#if STAGE5B
        if(ObjectTool)RefreshObjects();
#endif
    }

    private void InsertPage(Page page)
    {
        if(Busy || Used+page.Data.Memory>Limit){notice.Text="Finish editing or free memory first.";return;}
        pages.Insert(front==null?0:pages.IndexOf(front)+1,page);SwitchTo(page);
    }

    private async Task<bool> ClosePage(Page p)
    {
        if(Busy || !pages.Contains(p))return false;
        if(canvasOnly)ToggleCanvas();
#if STAGE4B
        if(p.Saving)
        {
            await p.Writer.WaitAsync();p.Writer.Release();
            if(!pages.Contains(p) || Busy)return false;
        }
#endif
        if(p.Dirty)
        {
            var row=Row();
            var dialog=Dialog("Save changes to "+p.Name+"?",row);
#if STAGE4B
            row.Children.Add(ButtonFor("Save","Save document",()=>dialog.Close(1)));
#else
            row.Children.Add(new Button{Content="Save (Stage 4B)",IsEnabled=false});
#endif
            row.Children.Add(ButtonFor("Don’t save","Discard changes",()=>dialog.Close(2)));
            row.Children.Add(ButtonFor("Cancel","Keep open",()=>dialog.Close(0)));
            int result=await dialog.ShowDialog<int>(this);
            if(result==0)return false;
#if STAGE4B
            if(result==1 && (!await SavePage(p,false) || p.Dirty))return false;
#endif
        }
#if STAGE4B
        Forget(p);
#endif
        int index=pages.IndexOf(p);pages.Remove(p);
        if(front==p)
        {
            if(pages.Count>0)SwitchTo(pages[Math.Min(index,pages.Count-1)]);
            else
            {
                LeaveRegion();front=null;board.Dispose();
                var blank=new Document(1,1){Clipboard=Doc.Clipboard};
                painter.Switch(blank);RebuildLayers();UpdateOutline();notice.Text="";
            }
        }
        RefreshTabs(true);UpdateStatus();return true;
    }

    private async void ClosePages(object? sender,WindowClosingEventArgs e)
    {
        if(testing || confirmed)return;
        e.Cancel=true;if(asking || Busy)return;
        asking=true;await Task.Yield();
        try
        {
            while(front!=null)if(!await ClosePage(front))return;
            confirmed=true;Close();
        }
        finally {asking=false;}
    }

    private static Window Dialog(string title,Control content)
    {
        content.Margin=new(16);
        return new(){Title=title,Content=content,SizeToContent=SizeToContent.WidthAndHeight,
            CanResize=false,WindowStartupLocation=WindowStartupLocation.CenterOwner};
    }

    private void CheckSwitchTime(SelfTest test)
    {
        var first=front!;
        var a=new Page("Large A",new Document(initialLayers:10),new());
        var b=new Page("Large B",new Document(initialLayers:10),new());
        InsertPage(a);InsertPage(b);
        var timer=System.Diagnostics.Stopwatch.StartNew();
        SwitchTo(a);
        double ms=timer.Elapsed.TotalMilliseconds;
        test.Check("DC.Switch",front==a && ms<250,$"10 layers, 12 MP, switch through tile upload {ms:F2} ms");
        SwitchTo(first);pages.Remove(a);pages.Remove(b);RefreshTabs(true);
    }

    private async Task CheckPages(SelfTest test)
    {
        var original=front!;
        var a=new Page("Odd",new Document(127,95,paper:0),new());
        var b=new Page("Reference",new Document(99,71,initialLayers:1),new());
        InsertPage(a);board.View.Pan(19,8);var x=board.View.X;
        Doc.Current.Pixels[130]=0xff112233;Doc.CopySelection();
        InsertPage(b);Doc.Paste();Flush();
        test.Check("DC.Paste",Doc.Current.Pixels[102]==0xff112233 && b.Dirty && !a.Dirty,"cross-tab clipboard with different strides");
        Cycle(-1);registry["all"].Run();
        test.Check("DC.View",Doc==a.Data && Doc.Selection?.Length==127*95 && board.View.X==x && b.Data.Selection==null,"view and command target");
        SwitchTo(b);Doc.Undo();Flush();
        test.Check("DC.Undo",!b.Dirty && !Fits(16385,1,1) && !Fits(16384,16384,3),"history and budget");
        await ClosePage(b);await ClosePage(a);
        test.Check("DC.Close",front==original && pages.Count==1,"return to original");
    }
}
