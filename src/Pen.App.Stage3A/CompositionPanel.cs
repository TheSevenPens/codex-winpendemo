using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Pen.Controls;
using Pen.Core;

namespace Pen.App.Stage2B;

// Stage 3A shares the painter sources, with these extensions compiled only into its executable.
internal sealed partial class PainterWindow
{
    private readonly StackPanel adjustmentPanel=new() { Spacing=2 };
    private readonly Button blend=new() { Height=26,Width=146,Padding=new(6,1) };
    private readonly Dictionary<Layer,(Border Box,MaskPreview Image,TextBlock Badge)> masks=[];
    private readonly HashSet<Layer> folded=[];
    private Button clip=null!,paintLayer=null!,paintMask=null!,isolation=null!;
    private readonly TextBlock maskHelp=new() { FontSize=11,Text="Mask eraser hides · Shift-click to disable" };

    partial void ExtendMenu(MenuItem menu)
    {
        Title="Pen painter · Stage 3A · Untitled";
        root.ColumnDefinitions[2].Width=new GridLength(310);
        #if STAGE5A
        RegisterVectorMenu(menu);
#endif
        Register("group","Wrap in new group","",()=>Edit(Doc.Wrap));
        Register("outside","Move out of group","",()=>Edit(Doc.UngroupLayer));
        Register("isolate","Toggle isolated group","",()=>Edit(()=>Doc.SetPassThrough(!Doc.Current.PassThrough)));
        Register("clip","Clip to layer below","",()=>Edit(Doc.ToggleClip));
        Register("mask","Add or edit mask","",()=>{
            if(Doc.Current.Mask==null)Edit(Doc.AddMask);
            else Target(true);
        });
        Register("disableMask","Disable or enable mask","",()=>Edit(Doc.ToggleMask));
        Register("removeMask","Delete mask","",()=>Edit(()=>Doc.RemoveMask()));
        Register("applyMask","Apply mask to paint","",()=>{
            if(Doc.Current.Vector)notice.Text="Rasterize the layer before applying a mask.";
            else if(Doc.Current.Kind!=LayerKind.Paint)notice.Text="Only paint layers can absorb a mask.";
            else Edit(()=>Doc.RemoveMask(true));
        });
        Register("merge","Merge Down","Ctrl+E",()=>Edit(()=>notice.Text=Doc.MergeDown()??""));
        var adjustments=new MenuItem { Header="New adjustment" };
        foreach(var (kind,label) in new[]{(LayerKind.Invert,"Invert"),(LayerKind.HueSaturation,"Hue / Saturation / Lightness"),(LayerKind.Levels,"Levels")})
        {
            Register(kind.ToString(),label,"",()=>Edit(()=>Doc.AddAdjustment(kind)));
            adjustments.Items.Add(CommandItem(kind.ToString()));
        }
        menu.Items.Add(adjustments);
        foreach(var id in Actions)menu.Items.Add(CommandItem(id));
    }

    private static readonly string[] Actions=["group","outside","isolate","clip","mask","disableMask","removeMask","applyMask","merge"];
    partial void ExtendPopup(ContextMenu popup)
    {
        #if STAGE5A
        foreach(var id in vectorCommands)popup.Items.Add(CommandItem(id));
#endif
        foreach(var id in Actions)popup.Items.Add(CommandItem(id));
    }

    private static string Label(BlendMode mode)=>mode switch
    {
        BlendMode.ColorBurn=>"Color burn",BlendMode.ColorDodge=>"Color dodge",
        BlendMode.SoftLight=>"Soft light",BlendMode.HardLight=>"Hard light",_=>mode.ToString()
    };

    private void Target(bool mask)
    {
        Doc.PaintOnMask(mask);
        UpdateStatus();
        RefreshComposition();
        board.Focus();
    }

