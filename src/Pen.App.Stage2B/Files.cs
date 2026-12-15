using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Pen.Core;
using System.Runtime.InteropServices;
using System.Drawing.Imaging;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    private void RegisterFiles()
    {
        #if STAGE4A
        Register("import","Import layer…","Ctrl+Shift+O",async ()=>await OpenPage(true));
#else
        Register("import","Import layer…","Ctrl+O",async ()=>await Import());
#endif
        Register("paper","PNG on paper…","",async ()=>await Export(true));
        Register("transparent","PNG with transparency…","",async ()=>await Export(false));
        var file=new MenuItem { Header="_File" };
        var export=new MenuItem { Header="Export flat PNG (layers lost)" };
        export.Items.Add(CommandItem("paper"));
        export.Items.Add(CommandItem("transparent"));
        #if STAGE4A
        PageCommands(file);
#endif
        file.Items.Add(CommandItem("import"));
        file.Items.Add(export);
        menu.Items.Insert(0,file);
    }

    private async Task Import()
    {
        try
        {
            var files=await StorageProvider.OpenFilePickerAsync(new()
            {
                Title="Import sketch as a layer",AllowMultiple=false,
                FileTypeFilter=[new FilePickerFileType("PNG or JPEG") { Patterns=["*.png","*.jpg","*.jpeg"] }]
            });
            if(files.Count==0) return;
            string path=files[0].TryGetLocalPath()??throw new IOException("Download the image first.");
            var layer=await Task.Run(()=>Decode(path,Doc.Width,Doc.Height));
            Edit(()=>Doc.Add(layer));
        }
        catch(Exception ex) {notice.Text=ex.Message;}
    }

    internal static Layer Decode(string path,int width,int height)
    {
        using var source=new System.Drawing.Bitmap(path);
        double scale=Math.Min(1,Math.Min((double)width/source.Width,(double)height/source.Height));
        int w=Math.Max(1,(int)Math.Round(source.Width*scale)),h=Math.Max(1,(int)Math.Round(source.Height*scale));
        using var target=new System.Drawing.Bitmap(w,h,PixelFormat.Format32bppPArgb);
        using(var g=System.Drawing.Graphics.FromImage(target))
        {
            g.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceCopy;
            g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            if(scale==1) g.DrawImageUnscaled(source,0,0);
            else g.DrawImage(source,new System.Drawing.Rectangle(0,0,w,h));
        }
        var data=target.LockBits(new(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
        var layer=new Layer(Path.GetFileNameWithoutExtension(path),width*height);
        int[] row=new int[w];
        for(int j=0;j<h;j++)
        {
            Marshal.Copy(data.Scan0+j*data.Stride,row,0,w);
            for(int i=0;i<w;i++)
            {
                uint p=(uint)row[i];
                layer.Pixels[((height-h)/2+j)*width+(width-w)/2+i]=(p&0xff00ff00)|((p&255)<<16)|((p>>16)&255);
            }
        }
        target.UnlockBits(data);
        return layer;
    }

    private async Task Export(bool paper)
    {
        try
        {
            var file=await StorageProvider.SaveFilePickerAsync(new()
            {
                Title="Export flattened PNG. Layers and history are not saved.",
                SuggestedFileName=paper?"Painting.png":"Ink.png",DefaultExtension="png",FileTypeChoices=[FilePickerFileTypes.ImagePng]
            });
            if(file==null) return;
            string path=file.TryGetLocalPath()??throw new IOException("Choose a local folder.");
            SaveImage(path,paper);
            notice.Text="PNG exported. Layers and history remain unsaved.";
        }
        catch(Exception ex) {notice.Text=ex.Message;}
    }

    private void SaveImage(string file,bool paper)
    {
        string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using(var output=File.Create(temp)) Png.Write(Doc,output,paper);
            File.Move(temp,file,true);
        }
        finally { if(File.Exists(temp)) File.Delete(temp); }
    }
}
