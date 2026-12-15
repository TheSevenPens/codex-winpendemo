using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.VisualTree;
using Pen.Core;
using Pen.Controls;
using System.Runtime.InteropServices;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    private readonly Dictionary<Layer,(Image Image,WriteableBitmap Bitmap,int Version)> thumbnails=[];
    private LayerList layerList=null!;
    private bool showThumbs=true;
    private NumericSetting layerOpacity=null!;

    partial void ExtendMenu(MenuItem menu);
    partial void ExtendPopup(ContextMenu popup);
    partial void BuildCompositionControls();
    partial void RefreshComposition();
    partial void ExtendThumbnail(Layer layer,Grid thumbnail);
    partial void RefreshMasks();

    private void RegisterLayers(MenuItem edit)
    {
        Register("clear","Clear layer","Back|Delete",()=>{
            if(!Doc.Clear()) notice.Text=$"{Doc.Current.Name} is hidden or locked.";
            else Flush();
        });
        #if STAGE4A
        Register("add","New layer","",()=>AddPaint(false));
        Register("copy","Duplicate","",()=>AddPaint(true));
#else
        Register("add","New layer","",()=>Edit(()=>Doc.Add()));
        Register("copy","Duplicate","",()=>Edit(Doc.Duplicate));
        #endif
        Register("delete","Delete layer","",()=>Edit(Doc.Delete));
        Register("rename","Rename…","",()=>Rename(Doc.Current));
        Register("visible","Hide or show","",()=>Edit(()=>Doc.Visibility(Doc.Current)));
        Register("lock","Lock or unlock","",()=>Edit(()=>Doc.Lock(Doc.Current)));
        Register("alpha","Alpha lock","",()=>Edit(()=>Doc.Lock(Doc.Current,true)));
        edit.Items.Add(CommandItem("clear"));
        var layer=new MenuItem { Header="_Layer" };
        foreach(string id in new[]{"add","copy","rename","visible","lock","alpha","clear","delete"}) layer.Items.Add(CommandItem(id));
        ExtendMenu(layer);
        menu.Items.Insert(2,layer);
    }

    private void SelectLayer(Layer l)
    {
        layerOpacity.Cancel();
        Doc.Select(l);
#if STAGE5B
        if(ObjectTool){ResetObjects();RefreshObjects();}
#endif
        layerOpacity.Value=l.Opacity*100;
        layerList.Refresh(Doc);
        RefreshComposition();
        UpdateStatus();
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

    private void BuildLayerList()
    {
        layerList=new LayerList(advanced:true,thumbnail:CreateThumbnail);
        layerList.RowCreated+=AttachMenu;
        layerList.Requested+=(layer,action)=>
        {
            switch(action)
            {
                case LayerAction.Select: SelectLayer(layer);break;
                case LayerAction.Visibility: Edit(()=>Doc.Visibility(layer));break;
                case LayerAction.Lock: Edit(()=>Doc.Lock(layer));break;
                case LayerAction.AlphaLock: Edit(()=>Doc.Lock(layer,true));break;
                case LayerAction.Rename: Rename(layer);break;
            }
        };
        layerList.MoveRequested+=(layer,index)=>Edit(()=>Doc.Move(layer,index));
        layerOpacity=LayerOpacity.Create(()=>Doc,Wake,()=>{layerList.Refresh(Doc);RefreshComposition();});
        BuildCompositionControls();
        layers.Children.Add(layerOpacity);
        layers.Children.Add(layerList);
        RebuildLayers();
    }

    private Control CreateThumbnail(Layer layer)
    {
        var bitmap=new WriteableBitmap(new(84,64),new(96,96),PixelFormat.Bgra8888,AlphaFormat.Premul);
        var thumb=new Image { Width=36,Height=28,Source=bitmap };
        thumbnails.Add(layer,(thumb,bitmap,-1));
        var box=new Grid { Width=36,Height=28,Children={new Transparency(),thumb} };
        ExtendThumbnail(layer,box);
        return box;
    }

    private void AttachMenu(LayerRow row)
    {
        var popup=new ContextMenu();
        foreach(var id in new[]{"rename","copy","visible","lock","alpha","clear","delete"}) popup.Items.Add(CommandItem(id));
        ExtendPopup(popup);
        row.ContextMenu=popup;
        popup.Opened+=(_,_)=>SelectLayer(row.Layer);
        Point? pressed=null;
        int sequence=0;
        row.PointerPressed+=async (_,e)=>
        {
            if(e.Pointer.Type==PointerType.Mouse) return;
            int current=++sequence;
            pressed=e.GetPosition(row);
            await Task.Delay(500);
            if(sequence==current && pressed!=null && Doc.Current==row.Layer && row.IsAttachedToVisualTree()) popup.Open(row);
        };
        row.PointerMoved+=(_,e)=>{if(pressed is Point p && double.Hypot(e.GetPosition(row).X-p.X,e.GetPosition(row).Y-p.Y)>5) pressed=null;};
        row.PointerReleased+=(_,_)=>pressed=null;
        row.PointerCaptureLost+=(_,_)=>pressed=null;
    }

    private void RebuildLayers()
    {
        layerOpacity.Cancel();
        layerOpacity.Value=Doc.Current.Opacity*100;
        layerList.Refresh(Doc);
        foreach(var key in thumbnails.Keys.Except(Doc.Layers).ToArray())
        {
            thumbnails[key].Bitmap.Dispose();
            thumbnails.Remove(key);
        }
        RefreshComposition();
        UpdateThumbs();
        UpdateStatus();
    }

    private void UpdateThumbs()
    {
        if(!showThumbs) return;
        RefreshMasks();
        foreach(var layer in Doc.Layers)
        {
            if(!thumbnails.TryGetValue(layer,out var entry) || layer.Kind==LayerKind.Paint && entry.Version==layer.Version) continue;
            using var fb=entry.Bitmap.Lock();
            var row=new int[84];
            for(int y=0;y<64;y++)
            {
                for(int x=0;x<84;x++)
                {
                    int sx=x*Doc.Width/84,sy=y*Doc.Height/64;
                    uint p=Doc.LayerPixel(layer,sy*Doc.Width+sx);
                    row[x]=(int)((p&0xff00ff00)|((p&255)<<16)|((p>>16)&255));
                }
                Marshal.Copy(row,0,fb.Address+y*fb.RowBytes,84);
            }
            entry.Image.InvalidateVisual();
            thumbnails[layer]=(entry.Image,entry.Bitmap,layer.Version);
        }
    }
}