    partial void BuildCompositionControls()
    {
        layerList.TreeDrop+=(l,target,inside)=>Edit(()=>Doc.MoveTree(l,target,inside));
        var actions=Row();
        actions.Children.Add(Icon("Group","group"));
        actions.Children.Add(Icon("+ Mask","mask"));
        var add=ButtonFor("Adjustment ▾","New adjustment",()=>{});
        var choices=new ContextMenu();
        foreach(var kind in new[]{LayerKind.Invert,LayerKind.HueSaturation,LayerKind.Levels})
            choices.Items.Add(CommandItem(kind.ToString()));
        add.Click+=(_,_)=>choices.Open(add);
        actions.Children.Add(add);
        layers.Children.Add(actions);
        var bar=Row();
        var list=new ContextMenu();
        foreach(var mode in Enum.GetValues<BlendMode>())
        {
            if(mode is BlendMode.Multiply or BlendMode.Screen or BlendMode.Overlay or BlendMode.Difference or BlendMode.Hue)
                list.Items.Add(new Separator());
            var item=Item(Label(mode),()=>Edit(()=>Doc.SetBlend(mode)));
            item.PointerEntered+=(_,_)=>{Doc.PreviewBlend(mode);Wake();};
            list.Items.Add(item);
        }
        list.Closed+=(_,_)=>{Doc.PreviewBlend(null);Wake();};
        blend.Click+=(_,_)=>list.Open(blend);
        bar.Children.Add(blend);
        clip=Icon("Clip","clip");
        bar.Children.Add(clip);
        isolation=Icon("Isolated","isolate");
        bar.Children.Add(isolation);
        layers.Children.Add(bar);
        var target=Row();
        target.Children.Add(new TextBlock { Text="Painting on",VerticalAlignment=VerticalAlignment.Center });
        paintLayer=ButtonFor("Layer","Paint on layer",()=>Target(false));
        paintMask=ButtonFor("Mask","Paint on mask",()=>Target(true));
        target.Children.Add(paintLayer);target.Children.Add(paintMask);
        layers.Children.Add(target);
        layers.Children.Add(maskHelp);
        layers.Children.Add(adjustmentPanel);
        var picking=new CheckBox {Content="Eyedropper · current layer only",MinHeight=24};
        picking.Click+=(_,_)=>painter.PickCurrentLayer=picking.IsChecked==true;
        colors.Children.Add(picking);
    }

    private sealed class MaskPreview(Layer layer,Document doc) : Control
    {
        public override void Render(DrawingContext dc)
        {
            if(layer.Mask is not {} data)return;
            for(int y=0;y<12;y++)
            for(int x=0;x<16;x++)
            {
                byte m=data[(y*doc.Height/12)*doc.Width+x*doc.Width/16];
                dc.FillRectangle(grays[m],new Rect(x*2,y*2,2,2));
            }
            if(layer.MaskDisabled)dc.DrawLine(new Avalonia.Media.Pen(Brushes.Red,2),new Point(0,24),new Point(32,0));
        }
        private static readonly IBrush[] grays=Enumerable.Range(0,256)
            .Select(i=>(IBrush)new SolidColorBrush(Color.FromRgb((byte)i,(byte)i,(byte)i))).ToArray();
    }

    partial void ExtendThumbnail(Layer layer,Grid thumbnail)
    {
        var preview=new MaskPreview(layer,Doc){Width=32,Height=24};
        var box=new Border { Child=preview,BorderThickness=new(1),HorizontalAlignment=HorizontalAlignment.Right };
        ToolTip.SetTip(box,"Paint mask · Shift-click to disable or enable");
        box.PointerPressed+=(_,e)=>{
            e.Handled=true;
            SelectLayer(layer);
            if(e.KeyModifiers.HasFlag(KeyModifiers.Shift)) Edit(Doc.ToggleMask);
            else Target(true);
        };
        foreach(var c in thumbnail.Children)c.HorizontalAlignment=HorizontalAlignment.Left;
        var badge=new TextBlock { HorizontalAlignment=HorizontalAlignment.Left,Width=36,TextAlignment=TextAlignment.Center,
            Background=Brushes.SlateGray,Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center };
        badge.PointerPressed+=(_,e)=>{
            if(layer.Kind!=LayerKind.Group)return;
            e.Handled=true;
            if(!folded.Remove(layer))folded.Add(layer);
            SelectLayer(layer);
        };
        thumbnail.Children.Add(badge);
        thumbnail.Children.Add(box);
        masks[layer]=(box,preview,badge);
    }

    partial void RefreshMasks()
    {
        foreach(var (box,image,_) in masks.Values)
            if(box.IsVisible)image.InvalidateVisual();
    }

