using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Pen.Core;
using Brush=Avalonia.Media.Brush;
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
        StyleRows();
        UpdateStatus();
    }

    private void StyleRows()
    {
        foreach(var (key,row) in rows)
        {
            bool active=key==Doc.Current;
            row.BorderBrush=active?Accent:Brushes.Transparent;
            row.Background=Brush.Parse(active?(Dark?"#203E69":"#DBEAFE"):(Dark?"#2D3440":"#E8EDF4"));
        }
    }

    private sealed class Transparency : Control
    {
        public override void Render(DrawingContext context)
        {
            for(int y=0;y<Bounds.Height;y+=4)
            for(int x=0;x<Bounds.Width;x+=4)
                context.FillRectangle(((x+y)/4%2)==0?Brushes.White:Brushes.LightGray,new Rect(x,y,4,4));
        }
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
        var number=new NumericUpDown {Minimum=0,Maximum=100,Width=86,Value=(decimal)(Doc.Current.Opacity*100)};
        var slider=new Slider {Minimum=0,Maximum=100,Value=(double)number.Value!};
        void Commit(double n)
        {
            if(Math.Abs(Doc.Current.Opacity*100-n)>.001) Edit(()=>Doc.SetOpacity(Doc.Current,n/100));
        }
        slider.ValueChanged+=(_,_)=>number.Value=(decimal)Math.Round(slider.Value);
        slider.AddHandler(PointerReleasedEvent,(_,_)=>Commit(Math.Round(slider.Value)),handledEventsToo:true);
        slider.KeyUp+=(_,_)=>Commit(Math.Round(slider.Value));
        number.KeyDown+=(_,e)=>{if(e.Key==Key.Enter && number.Value is decimal n) Commit((double)n);};
        number.LostFocus+=(_,_)=>{if(number.Value is decimal n && number.IsAttachedToVisualTree()) Commit((double)n);};
        layers.Children.Add(SettingRow("Opacity",slider,number));
        foreach(var l in Doc.Layers.Reverse())
        {
            var line=Row();line.Spacing=1;
            var grip=new TextBlock { Text="≡",FontSize=16,Width=16,VerticalAlignment=VerticalAlignment.Center,Cursor=new(StandardCursorType.SizeNorthSouth) };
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
                if(glyph[0]>=0xe000) Symbol(b,glyph);
                b.Padding=new(0);b.Width=26;
                b.Background=on?Brush.Parse("#302563EB"):Brushes.Transparent;
                b.BorderBrush=Brushes.Transparent;b.Opacity=on?1:.58;
                line.Children.Add(b);
            }
            Toggle(l.Visible?"\uE7B3":"\uED1A","Visibility",l.Visible,()=>Doc.Visibility(l));
            Toggle(l.Locked?"\uE72E":"\uE785","Lock",l.Locked,()=>Doc.Lock(l));
            Toggle("▣","Alpha lock",l.AlphaLock,()=>Doc.Lock(l,true));
            var thumb=new Image { Width=36,Height=28 };
            var bitmap=thumbnails.TryGetValue(l,out var prior) ? prior.Bitmap :
                new WriteableBitmap(new(84,64),new(96,96),PixelFormat.Bgra8888,AlphaFormat.Premul);
            thumbnails[l]=(thumb,bitmap,prior.Bitmap==null?-1:prior.Version);
            thumb.Source=bitmap;
            var preview=new Grid {Width=36,Height=28,Margin=new(3,0,5,0)};
            preview.Children.Add(new Transparency());preview.Children.Add(thumb);
            line.Children.Add(preview);
            var title=new TextBlock {Text=l.Name,TextTrimming=TextTrimming.CharacterEllipsis};
            title.DoubleTapped+=(_,_)=>Rename(l);
            var detail=new StackPanel {Width=66,VerticalAlignment=VerticalAlignment.Center};
            detail.Children.Add(title);
            detail.Children.Add(new TextBlock {Text=l.Opacity.ToString("P0"),FontSize=10,Opacity=.75});
            ToolTip.SetTip(detail,l.Name);
            line.Children.Add(detail);
            var row=rows[l]=new Border {Child=line,CornerRadius=new(4),
                BorderThickness=new(1),Padding=new(3,4),Margin=new(0,2)};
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
        StyleRows();UpdateThumbs();UpdateStatus();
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
