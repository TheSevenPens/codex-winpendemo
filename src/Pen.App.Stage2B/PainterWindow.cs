using Pen.Controls;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using WinPenKit;
using WinPenKit.Avalonia;
using Pen.Replay;
using Pen.Core;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow : Window
{
    private readonly Board board=new() { ClipToBounds=true, Cursor=new(StandardCursorType.Cross) };
    private readonly StatusBar status;
    private readonly TextBlock notice=new() { HorizontalAlignment=HorizontalAlignment.Center, VerticalAlignment=VerticalAlignment.Top, IsHitTestVisible=false,Margin=new(12) };
    private readonly StackPanel options=new(),layers=new(),colors=new();
    private ToolGroup tools=null!;
    private readonly Menu menu=new();
    private readonly Grid root=new() { ColumnDefinitions=new("240,*,240"),RowDefinitions=new("Auto,28,*,Auto") };
    private readonly ViewControls viewControls=new(showPresets:true,doubleTapReset:true);
    private readonly Dictionary<string,MenuItem> themes=[];
    private readonly IPenSession session;
    private readonly PenStream stream=new();
    private bool space,scheduled,closed;
    private Point? pan;
    private readonly bool testing;
    private static readonly string Preference=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SevenPensDemo","theme.txt");

    private static StackPanel Row() => new() { Orientation=Orientation.Horizontal,Spacing=3,VerticalAlignment=VerticalAlignment.Center };
    private static Button ButtonFor(string text,string name,Action execute)
    {
        var b=new Button { Content=text,Padding=new(6,1),MinWidth=26,MinHeight=0,Height=26,CornerRadius=new(4),VerticalContentAlignment=VerticalAlignment.Center,HorizontalContentAlignment=HorizontalAlignment.Center };
        ToolTip.SetTip(b,name);
        AutomationProperties.SetName(b,name);
        b.Click+=(_,_)=>execute();
        return b;
    }

    private static MenuItem Item(string name,Action action,string? shortcut=null)
    {
        var item=new MenuItem { Header=name,InputGesture=shortcut==null ? null : KeyGesture.Parse(shortcut) };
        item.Click+=(_,_)=>action();
        return item;
    }

    private void Put(Control c,int col,int row,int span=1)
    {
        Grid.SetRow(c,row); Grid.SetColumn(c,col); Grid.SetColumnSpan(c,span);
        root.Children.Add(c);
    }

    public PainterWindow(bool testing=false)
    {
        this.testing=testing;
        Title="Pen painter · Untitled";
        Width=1240;Height=800;MinWidth=900;MinHeight=540;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Resources["SliderHorizontalThumbHeight"]=16d;
        Resources["SliderHorizontalThumbWidth"]=16d;
        FontSize=Compact.Body;
        Content=root;
        session=new AvaloniaPointerSession(this);
        var view=new MenuItem { Header="_View" };
        status=new StatusBar(viewControls);
        var edit=new MenuItem { Header="_Edit" };
        var help=new MenuItem { Header="_Help" };
        menu.Items.Add(edit);menu.Items.Add(view);menu.Items.Add(help);
        BuildExtras(view,help);
        foreach(var (key,label,_,shortcut) in ViewControls.Commands)
        {
            Register(key,label,shortcut??"",()=>Navigate(key));
            view.Items.Add(CommandItem(key));
        }
        viewControls.CommandRequested+=key=>registry[key].Run();
        viewControls.ZoomRequested+=percent=>registry["zoom"+percent].Run();
        viewControls.AngleCommitted+=degrees=>
        {
            board.View.Set(board.W/2,board.H/2,angle:degrees);
            board.Refresh();
        };
        var theme=new MenuItem { Header="Theme" };
        foreach(string name in new[]{"System","Light","Dark"})
        {
            var item=Item(name,()=>ApplyTheme(name,true));
            item.ToggleType=MenuItemToggleType.Radio;
            themes.Add(name,item);theme.Items.Add(item);
        }
        view.Items.Add(theme);
        ActualThemeVariantChanged+=(_,_)=>Palette();
        ApplyTheme(!testing && File.Exists(Preference) ? File.ReadAllText(Preference) : "System",false);
        BuildTools(edit);
        BuildLayout();
#if STAGE3B
        Title="Pen painter · Stage 3B · Untitled";
        board.Guides=painter;
#endif
#if STAGE3C
        SetupOverlay();
#if STAGE4A
        SetupPages(view,help);
#if STAGE5A
        SetupVectors(view);
#endif
#endif
#endif
        board.Changed+=UpdateStatus;
        board.Focusable=true;
        board.PointerWheelChanged+=(_,e)=>
        {
            var p=e.GetPosition(board)*board.Scale;
            board.View.Step(Math.Sign(e.Delta.Y),p.X,p.Y);board.Refresh();e.Handled=true;
        };
        board.PointerPressed+=Mouse;
        board.PointerMoved+=Mouse;
        board.PointerReleased+=Mouse;
        board.PointerExited+=(_,_)=>{board.CursorPoint=null;board.InvalidateVisual();};
        AddHandler(PointerMovedEvent,(_,_)=>Wake(),handledEventsToo:true);
        AddHandler(PointerPressedEvent,(_,_)=>Wake(),handledEventsToo:true);
        AddHandler(PointerReleasedEvent,(_,_)=>Wake(),handledEventsToo:true);
        AddHandler(KeyDownEvent,Keys,Avalonia.Interactivity.RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent,(_,e)=>{if(e.Key==Key.Space) space=false; ReleaseKey(e.Key);},Avalonia.Interactivity.RoutingStrategies.Tunnel);
        Opened+=(_,_)=>{
            Win32Properties.AddWndProcHookCallback(this,TabletGestures.Hook);
            notice.Text=session.Start(TryGetPlatformHandle()?.Handle??0);
            board.Focus();board.LayoutChanged();Palette();
        };
        Closed+=(_,_)=>{closed=true;session.Dispose();board.Dispose();};
        Activated+=(_,_)=>session.OnActivated();
        Deactivated+=(_,_)=>{space=false;pan=null;Cancel();};
        ScalingChanged+=(_,_)=>{session.RefreshMapping();board.LayoutChanged();};
        Put(settingsPanel,1,2);
        #if STAGE4A
        Closing+=ClosePages;
#else
        Closing+=ConfirmClose;
#endif
    }

    private void Palette()
    {
        StyleLayout();
        Resources["WorkspaceBrush"]=new SolidColorBrush(Color.Parse(ActualThemeVariant==ThemeVariant.Dark ? "#191C20" : "#D5DCE6"));
        board.Workspace=(IBrush)Resources["WorkspaceBrush"]!;
        board.InvalidateVisual();
    }

    private void ApplyTheme(string name,bool save)
    {
        RequestedThemeVariant=name=="Light" ? ThemeVariant.Light : name=="Dark" ? ThemeVariant.Dark : ThemeVariant.Default;
        foreach(var pair in themes) pair.Value.IsChecked=pair.Key==name;
        if(!testing && save)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Preference)!);
            File.WriteAllText(Preference,name);
        }
    }

    private void Navigate(string command)
    {
        board.View.Navigate(command,board.W,board.H,Doc.Width,Doc.Height);
        board.Refresh();
    }

    private void UpdateStatus()
    {
        UpdateSelection();
        var v=board.View;
        viewControls.Refresh(v.Zoom,v.Angle,v.Horizontal,v.Vertical);
        status.Text=$"{v.Zoom:P0} · {v.Angle:0.#}° {(v.Horizontal?"H":"")}{(v.Vertical?"V":"")} · {Info()} · {Doc.Width} × {Doc.Height}";
#if STAGE4A
        RefreshTabs();
#if STAGE5A
        UpdateVectors();
#endif
#endif
    }

    private void Keys(object? sender,KeyEventArgs e)
    {
        if(e.Key==Key.Escape && e.Source is Visual source &&
            source.FindAncestorOfType<Pen.Controls.NumericSetting>() is { } setting && setting.IsEditing) return;
        if(e.Key==Key.Escape && (viewControls.IsEditingAngle || curve?.IsEditing==true)) return;
        if(e.Key==Key.Escape && settingsPanel.IsVisible) { settingsPanel.Dismiss();e.Handled=true;return; }
        if(settingsPanel.IsVisible && e.Source is Visual child &&
            child.FindAncestorOfType<Pen.Controls.SettingsPanel>()!=null &&
            e.Key is Key.Space or Key.Tab) return;
        if(e.Source is TextBox or NumericUpDown) return;
#if STAGE4A
        if(empty.IsVisible && !(e.KeyModifiers==KeyModifiers.Control && e.Key is Key.N or Key.O))return;
#endif
#if STAGE3C
        modifiers=e.KeyModifiers;
        if(RegionKey(e.Key)){e.Handled=true;return;}
#endif
        if(e.Key==Key.Space) { space=true;e.Handled=true; }
        else if(e.KeyModifiers==KeyModifiers.Control && e.Key is Key.Add or Key.Subtract)
            e.Handled=registry.Execute(e.Key==Key.Add?"Ctrl+OemPlus":"Ctrl+OemMinus");
        else ToolKey(e);
    }

    private void Mouse(object? sender,PointerEventArgs e)
    {
        if(e.Pointer.Type!=PointerType.Mouse) return;
#if STAGE5B
        modifiers=e.KeyModifiers;
#endif
        var point=e.GetPosition(board);
        bool down=e.GetCurrentPoint(board).Properties.IsLeftButtonPressed;
        if(e is PointerPressedEventArgs && down) { board.Focus();e.Pointer.Capture(board); }
        Pointer(point,down,e is PointerPressedEventArgs);
        if(!down && e is PointerReleasedEventArgs) e.Pointer.Capture(null);
    }

    private void Pointer(Point p,bool down,bool start)
    {
        board.CursorPoint=p;
#if STAGE3B
#if STAGE3C
        if(!space && RegionInput(p,start?Phase.Down:down?Phase.Move:Phase.Up))return;
#endif
        if(DragGuide(p,start?Phase.Down:down?Phase.Move:Phase.Up))return;
#endif
        if(start && space) pan=p;
        if(pan is { } last)
        {
            board.View.Pan((p.X-last.X)*board.Scale,(p.Y-last.Y)*board.Scale);
            pan=down?p:null;
            board.Refresh();
        }
        else MousePaint(p,down,start);
        board.InvalidateVisual();
    }

    private void Wake()
    {
        if(scheduled || closed) return;
        scheduled=true;
        RequestAnimationFrame(_=>
        {
            scheduled=false;
            if(closed) return;
            Drain();
            Flush();
        });
    }

    private void Drain()
    {
        Span<PenPoint> buf=stackalloc PenPoint[256];
        int count;
        while((count=session.DrainPoints(buf))>0)
            foreach(var p in buf[..count]) Receive(p,session.MaxPressure);
    }

    private void Receive(PenPoint p,int maximum)
    {
        #if STAGE4A
        if(empty.IsVisible)return;
#endif
        var o=board.PointToScreen(default);
        var local=stream.Convert(p,maximum,p.DesktopX-o.X,p.DesktopY-o.Y);
        var pos=new Point(local.X/board.Scale,local.Y/board.Scale);
        bool inside=new Rect(board.Bounds.Size).Contains(pos);
        if(GuardPanel(local.Phase,pos,inside)) return;
#if STAGE3B
#if STAGE3C
        if(!space && (inside || regionDown) && RegionInput(pos,local.Phase))return;
#endif
        if(DragGuide(pos,local.Phase))return;
#endif
        if(space || pan!=null) { Pointer(pos,local.Pressure>0,inside && local.Phase==Phase.Down);return; }
        board.CursorPoint=inside ? pos : null;
        var mapped=board.View.Transform(local);
        packets?.Add(mapped);
        Feed(mapped,inside);
        board.InvalidateVisual();
    }
}
