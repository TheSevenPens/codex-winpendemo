using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Pen.Core;
using Pen.Interaction;
using WinPenKit.Diagnostics;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    private async Task Workflow(SelfTest test)
    {
        int count=Doc.Count;
        var hex=colorEditor.GetVisualDescendants().OfType<TextBox>().Single();
        uint initial=palette.RGB;
        hex.Text="#4AC";
        colorEditor.Commit();
        bool channels=rgb[0].Value==68 && rgb[1].Value==170 && rgb[2].Value==204;
        rgb[0].Value=17;
        bool syncedHex=hex.Text=="#11AACC" && painter.Color==0xccaa11;
        Swap();
        bool swapped=colorEditor.Value==painter.Color && palette.Background==0xccaa11;
        Swap();
        test.Check("Color.Sync",channels && syncedHex && swapped && hex.Text=="#11AACC" && Doc.Count==count,
            "hex, RGB and swap stay synchronized without history");
        string saved=palette.Save();
        var favorite=(Button)favorites.Children[0];
        favorite.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        bool stored=palette.Slots[0]==0xccaa11;
        palette.RGB=0;
        RefreshColors();
        favorite.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        test.Check("Color.Favorites",stored && painter.Color==0xccaa11 && hex.Text=="#11AACC" &&
            rgb[0].Value==17 && rgb[1].Value==170 && rgb[2].Value==204 && Doc.Count==count,
            "saving and picking a favorite updates the brush without document edits");
        palette.Restore(saved);
        palette.RGB=initial;
        RefreshColors();
        alt=true;
        Process(new Sample { X=15,Y=15,Phase=Phase.Down,Pressure=1 });
        Process(new Sample { Phase=Phase.Up });
        alt=false;
        test.Check("T3.Alt",painter.Color==(Doc.Composite(15,15)&0xffffff) && Doc.Count==count,"pick without painting");
        palette.RGB=0x302010;RefreshColors();
        var centre=board.View.Inverse(board.W/2,board.H/2);
        ToggleCanvas();UpdateLayout();
        var now=board.View.Inverse(board.W/2,board.H/2);
        #if STAGE4A
        test.Check("DC.Canvas",!empty.IsVisible && overlay.IsVisible,"no empty state over canvas");
#endif
        bool reclaimed=!status.IsVisible && Math.Abs(board.Bounds.Bottom-root.Bounds.Bottom)*RenderScaling<=1.001;
        test.Check("Tab",double.Hypot(now.X-centre.X,now.Y-centre.Y)<1,"preserve center");
        ToggleCanvas();UpdateLayout();
        test.Check("Status.CanvasOnly",reclaimed && status.IsVisible && status.Bounds.Height>0,"footer hides and returns");
        ShowSettings();UpdateLayout();await Task.Delay(120);
        test.Check("BrushPreview",strip.Bounds.Width>200 && Math.Abs(strip.Bounds.Height-80)<1 &&
            strip.Source!=null && Doc.Count==count,strip.Bounds.ToString());
        test.Check("T6.plot",Math.Abs(curve!.Bounds.Width-curve.Bounds.Height)*RenderScaling<=1 && curve.Bounds.Width>100,curve.Bounds.ToString());
        Promote("Bend",true);
        test.Check("PromotionToggle",promotionToggles["Bend"].IsChecked==true &&
            dockNumbers.ContainsKey("Bend") && Doc.Count==count,"Bend shown without document edits");
        var originalCurve=curve;
        var editorBend=editorNumbers["Bend"];
        var promotedBend=dockNumbers["Bend"];
        editorBend.GetVisualDescendants().OfType<Slider>().Single().Value=45;
        bool linked=promotedBend.Value==45 && painter.Current.Bend==.45;
        painter.Current.Node(false,.2);
        painter.Current.Node(true,.75);
        originalCurve.Reset();
        test.Check("T6.reset",linked && curve==originalCurve && editorNumbers["Bend"]==editorBend &&
            dockNumbers["Bend"]==promotedBend && promotedBend.Value==0 && editorBend.Value==0 &&
            painter.Current.Low==0 && painter.Current.High==1 && painter.Current.Bend==0 && Doc.Count==count,
            "curve reset keeps both Bend controls attached without history");
        Promote("Bend",false);
        test.Check("PromotionToggle.Hide",promotionToggles["Bend"].IsChecked==false &&
            !dockNumbers.ContainsKey("Bend") && curve==originalCurve,"hide preserves settings panel");
        Promote("Opacity",false);Promote("Hardness",true);
        var fields=options.GetVisualDescendants().OfType<Slider>().ToArray();
        fields.Last().Value=42;
        UpdateLayout();
        var all=settingsPanel.GetVisualDescendants().OfType<Slider>().ToArray();
        var hardness=editorNumbers["Hardness"].GetVisualDescendants().OfType<Slider>().Single();
        bool synced=hardness.Value==42;
        hardness.Value=85;
        test.Check("Numeric.Peer",fields.Last().Value==85 && painter.Current.Hardness==.85
            && fields.Last().IsAttachedToVisualTree() && hardness.IsAttachedToVisualTree() && Doc.Count==count,
            "promoted edits preserve both control instances and history");
        var oldSize=painter.Current.Size;
        ResizeBrush(true);
        test.Check("Numeric.Shortcut",fields.First().Value==all.First().Value && all.First().Value>oldSize,
            "size shortcut updates both controls");
        fields.First().Value=oldSize;
        Choose(Tool.Pencil);Choose(Tool.Round);
        UpdateLayout();
        test.Check("Promote",fields.Length==2 && synced && options.GetVisualDescendants().OfType<Slider>().Last().Value==85,"Hardness both directions and switch");
        var outside=new Point(350,100);
        bool guarded=GuardPanel(Phase.Down,outside,true) && GuardPanel(Phase.Move,outside,true) && GuardPanel(Phase.Up,outside,true);
        test.Check("Dismiss",guarded && !settingsPanel.IsVisible && Doc.Count==count && !Doc.Active,"preview, dismissal and drag");
        ShowSettings();UpdateLayout();
        settingsPanel.Dismiss(consumeContact:true);
        test.Check("Dismiss.Queued",GuardPanel(Phase.Down,outside,true) && GuardPanel(Phase.Move,outside,true)
            && GuardPanel(Phase.Cancel,outside,true) && !GuardPanel(Phase.Down,outside,true)
            && Doc.Count==count && !Doc.Active,"routed press precedes queued down, cancel releases next contact");
        painter.Current.Hardness=1;
        double size=painter.Current.Size;
        Keys(this,new KeyEventArgs {Key=Key.OemCloseBrackets,Source=fields[0]});
        test.Check("Bracket",painter.Current.Size>size,"from slider");
        painter.Current.Size=size;
        Shortcuts();await Task.Delay(150);
        search!.Text="eraser";
        search.RaiseEvent(new KeyEventArgs {Key=Key.Escape,RoutedEvent=KeyDownEvent});
        await Task.Delay(180);
        ToolKey(new KeyEventArgs {Key=Key.E});ReleaseKey(Key.E);
        test.Check("Help",shortcuts==null && painter.Tool==Tool.Eraser,"search, Escape, E");
        Choose(Tool.Round);
        var old=Doc.Current;
        var target=Doc.Layers[0];
        var popup=layerList.Rows[target].ContextMenu!;
        popup.Open(layerList.Rows[target]);await Task.Delay(150);
        bool selected=Doc.Current==target;
        bool Hit(MenuItem item)
        {
            var top=TopLevel.GetTopLevel(item);
            var center=top==null?null:item.TranslatePoint(new Point(item.Bounds.Width/2,item.Bounds.Height/2),top);
            if(center==null || top!.InputHitTest(center.Value) is not Visual v) return false;
            return v==item || v.GetVisualAncestors().Contains(item);
        }
        int missed=popup.Items.OfType<MenuItem>().Count(m=>!Hit(m));
        popup.Close();
        async Task Inspect(MenuItem m)
        {
            if(!Hit(m)) {missed++;return;}
            if(m.Items.Count==0) return;
            m.IsSubMenuOpen=true;await Task.Delay(120);
            foreach(var child in m.Items.OfType<MenuItem>()) await Inspect(child);
            m.IsSubMenuOpen=false;
        }
        foreach(var m in menu.Items.OfType<MenuItem>()) await Inspect(m);
        test.Check("MenuCenters",missed==0,$"{missed} misses");
        registry["delete"].Run();
        bool deleted=!Doc.Layers.Contains(target);
        Edit(Doc.Undo);
        test.Check("LayerMenu",selected && deleted && Doc.Current==target,$"selected {selected}, deleted {deleted}, restored {Doc.Current==target}");
        SelectLayer(old);
        int before=Doc.Count;
        ToolKey(new KeyEventArgs {Key=Key.Back});
        test.Check("Clear",Doc.Count==before+1 && !old.Pixels.Any(p=>p!=0),"one edit");
        Edit(Doc.Undo);
        board.Focus();Activate();await Task.Delay(180);
    }
}
