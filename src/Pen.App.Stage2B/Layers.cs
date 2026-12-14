using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Pen.Core;
using System.Runtime.InteropServices;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    private readonly Dictionary<Layer,(Image Image,WriteableBitmap Bitmap,int Version)> thumbnails=[];
    private readonly Dictionary<Layer,Border> rows=[];
    private bool showThumbs=true;

    private void RegisterLayers(MenuItem edit)
    {
        Register("clear","Clear layer","Back|Delete",()=>{
            if(!Doc.Clear()) notice.Text=$"{Doc.Current.Name} is hidden or locked.";
            else Flush();
        });
        Register("add","New layer","",()=>Edit(()=>Doc.Add()));
        Register("copy","Duplicate","",()=>Edit(Doc.Duplicate));
        Register("delete","Delete layer","",()=>Edit(Doc.Delete));
        Register("rename","Rename…","",()=>Rename(Doc.Current));
        Register("visible","Hide or show","",()=>Edit(()=>Doc.Visibility(Doc.Current)));
        Register("lock","Lock or unlock","",()=>Edit(()=>Doc.Lock(Doc.Current)));
        Register("alpha","Alpha lock","",()=>Edit(()=>Doc.Lock(Doc.Current,true)));
        edit.Items.Add(CommandItem("clear"));
        var layer=new MenuItem { Header="_Layer" };
        foreach(string id in new[]{"add","copy","rename","visible","lock","alpha","clear","delete"}) layer.Items.Add(CommandItem(id));
        menu.Items.Insert(2,layer);
    }

    private void SelectLayer(Layer l)
    {
        Doc.Select(l);
        foreach(var (key,row) in rows) row.BorderThickness=key==l?new(2):new(0);
        UpdateStatus();
    }

    private void Rename(Layer l)
    {
        var name=new TextBox { Text=l.Name,Margin=new(12) };
        var dialog=new Window { Title="Rename layer",Width=310,Height=88,Content=name,WindowStartupLocation=WindowStartupLocation.CenterOwner };
        name.KeyDown+=(_,e)=>
        {
            if(e.Key==Key.Enter) { Edit(()=>Doc.Rename(l,name.Text??""));dialog.Close(); }
            else if(e.Key==Key.Escape) dialog.Close();
        };
        dialog.Opened+=(_,_)=>{name.Focus();name.SelectAll();};
        _=dialog.ShowDialog(this);
    }

    private void RebuildLayers()
    {
        layers.Children.Clear();
        rows.Clear();
        foreach(var key in thumbnails.Keys.Except(Doc.Layers).ToArray())
        {
            thumbnails[key].Bitmap.Dispose();
            thumbnails.Remove(key);
        }
        var commands=Row();
        commands.Children.Add(Icon("+","add"));commands.Children.Add(Icon("⧉","copy"));commands.Children.Add(Icon("🗑","delete"));
        layers.Children.Add(commands);
        var opacity=Row();
        var number=new NumericUpDown {Minimum=0,Maximum=100,Width=86,Value=(decimal)(Doc.Current.Opacity*100)};
        var slider=new Slider {Minimum=0,Maximum=100,Width=105,Value=(double)number.Value!};
        void Commit(double n)
        {
            if(Math.Abs(Doc.Current.Opacity*100-n)>.001) Edit(()=>Doc.SetOpacity(Doc.Current,n/100));
        }
        slider.ValueChanged+=(_,_)=>number.Value=(decimal)Math.Round(slider.Value);
        slider.AddHandler(PointerReleasedEvent,(_,_)=>Commit(Math.Round(slider.Value)),handledEventsToo:true);
        slider.KeyUp+=(_,_)=>Commit(Math.Round(slider.Value));
        number.KeyDown+=(_,e)=>{if(e.Key==Key.Enter && number.Value is decimal n) Commit((double)n);};
        number.LostFocus+=(_,_)=>{if(number.Value is decimal n && number.IsAttachedToVisualTree()) Commit((double)n);};
        opacity.Children.Add(slider);opacity.Children.Add(number);
        layers.Children.Add(opacity);
        foreach(var l in Doc.Layers.Reverse())
        {
            var body=new StackPanel();
            var line=Row();
            var grip=new TextBlock { Text="≡",FontSize=22,Width=20,Cursor=new(StandardCursorType.SizeNorthSouth) };
            ToolTip.SetTip(grip,"Drag to reorder");
            grip.PointerPressed+=(_,e)=>{SelectLayer(l);e.Pointer.Capture(grip);e.Handled=true;};
            grip.PointerReleased+=(_,e)=>
            {
                if(e.Pointer.Captured!=grip) return;
                e.Pointer.Capture(null);
                var dest=rows.FirstOrDefault(pair=>new Rect(pair.Value.Bounds.Size).Contains(e.GetPosition(pair.Value))).Key;
                if(dest!=null) Edit(()=>Doc.Move(l,Doc.Layers.ToList().IndexOf(dest)));
            };
            line.Children.Add(grip);
            void Toggle(string glyph,string label,bool on,Action action)
            {
                var b=ButtonFor(glyph,label,()=>Edit(action));
                b.Opacity=on?1:.45;
                line.Children.Add(b);
            }
            Toggle(l.Visible?"◉":"○","Visibility",l.Visible,()=>Doc.Visibility(l));
            Toggle(l.Locked?"🔒":"🔓","Lock",l.Locked,()=>Doc.Lock(l));
            Toggle("▣","Alpha lock",l.AlphaLock,()=>Doc.Lock(l,true));
            var thumb=new Image { Width=42,Height=32 };
            var bitmap=thumbnails.TryGetValue(l,out var prior) ? prior.Bitmap :
                new WriteableBitmap(new(84,64),new(96,96),PixelFormat.Bgra8888,AlphaFormat.Premul);
            thumbnails[l]=(thumb,bitmap,prior.Bitmap==null?-1:prior.Version);
            thumb.Source=bitmap;line.Children.Add(thumb);
            body.Children.Add(line);
            var title=new TextBlock {Text=$"{l.Name}   {l.Opacity:P0}",TextTrimming=TextTrimming.CharacterEllipsis,Margin=new(4,2)};
            title.DoubleTapped+=(_,_)=>Rename(l);
            body.Children.Add(title);
            var row=rows[l]=new Border {Child=body,Background=Brushes.Transparent,BorderBrush=Brushes.Teal,
                BorderThickness=Doc.Current==l?new(2):new(0),Padding=new(3),Margin=new(0,2)};
            var popup=new ContextMenu();
            foreach(var id in new[]{"rename","copy","visible","lock","alpha","clear","delete"}) popup.Items.Add(CommandItem(id));
            row.ContextMenu=popup;
            popup.Opened+=(_,_)=>{SelectLayer(l);slider.Value=l.Opacity*100;};
            Point? pressed=null;
            row.PointerPressed+=async (_,e)=>
            {
                SelectLayer(l);
                slider.Value=l.Opacity*100;
                if(e.Pointer.Type==PointerType.Mouse) return;
                pressed=e.GetPosition(row);
                await Task.Delay(500);
                if(pressed!=null && Doc.Current==l && row.IsAttachedToVisualTree()) popup.Open(row);
            };
            row.PointerMoved+=(_,e)=>{if(pressed is Point p && double.Hypot(e.GetPosition(row).X-p.X,e.GetPosition(row).Y-p.Y)>5) pressed=null;};
            row.PointerReleased+=(_,_)=>pressed=null;
            layers.Children.Add(row);
        }
        UpdateThumbs();UpdateStatus();
    }

    private void UpdateThumbs()
    {
        if(!showThumbs) return;
        foreach(var layer in Doc.Layers)
        {
            if(!thumbnails.TryGetValue(layer,out var entry) || entry.Version==layer.Version) continue;
            using var fb=entry.Bitmap.Lock();
            var row=new int[84];
            for(int y=0;y<64;y++)
            {
                for(int x=0;x<84;x++)
                {
                    int sx=x*Doc.Width/84,sy=y*Doc.Height/64;
                    uint p=layer.Pixels[sy*Doc.Width+sx];
                    row[x]=(int)((p&0xff00ff00)|((p&255)<<16)|((p>>16)&255));
                }
                Marshal.Copy(row,0,fb.Address+y*fb.RowBytes,84);
            }
            entry.Image.InvalidateVisual();
            thumbnails[layer]=(entry.Image,entry.Bitmap,layer.Version);
        }
    }
}
