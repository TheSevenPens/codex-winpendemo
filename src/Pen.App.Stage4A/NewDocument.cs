using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Pen.Core;
using SkiaSharp;
using System.Runtime.InteropServices;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    private (int Width,int Height) lastSize=(4000,3000);
    private async void NewPage()
    {
        if(Busy)return;
        var form=new StackPanel{Spacing=8,Width=350};
        var dialog=Dialog("New document",form);
        var name=new TextBox{Text="Untitled "+(untitled+1)};
        var sizes=new Dictionary<string,(int Width,int Height)>{
            ["Last size"]=lastSize,["HD"]=(1920,1080),["QHD"]=(2560,1440),["4K"]=(3840,2160),
            ["Square 2K"]=(2048,2048),["Square 4K"]=(4096,4096),["A4"]=(2480,3508),["A5"]=(1748,2480),["US Letter"]=(2550,3300)};
        if(Doc.Clipboard is {} clip)sizes.Add("Clipboard",(clip.Width,clip.Height));
        var preset=new ComboBox{ItemsSource=sizes.Select(k=>$"{k.Key}   {k.Value.Width} × {k.Value.Height}").ToArray(),SelectedIndex=0,Width=350};
        var w=new TextBox{Text=lastSize.Width.ToString(),Width=110};
        var h=new TextBox{Text=lastSize.Height.ToString(),Width=110};
        var dimensions=Row();dimensions.Children.Add(w);dimensions.Children.Add(ButtonFor("⇄","Swap width and height",()=>(w.Text,h.Text)=(h.Text,w.Text)));dimensions.Children.Add(h);
        var bg=new ComboBox{ItemsSource=new[]{"White","Transparent","Color"},SelectedIndex=0,Width=160};
        var hex=new TextBox{Text=palette.Hex,Width=125,IsVisible=false};
        var paper=Row();paper.Children.Add(bg);paper.Children.Add(hex);
        var info=new TextBlock();
        var actions=Row();
        var create=ButtonFor("Create","Create document",()=>dialog.Close(true));
        actions.Children.Add(create);actions.Children.Add(ButtonFor("Cancel","Cancel",()=>dialog.Close(false)));
        foreach(var c in new Control[]{name,preset,new TextBlock{Text="Width × height in pixels"},dimensions,new TextBlock{Text="Background"},paper,info,actions})form.Children.Add(c);
        int width=0,height=0;uint color=0;
        void Validate()
        {
            hex.IsVisible=bg.SelectedIndex==2;
            create.IsEnabled=false;
            if(!int.TryParse(w.Text,out width)||!int.TryParse(h.Text,out height)||width is <1 or >16384||height is <1 or >16384)
            {info.Text="Enter whole numbers from 1 to 16384.";return;}
            if(!Fits(width,height,3)){info.Text="Three layers exceed the remaining memory.";return;}
            color=bg.SelectedIndex==0?uint.MaxValue:0;
            if(hex.IsVisible)
            {
                if(!Avalonia.Media.Color.TryParse(hex.Text??"",out var c)){info.Text="Enter a color such as #102030.";return;}
                color=0xff000000u|c.R|((uint)c.G<<8)|((uint)c.B<<16);
            }
            info.Text=$"{4L*width*height/1048576d:F1} MB per layer · {(Limit-Used)/1048576} MB free";
            create.IsEnabled=true;
        }
        preset.SelectionChanged+=(_,_)=>{if(preset.SelectedIndex>=0){var s=sizes.Values.ElementAt(preset.SelectedIndex);w.Text=s.Width.ToString();h.Text=s.Height.ToString();}};
        foreach(var field in new[]{w,h,hex})field.TextChanged+=(_,_)=>Validate();
        bg.SelectionChanged+=(_,_)=>Validate();Validate();
        if(!await dialog.ShowDialog<bool>(this) || !create.IsEnabled)return;
        untitled++;lastSize=(width,height);
        InsertPage(new(string.IsNullOrWhiteSpace(name.Text)?"Untitled "+untitled:name.Text.Trim(),new Document(width,height,paper:color),new()));
    }

    private void DropFiles(Control target,bool import)
    {
        DragDrop.SetAllowDrop(target,true);
        target.AddHandler(DragDrop.DropEvent,async (_,e)=>{
            var paths=e.DataTransfer.TryGetFiles()?.Select(f=>f.TryGetLocalPath()).OfType<string>().ToArray()??[];
            e.Handled=true;
            foreach(var path in paths)await OpenPage(import,path);
        });
    }
    private async Task OpenPage(bool import,string? path=null)
    {
        if(Busy)return;
        try
        {
            if(path==null)
            {
                var patterns=new List<string>{"*.png","*.jpg","*.jpeg","*.webp"};
#if STAGE4B
                if(!import)patterns.Add("*.ora");
#endif
                var files=await StorageProvider.OpenFilePickerAsync(new(){Title=import?"Import layer":"Open",FileTypeFilter=[new("Images"){Patterns=patterns}]});
                path=files.FirstOrDefault()?.TryGetLocalPath();if(path==null)return;
            }
#if STAGE4B
            if(!import && path.EndsWith(".ora",StringComparison.OrdinalIgnoreCase)){await OpenArchive(path);return;}
#endif
            var target=Doc;
            long free=Limit-Used;
            var image=await Task.Run(()=>{
                using var codec=SKCodec.Create(path)??throw new InvalidDataException("Unsupported image.");
                int w=codec.Info.Width,h=codec.Info.Height;
                if(w is <1 or >16384 || h is <1 or >16384 || 4L*w*h>free)throw new IOException("Image exceeds size or memory limit.");
                using var bitmap=SKBitmap.Decode(codec,new SKImageInfo(w,h,SKColorType.Rgba8888,SKAlphaType.Premul))??throw new InvalidDataException("Cannot read image.");
                var d=new Document(w,h,initialLayers:1);
                MemoryMarshal.Cast<byte,uint>(bitmap.GetPixelSpan()).CopyTo(d.Current.Pixels);
                return d;
            });
            if(!import)InsertPage(new(Path.GetFileName(path),image,new()));
            else if(target==Doc && !Busy && Fits(Doc.Width,Doc.Height,1))
            {
                var layer=new Layer(Path.GetFileNameWithoutExtension(path),Doc.Width*Doc.Height);
                double f=Math.Min(1,Math.Min((double)Doc.Width/image.Width,(double)Doc.Height/image.Height));
                int w=Math.Max(1,(int)(image.Width*f)),h=Math.Max(1,(int)(image.Height*f));
                for(int y=0;y<h;y++)for(int x=0;x<w;x++)
                    layer.Pixels[((Doc.Height-h)/2+y)*Doc.Width+(Doc.Width-w)/2+x]=image.Current.Pixels[(int)(y/f)*image.Width+(int)(x/f)];
                Edit(()=>Doc.Add(layer));
            }
            else notice.Text="Import canceled. Check the active tab and free memory.";
        }
        catch(Exception ex){notice.Text=ex.Message;}
    }
}
