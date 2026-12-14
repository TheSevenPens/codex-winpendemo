using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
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
    private readonly TextBlock status=new() { VerticalAlignment=VerticalAlignment.Center, TextTrimming=TextTrimming.CharacterEllipsis };
    private readonly TextBlock notice=new() { HorizontalAlignment=HorizontalAlignment.Center, VerticalAlignment=VerticalAlignment.Top, IsHitTestVisible=false,Margin=new(12) };
    private readonly StackPanel options=new(),layers=new(),colors=new();
    private readonly StackPanel tools=Row();
    private readonly Menu menu=new();
    private readonly Grid root=new() { ColumnDefinitions=new("240,*,240"),RowDefinitions=new("Auto,34,*,43") };
    private readonly TextBox angle=new() { Width=60,MinWidth=48 };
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
        var b=new Button { Content=text,Padding=new(7,4),MinWidth=30,HorizontalContentAlignment=HorizontalAlignment.Center };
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

    private static Expander Section(string name,Control body) => new()
    {
        Header=name,Content=body,IsExpanded=true,HorizontalAlignment=HorizontalAlignment.Stretch,
        HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new(5)
    };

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
        Content=root;
        session=new AvaloniaPointerSession(this);
        var view=new MenuItem { Header="_View" };
        var bar=Row();
        var edit=new MenuItem { Header="_Edit" };
        var help=new MenuItem { Header="_Help" };
        menu.Items.Add(edit);menu.Items.Add(view);menu.Items.Add(help);
        BuildExtras(view,help,bar);
        foreach(var (key,label,icon,shortcut) in new (string,string,string,string?)[]
        {
            ("fit","Fit","Fit","Ctrl+0"),("actual","Actual pixels","100%","Ctrl+1"),
            ("out","Zoom out","−","Ctrl+OemMinus"),("in","Zoom in","+","Ctrl+OemPlus"),
            ("left","Rotate left","↶",null),("reset","Reset rotation","0°",null),
            ("right","Rotate right","↷",null),("h","Mirror left–right","⇆",null),("v","Mirror top–bottom","⇅",null)
        })
        {
            Register(key,label,shortcut??"",()=>Navigate(key));
            view.Items.Add(CommandItem(key));
            if(key=="in") bar.Children.Add(zoom);
            if(key=="reset") bar.Children.Add(angle);
            bar.Children.Add(Icon(icon,key));
        }
        angle.KeyDown+=(_,e)=>{ if(e.Key==Key.Enter) { ApplyAngle();board.Focus();e.Handled=true; } };
        angle.LostFocus+=(_,_)=>ApplyAngle();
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
        Put(menu,0,0,3);
        Put(new TextBlock { Text="Untitled",Margin=new(14,6),FontWeight=FontWeight.SemiBold },0,1,3);
        var dock=new StackPanel { Spacing=4, Margin=new(5) };
        dock.Children.Add(Section("Tools",tools));
        var header=Row();
        header.Children.Add(new TextBlock { Text="Brush",VerticalAlignment=VerticalAlignment.Center });
        header.Children.Add(Icon("Settings…","settings"));
        var section=Section("Brush options",options);
        section.Header=header;dock.Children.Add(section);
        dock.Children.Add(Section("Color",colors));
        Put(new ScrollViewer { Content=dock },0,2);
        Put(board,1,2);Put(notice,1,2);
        Put(new ScrollViewer { Content=Section("Layers",layers),Margin=new(5) },2,2);
        var bottom=new Grid { ColumnDefinitions=new("*,Auto"),Margin=new(10,0) };
        bottom.Children.Add(status);Grid.SetColumn(bar,1);bottom.Children.Add(bar);Put(bottom,0,3,3);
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
        BuildTools(edit);
        Put(settingsPanel,1,2);
        Closing+=ConfirmClose;
    }

    private void Palette()
    {
        Resources["WorkspaceBrush"]=new SolidColorBrush(Color.Parse(ActualThemeVariant==ThemeVariant.Dark ? "#191C20" : "#BAC2CA"));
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

    private void ApplyAngle()
    {
        if(double.TryParse(angle.Text,out var degrees) && double.IsFinite(degrees))
            board.View.Set(board.W/2,board.H/2,angle:degrees);
        board.Refresh();
    }

    private void Navigate(string command)
    {
        var v=board.View;
        double x=board.W/2,y=board.H/2;
        switch(command)
        {
            case "fit": v.Fit(board.W,board.H);break;
            case "actual": v.Set(x,y,1);break;
            case "in": case "out": v.Step(command=="in"?1:-1,x,y);break;
            case "left": case "right": v.Set(x,y,angle:Math.Round(v.Angle)+(command=="left"?-15:15));break;
            case "reset": v.Set(x,y,angle:0);break;
            case "h": case "v": v.Set(x,y,flipX:command=="h",flipY:command=="v");break;
        }
        board.Refresh();
    }

    private void UpdateStatus()
    {
        var v=board.View;
        if(!angle.IsFocused) angle.Text=v.Angle.ToString("0.##");
        zoom.Content=$"{v.Zoom:P0} ▾";
        status.Text=$"{v.Zoom:P0} · {v.Angle:0.#}° {(v.Horizontal?"H":"")}{(v.Vertical?"V":"")} · {Info()} · 4000 × 3000";
    }

    private void Keys(object? sender,KeyEventArgs e)
    {
        if(e.Key==Key.Escape && settingsPanel.IsVisible) { HideSettings();e.Handled=true;return; }
        if(e.Source is TextBox or NumericUpDown) return;
        if(e.Key==Key.Space) { space=true;e.Handled=true; }
        else if(e.KeyModifiers==KeyModifiers.Control && e.Key is Key.Add or Key.Subtract)
            e.Handled=registry.Execute(e.Key==Key.Add?"Ctrl+OemPlus":"Ctrl+OemMinus");
        else ToolKey(e);
    }

    private void Mouse(object? sender,PointerEventArgs e)
    {
        if(e.Pointer.Type!=PointerType.Mouse) return;
        var point=e.GetPosition(board);
        bool down=e.GetCurrentPoint(board).Properties.IsLeftButtonPressed;
        if(e is PointerPressedEventArgs && down) { board.Focus();e.Pointer.Capture(board); }
        Pointer(point,down,e is PointerPressedEventArgs);
        if(!down && e is PointerReleasedEventArgs) e.Pointer.Capture(null);
    }

    private void Pointer(Point p,bool down,bool start)
    {
        board.CursorPoint=p;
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
        var o=board.PointToScreen(default);
        var local=stream.Convert(p,maximum,p.DesktopX-o.X,p.DesktopY-o.Y);
        var pos=new Point(local.X/board.Scale,local.Y/board.Scale);
        bool inside=new Rect(board.Bounds.Size).Contains(pos);
        if(GuardPanel(local.Phase,pos,inside)) return;
        if(space || pan!=null) { Pointer(pos,local.Pressure>0,inside && local.Phase==Phase.Down);return; }
        board.CursorPoint=inside ? pos : null;
        var mapped=board.View.Transform(local);
        packets?.Add(mapped);
        Feed(mapped,inside);
        board.InvalidateVisual();
    }
}