    partial void RefreshComposition()
    {
        var current=Doc.Current;
        foreach(var l in masks.Keys.Except(Doc.Layers).ToArray()){masks.Remove(l);folded.Remove(l);}
        foreach(var (l,row) in layerList.Rows)
        {
            var (box,image,badge)=masks[l];
            row.IsVisible=!folded.Any(l.Inside);
            row.Margin=new(Math.Min(40,l.Depth*10+(l.Clipped?8:0)),2,0,2);
            badge.IsVisible=l.Kind!=LayerKind.Paint;
            badge.Text=l.Kind==LayerKind.Group?(folded.Contains(l)?"▸ ▣":"▾ ▣"):"◑";
            box.IsVisible=l.Mask!=null;
            box.BorderBrush=current==l && Doc.PaintingMask?Accent:Brushes.Gray;
            ((Grid)box.Parent!).Width=box.IsVisible?73:36;
            image.InvalidateVisual();
            string mode=l.PassThrough?"Pass":l.IsAdjustment?"Adjust":Label(l.Mode);
            if(l.Kind==LayerKind.Group && !l.PassThrough)mode="Isolated "+mode;
            row.SetDescription((l.Clipped?"↳ ":"")+mode+" · "+l.Opacity.ToString("P0"));
        }
        blend.IsEnabled=current.CanBlend;
        blend.Content=current.CanBlend?Label(current.Mode)+"   ▾":current.PassThrough?"Pass-through":"Adjustment";
        ToolTip.SetTip(blend,current.CanBlend?"Preview a blend mode":"Only paint and isolated groups have a blend mode");
        clip.IsEnabled=Doc.CanClip;
        clip.Content=current.Clipped?"✓ Clip":"Clip";
        isolation.IsVisible=current.Kind==LayerKind.Group;
        isolation.Content=current.PassThrough?"Pass":"Isolated";
        maskHelp.IsVisible=current.Mask!=null;
        paintMask.IsEnabled=current.Mask!=null;
        paintLayer.IsEnabled=current.Kind==LayerKind.Paint;
        paintLayer.Background=!Doc.PaintingMask && paintLayer.IsEnabled?Accent:Brushes.Transparent;
        paintMask.Background=Doc.PaintingMask?Accent:Brushes.Transparent;
        paintMask.Foreground=Doc.PaintingMask?Brushes.White:Foreground;
        paintLayer.Foreground=!Doc.PaintingMask && paintLayer.IsEnabled?Brushes.White:Foreground;
        BuildAdjustment(current);
    }

    private void BuildAdjustment(Layer l)
    {
        adjustmentPanel.Children.Clear();
        if(!l.IsAdjustment)return;
        var original=l.Settings;
        void Number(string label,int min,int max,float initial,Func<float,Adjustment> update,int scale=100)
        {
            var row=new NumericSetting(label,min,max,initial*scale,labelWidth:90);
            row.Preview+=x=>{Doc.PreviewAdjustment(update((float)x/scale));Wake();};
            row.Canceled+=_=>{Doc.PreviewAdjustment(null);Wake();};
            row.Committed+=x=>Edit(()=>Doc.SetAdjustment(update((float)x/scale)));
            adjustmentPanel.Children.Add(row);
        }
        if(l.Kind==LayerKind.HueSaturation)
        {
            Number("Hue °",-180,180,original.Hue,x=>original with { Hue=x },1);
            Number("Saturation %",-100,100,original.Saturation,x=>original with { Saturation=x });
            Number("Lightness %",-100,100,original.Lightness,x=>original with { Lightness=x });
        }
        if(l.Kind==LayerKind.Levels)
        {
            Number("In black %",0,(int)Math.Round(original.White*100)-1,original.Black,x=>original with { Black=x });
            Number("In white %",(int)Math.Round(original.Black*100)+1,100,original.White,x=>original with { White=x });
            Number("Gamma ×100",1,500,original.Gamma,x=>original with { Gamma=x });
            Number("Out black %",0,100,original.OutBlack,x=>original with { OutBlack=x });
            Number("Out white %",0,100,original.OutWhite,x=>original with { OutWhite=x });
        }
    }
}
