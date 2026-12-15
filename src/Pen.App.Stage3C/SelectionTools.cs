using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Pen.Controls;
using Pen.Core;
using SelectionMode=Pen.Core.SelectionMode;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    private readonly StackPanel regionPanel=new(){Spacing=3,IsVisible=false};
    private Control brushPanel=null!;
    private SelectionOverlay overlay=null!;
    private readonly DispatcherTimer ants=new(){Interval=TimeSpan.FromMilliseconds(100)};
    private string? regionTool;
    private KeyModifiers modifiers;
    private bool centerKey;
    private SelectionShape shape=SelectionShape.Lasso;
    private SelectionMode mode,gestureMode;
    private bool smooth=true,contiguous=true,visibleReference,square,centered,regionDown;
    private int feather,tolerance=16,gaps=4,expand=1,radius=2;
    private (double X,double Y) origin;
    private long lastCorner;
    private void SetupOverlay()
    {
        Title="Pen painter · Stage 3C · Untitled";
        overlay=new(board){IsHitTestVisible=false,ClipToBounds=true};
        Put(overlay,1,2);
        board.Changed+=overlay.InvalidateVisual;
        ants.Tick+=(_,_)=>{
            overlay.Offset=(overlay.Offset+1)%8;overlay.InvalidateVisual();
        };
        Closed+=(_,_)=>{ants.Stop();overlay.SetFloat(null);};
        AddHandler(KeyUpEvent,(_,e)=>{modifiers=e.KeyModifiers;if(e.Key==Key.C)centerKey=false;},handledEventsToo:true);
        Deactivated+=(_,_)=>{
            if(overlay.Dragging && floating!=null)Exact(initial);
            centerKey=false;modifiers=0;regionDown=false;overlay.Path.Clear();overlay.InvalidateVisual();};
    }

    private void RegisterSelections(MenuItem edit)
    {
        Register("select","Select","",()=>Region("select"));
        Register("bucket","Fill","",()=>Region("bucket"));
        Register("transform","Transform","Ctrl+T",()=>Region("transform"));
        var select=new MenuItem{Header="_Select"};
        menu.Items.Insert(2,select);
        void ActionItem(string id,string label,string key,Action action)
        {
            Register(id,label,key,()=>{if(floating!=null)LeaveRegion();action();UpdateOutline();});
            select.Items.Add(CommandItem(id));
        }
        ActionItem("all","All","Ctrl+A",()=>Doc.SelectAll());
        ActionItem("none","None","Ctrl+D",()=>Doc.SelectNone());
        ActionItem("reselect","Reselect","Ctrl+Shift+D",()=>Doc.Reselect());
        ActionItem("invertSelection","Invert selection","Ctrl+Shift+I",()=>Doc.InvertSelection());
        ActionItem("grow","Grow by radius","",()=>Doc.GrowSelection(radius));
        ActionItem("shrink","Shrink by radius","",()=>Doc.GrowSelection(-radius));
        ActionItem("feather","Feather by radius","",()=>Doc.FeatherSelection(radius));
        ActionItem("hideOutline","Toggle outline","Ctrl+H",()=>overlay.Hidden=!overlay.Hidden);
        foreach(var id in new[]{"select","bucket","transform"})select.Items.Add(CommandItem(id));
        void Clip(string id,string label,string key,Func<bool> command)
        {
            Register(id,label,key,()=>Edit(()=>notice.Text=command()?"":"No editable pixels or empty clipboard."));
            edit.Items.Add(CommandItem(id));
        }
        Clip("cut","Cut","Ctrl+X",()=>Doc.CopySelection(true));
        Clip("copyPixels","Copy","Ctrl+C",()=>Doc.CopySelection());
        #if STAGE4A
        Register("paste","Paste","Ctrl+V",()=>{if(Doc.Clipboard!=null && Fits(Doc.Width,Doc.Height,1)){Edit(()=>Doc.Paste());Region("transform");}});
        edit.Items.Add(CommandItem("paste"));
#else
        Clip("paste","Paste","Ctrl+V",Doc.Paste);
#endif
    }

    private void UpdateOutline()
    {
        if(overlay==null)return;
        overlay.Rebuild(Doc);overlay.InvalidateVisual();
        ants.IsEnabled=overlay.HasOutline && !overlay.Hidden && floating==null;
    }

    private void LeaveRegion()
    {
        if(regionTool==null)return;
        #if STAGE5B
        ResetObjects();
#endif
        regionDown=false;regionTool=null;centerKey=false;
        overlay.Path.Clear();overlay.Hover=null;overlay.SetFloat(null);board.Guides=painter;
        if(floating!=null){floating.Cancel();floating=null;Flush();}
        regionPanel.IsVisible=false;brushPanel.IsVisible=true;
        layers.IsEnabled=true;menu.IsEnabled=true;
        notice.Text="";UpdateStatus();UpdateOutline();
    }

    private void Region(string tool)
    {
        LeaveRegion();Cancel();settingsPanel.Dismiss();picker=false;
        #if STAGE5A
        if(Doc.Current.Vector && !Doc.PaintingMask && (tool=="bucket" || tool=="transform" && !Doc.CanMoveLines))
        {notice.Text="Rasterize first, or select complete vector strokes.";return;}
#endif
        if(tool=="transform")
        {
            floating=Doc.Lift();
            if(floating==null){notice.Text="Select unlocked paint or a mask first.";UpdateStatus();return;}
            overlay.Transform=PixelTransform.Identity;overlay.Dragging=false;
            overlay.SetFloat(floating,Doc.PaintingMask);ants.Stop();
            menu.IsEnabled=layers.IsEnabled=false;
        }
        board.Guides=null;board.CursorPoint=null;board.InvalidateVisual();
        regionTool=tool;regionPanel.IsVisible=true;brushPanel.IsVisible=false;
        RegionOptions();UpdateStatus();board.Focus();
    }

    private NumericSetting Field(string label,int min,int max,double value,Action<double> set)
    {
        var field=new NumericSetting(label,min,max,value,labelWidth:82);
        field.Committed+=set;regionPanel.Children.Add(field);
        return field;
    }
    private void Switch(string label,bool value,Action<bool> set)
    {
        var box=new CheckBox{Content=label,IsChecked=value,MinHeight=22};
        box.Click+=(_,_)=>set(box.IsChecked==true);regionPanel.Children.Add(box);
    }
    private void RegionOptions()
    {
        regionPanel.Children.Clear();
        #if STAGE5B
        if(ObjectTool){ObjectOptions();return;}
#endif
        regionPanel.Children.Add(new TextBlock{FontWeight=FontWeight.SemiBold,
            Text=regionTool switch {"select"=>"SELECTION","bucket"=>"FILL",_=>"TRANSFORM"}});
        if(regionTool=="transform"){TransformOptions();return;}
#if STAGE5B
        if(regionTool=="bucket")
        {
            Switch("Reference layers",refOnly,v=>refOnly=v);
            Switch("Fill up to vector path",pathFill,v=>pathFill=v);
            Switch("Include path",includePath,v=>includePath=v);
        }
#endif
        if(regionTool=="select")
        {
            var shapes=new CompactSelector<SelectionShape>("Shape",Enum.GetValues<SelectionShape>(),shape,labelWidth:58);
            shapes.Changed+=v=>{shape=v;overlay.Path.Clear();overlay.InvalidateVisual();RegionOptions();};
            regionPanel.Children.Add(shapes);
            var buttons=new ToolGroup(new ToolButton("New","New","New",48),
                new ToolButton("Add","Add","+",42),new ToolButton("Subtract","Subtract","−",42),
                new ToolButton("Intersect","Intersect","∩",42)){SelectedId=mode.ToString()};
            buttons.Invoked+=id=>mode=Enum.Parse<SelectionMode>(id);
            regionPanel.Children.Add(buttons);
            if(shape is SelectionShape.Rectangle or SelectionShape.Ellipse)
            {
                Switch("Equal sides (Ctrl)",square,v=>square=v);
                Switch("From center (hold C)",centered,v=>centered=v);
            }
            if(shape==SelectionShape.Polygon)
                regionPanel.Children.Add(ButtonFor("Close polygon","Close polygon",FinishShape));
            Field("Feather px",0,64,feather,v=>feather=(int)v);
            Field("Radius px",1,32,radius,v=>radius=(int)v);
            var row=Row();
            foreach(var id in new[]{"grow","shrink","feather"})row.Children.Add(Icon(id,id));
            regionPanel.Children.Add(row);
            if(shape==SelectionShape.Wand)Switch("Contiguous",contiguous,v=>contiguous=v);
        }
        else
        {
            Field("Close gaps",0,16,gaps,v=>gaps=(int)v);
            Field("Expand px",0,4,expand,v=>expand=(int)v);
        }
        if(regionTool=="bucket" || shape==SelectionShape.Wand)
        {
            Field("Tolerance",0,255,tolerance,v=>tolerance=(int)v);
            Switch("All visible layers",visibleReference,v=>visibleReference=v);
        }
        Switch("Anti-alias",smooth,v=>smooth=v);
        var actions=Row();
        actions.Children.Add(Icon("None","none"));actions.Children.Add(Icon("Reselect","reselect"));
        actions.Children.Add(Icon("Move","transform"));regionPanel.Children.Add(actions);
    }

    private bool RegionKey(Key key)
    {
        if(regionTool==null)return false;
#if STAGE5B
        if(ObjectTool && ObjectKey(key))return true;
#endif
        if(key==Key.C && modifiers==KeyModifiers.None){centerKey=true;return true;}
        if(key==Key.Escape)
        {
            if(overlay.Path.Count>0){overlay.Path.Clear();regionDown=false;overlay.InvalidateVisual();}
            else LeaveRegion();
            return true;
        }
        if(key==Key.Enter && floating!=null){ApplyTransform();return true;}
        if(key==Key.Enter && shape==SelectionShape.Polygon){FinishShape();return true;}
        return floating!=null && key!=Key.Space;
    }

    private void FinishShape()
    {
        if(overlay.Path.Count<(shape is SelectionShape.Polygon or SelectionShape.Lasso?3:2))return;
        Doc.ReplaceSelection(Doc.ShapeMask(shape,overlay.Path,smooth),gestureMode,feather);
        overlay.Path.Clear();regionDown=false;UpdateOutline();
    }

    private bool RegionInput(Point screen,Phase phase)
    {
        if(regionTool==null)return false;
        var p=board.View.Inverse(screen.X*board.Scale,screen.Y*board.Scale);
        #if STAGE5B
        if(ObjectTool){ObjectInput(new(p.X,p.Y,painter.Current.Size),phase);return true;}
#endif
        if(floating!=null){TransformInput(p,phase);return true;}
        var path=overlay.Path;
        if(shape==SelectionShape.Polygon && path.Count>0 && phase is Phase.Hover or Phase.Up or Phase.Move)
        {
            overlay.Hover=p;overlay.InvalidateVisual();return true;
        }
        if(phase==Phase.Cancel){path.Clear();regionDown=false;overlay.InvalidateVisual();return true;}
        if(phase==Phase.Down)
        {
            if(path.Count==0)
            {
                bool shift=modifiers.HasFlag(KeyModifiers.Shift),altKey=modifiers.HasFlag(KeyModifiers.Alt);
                gestureMode=shift && altKey?SelectionMode.Intersect:shift?SelectionMode.Add:altKey?SelectionMode.Subtract:mode;
            }
            int x=(int)Math.Floor(p.X),y=(int)Math.Floor(p.Y);
            if(regionTool=="bucket" || shape==SelectionShape.Wand)
            {
                if((uint)x>=Doc.Width || (uint)y>=Doc.Height)return true;
                #if STAGE5B
                if(regionTool=="bucket")Edit(()=>notice.Text=Doc.ReferenceFill(x,y,painter.Color,tolerance,visibleReference,refOnly,pathFill,includePath,gaps,expand,smooth)?"":"Check the target and reference layers.");
#else
                if(regionTool=="bucket")Edit(()=>notice.Text=Doc.Fill(x,y,painter.Color,tolerance,visibleReference,gaps,expand,smooth)?"":"Layer is locked or hidden.");
                #endif
                else {Doc.ReplaceSelection(Doc.Flood(x,y,tolerance,contiguous,visibleReference,smooth:smooth),gestureMode,feather);UpdateOutline();}
                return true;
            }
            if(shape==SelectionShape.Polygon)
            {
                double Dist((double X,double Y) v)=>double.Hypot(v.X-p.X,v.Y-p.Y)*board.View.Zoom/board.Scale;
                if(path.Count>=3 && (Dist(path[0])<10 || Environment.TickCount64-lastCorner<400 && Dist(path[^1])<8))
                    FinishShape();
                else {path.Add(p);lastCorner=Environment.TickCount64;overlay.Shape=shape;overlay.InvalidateVisual();}
                return true;
            }
            regionDown=true;origin=p;path.Clear();path.Add(p);overlay.Shape=shape;
        }
        else if(regionDown && phase is Phase.Move or Phase.Up)
        {
            if(shape==SelectionShape.Lasso){if(phase!=Phase.Up || double.Hypot(path[^1].X-p.X,path[^1].Y-p.Y)*board.View.Zoom<16)path.Add(p);}
            else
            {
                double dx=p.X-origin.X,dy=p.Y-origin.Y;
                if(square || modifiers.HasFlag(KeyModifiers.Control))
                {
                    double size=Math.Max(Math.Abs(dx),Math.Abs(dy));
                    dx=Math.CopySign(size,dx);dy=Math.CopySign(size,dy);
                }
                path.Clear();path.Add(centered || centerKey?(origin.X-dx,origin.Y-dy):origin);
                path.Add((origin.X+dx,origin.Y+dy));
            }
            if(phase==Phase.Up){regionDown=false;FinishShape();path.Clear();}
        }
        overlay.InvalidateVisual();
        return true;
    }
}
