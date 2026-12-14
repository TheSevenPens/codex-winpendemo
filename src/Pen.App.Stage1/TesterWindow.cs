using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Pen.Interaction;
using Pen.Core;
using Brush = Pen.Core.Brush;
using Pen.Replay;
using WinPenKit;
using WinPenKit.Avalonia;

namespace Pen.App.Stage1;

public sealed partial class TesterWindow : Window
{
    private readonly TileCanvas canvas = new() { Cursor = new(StandardCursorType.Cross) };
    private readonly ComboBox brush = new() { ItemsSource = new[] { "Width","Opacity","Tilt direction","Tilt amount","Rotation" }, SelectedIndex = 0 };
    private Brush selected = new();
    private readonly TextBlock status = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly ComboBox api = new() { ItemsSource = new[] { "Avalonia Pointer" }, SelectedIndex = 0 };
    private readonly Telemetry data = new();
    private readonly PenStream stream = new();
    private readonly PressureChart chart;
    private readonly IPenSession session;
    private readonly Dictionary<string, TextBlock> fields = new();
    private bool running;
    private string? error;

    public TesterWindow()
    {
        Title = "Pen tester";
        Width = 960;
        Height = 680;
        MinWidth = 800;
        MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        session = new AvaloniaPointerSession(this);
        chart = new(data) { Height = 92 };
        var header = new Grid { ColumnDefinitions = new("Auto,Auto,Auto,Auto,Auto,*"), Margin = new(20, 12) };
        header.Children.Add(new TextBlock { Text = Title, FontSize = 21, FontWeight = FontWeight.SemiBold,
            VerticalAlignment = VerticalAlignment.Center });
        var label = new TextBlock { Text = "Input API", Margin = new(30, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(label, 1);
        Grid.SetColumn(api, 2);
        Grid.SetColumn(brush,3);
        brush.Margin = new(10,0);
        var clear = new Button { Content = "Clear" };
        Grid.SetColumn(clear,4);
        header.Children.Add(brush);
        header.Children.Add(clear);
        Grid.SetColumn(status, 5);
        clear.Click += (_,_) => ClearInk();
        brush.SelectionChanged += (_,_) =>
        {
            selected = new((BrushKind)brush.SelectedIndex);
            HideOutline();
        };
        status.HorizontalAlignment = HorizontalAlignment.Right;
        header.Children.Add(label);
        header.Children.Add(api);
        header.Children.Add(status);

        var panel = new StackPanel { Margin = new(20, 18), Spacing = 10 };
        panel.Children.Add(Heading("READOUTS"));
        foreach (string key in new[] { "Pointer", "Desktop px", "Canvas px", "Pressure", "Raw / max",
            "Tilt X, Y", "Azimuth, altitude", "Twist", "Buttons", "Cursor", "Eraser", "Proximity", "Samples/s" })
        {
            var row = new Grid { ColumnDefinitions = new("Auto,*") };
            row.Children.Add(new TextBlock { Text = key, Opacity = 0.75 });
            var value = new TextBlock { Text = "—", TextAlignment = TextAlignment.Right, TextWrapping = TextWrapping.Wrap };
            Grid.SetColumn(value, 1);
            row.Children.Add(value);
            fields.Add(key, value);
            panel.Children.Add(row);
        }
        fields["Proximity"].Text = "Unavailable";
        panel.Children.Add(Heading("PRESSURE  /  LAST 180 SAMPLES"));
        panel.Children.Add(chart);
        panel.Children.Add(new TextBlock { Text = "Tester only. No layers, undo, zoom, colors or saving. Eraser draws red. Touch is ignored.",
            TextWrapping = TextWrapping.Wrap, FontSize = 12, Opacity = 0.75 });
        var sidebar = new ScrollViewer { Content = panel };
        var root = new Grid { RowDefinitions = new("Auto,*"), ColumnDefinitions = new("*,320") };
        Grid.SetColumnSpan(header, 2);
        Grid.SetRow(canvas, 1);
        Grid.SetRow(sidebar, 1);
        Grid.SetColumn(sidebar, 1);
        root.Children.Add(header);
        root.Children.Add(canvas);
        root.Children.Add(sidebar);
        Content = root;

        canvas.PointerMoved += OtherPointer;
        canvas.PointerPressed += OtherPointer;
        canvas.PointerReleased += OtherPointer;
        canvas.PointerExited += (_,_) => HideOutline();
        canvas.PointerCaptureLost += (_,_) =>
        {
            if (mouse) { canvas.LoseCapture(); mouse=false; Wake(); }
        };
        Deactivated += (_,_) => CancelInk();
        Opened += (_, _) =>
        {
            Win32Properties.AddWndProcHookCallback(this, TabletGestures.Hook);
            error = session.Start(TryGetPlatformHandle()?.Handle ?? 0);
            running = true;
            ClampWindow();
            Wake();
        };
        Activated += (_, _) => session.OnActivated();
        ScalingChanged += (_, _) =>
        {
            session.RefreshMapping();
            ClampWindow();
            canvas.Resize();
        };
        AddHandler(PointerMovedEvent, (_, _) => Wake(), handledEventsToo: true);
        AddHandler(PointerPressedEvent, (_, _) => Wake(), handledEventsToo: true);
        AddHandler(PointerReleasedEvent, (_, _) => Wake(), handledEventsToo: true);
        Closed += (_, _) =>
        {
            running = false;
            session.Dispose();
            canvas.Dispose();
            Win32Properties.RemoveWndProcHookCallback(this, TabletGestures.Hook);
        };
    }

    private static TextBlock Heading(string text) => new()
    {
        Text = text, FontSize = 12, FontWeight = FontWeight.Bold, Foreground = Brushes.Teal, Margin = new(0, 6)
    };

    private void OtherPointer(object? sender, PointerEventArgs e)
    {
        if (replaying || e.Pointer.Type == PointerType.Pen || (!mouse && canvas.Ink.Active))
            return;
        var device = e.Pointer.Type == PointerType.Touch ? Device.Touch : Device.Mouse;
        if (data.Device != device)
        {
            data.OtherPointer(device);
            foreach (var field in fields.Values) field.Text = "—";
            fields["Pointer"].Text = device.ToString();
        }
        var position = e.GetPosition(canvas) * RenderScaling;
        bool down = e.GetCurrentPoint(canvas).Properties.IsLeftButtonPressed;
        if (canvas.PointerAllowed(device==Device.Touch,mouse,down))
        {
            if (down && !mouse && e is PointerPressedEventArgs)
            {
                mouse = true;
                e.Pointer.Capture(canvas);
                canvas.Ink.Brush = mouseBrush;
                canvas.Ink.Feed(new Sample { X=position.X,Y=position.Y,Pressure=1,Phase=Phase.Down });
            }
            else if (mouse)
            {
                canvas.Ink.Feed(new Sample { X=position.X,Y=position.Y,Pressure=1,Phase=down ? Phase.Move : Phase.Up });
                if (!down) { mouse = false; e.Pointer.Capture(null); }
            }
            Wake();
        }
        var origin = canvas.PointToScreen(default);
        fields["Canvas px"].Text = $"{position.X:F2}, {position.Y:F2}";
        fields["Desktop px"].Text = $"{origin.X + position.X:F2}, {origin.Y + position.Y:F2}";
    }

    private bool mouse, replaying;
    private static readonly Brush mouseBrush = new(Size: 10);
    private long lastPoint;
    private List<Sample>? received;

    private void HideOutline()
    {
        if (canvas.Outline == null) return;
        canvas.Leave();
        canvas.InvalidateVisual();
    }

    private void CancelInk()
    {
        mouse = false;
        canvas.Ink.End(false);
        HideOutline();
        Wake();
    }

    private void ClearInk()
    {
        CancelInk();
        while (session.HasNewData)
            foreach (var pending in session.DrainPoints()) stream.Convert(pending,session.MaxPressure,0,0);
        canvas.Ink.Clear();
        Wake();
    }

    private void ClampWindow()
    {
        if (Screens.ScreenFromWindow(this) is not { } screen || WindowState != WindowState.Normal) return;
        var area = screen.WorkingArea;
        var frame = FrameSize ?? ClientSize;
        var trim = frame - ClientSize;
        Width = Math.Min(Width, area.Width / RenderScaling - trim.Width);
        Height = Math.Min(Height, area.Height / RenderScaling - trim.Height);
        int w = (int)Math.Ceiling((Width + trim.Width) * RenderScaling);
        int h = (int)Math.Ceiling((Height + trim.Height) * RenderScaling);
        Position = new(Math.Clamp(Position.X, area.X, Math.Max(area.X, area.Right - w)),
            Math.Clamp(Position.Y, area.Y, Math.Max(area.Y, area.Bottom - h)));
    }

    private bool scheduled;
    private int callbacks;
    private void Wake()
    {
        if (!running || scheduled) return;
        scheduled = true;
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (running) RequestAnimationFrame(Frame);
        }, Avalonia.Threading.DispatcherPriority.Background);
    }

    private void Frame(TimeSpan elapsed)
    {
        scheduled = false;
        callbacks++;
        if (!running) return;
        long now = Environment.TickCount64;
        if (!replaying && session.HasNewData)
        {
            Span<PenPoint> batch = stackalloc PenPoint[256];
            int count;
            PenPoint? latest = null;
            while ((count = session.DrainPoints(batch)) > 0)
                foreach (var point in batch[..count])
                {
                    Accept(point, now);
                    latest = point;
                }
            if (latest is { } p) ShowPoint(p);
        }
        if (!mouse && !replaying && canvas.Ink.Active && now-lastPoint>500) CancelInk();
        Present();
        if (data.Device == Device.Pen)
        {
            int rate = data.Rate(now);
            fields["Samples/s"].Text = rate > 0 ? rate.ToString() : "No new samples";
        }
        status.Text = error ?? data.Status(now);
        if (data.Rate(now) > 0 && !replaying) Wake();
    }

    private void Present()
    {
        canvas.Ink.Preview();
        if (canvas.Upload()==0 && canvas.Outline != null) canvas.InvalidateVisual();
    }

    private void Accept(PenPoint p, long now, int? maximum = null)
    {
        var w = this.PointToScreen(default);
        var c = canvas.TranslatePoint(default, this)!.Value;
        var view = new Viewport(canvas.Bounds.Width, canvas.Bounds.Height, RenderScaling);
        var local = view.Local(p.DesktopX, p.DesktopY, w.X, w.Y, c.X, c.Y);
        var sample = stream.Convert(p, maximum ?? session.MaxPressure, local.X, local.Y);
        data.Accept(sample, now);
        lastPoint = now;
        if (mouse) CancelInk();
        received?.Add(sample);
        canvas.Ink.Brush = selected;
        canvas.Ink.Feed(sample);
        if (selected.Kind >= BrushKind.TiltDirection && p.IsInProximity &&
            sample.X>=0 && sample.Y>=0 && sample.X<canvas.Paper.Width && sample.Y<canvas.Paper.Height)
            canvas.Outline = (sample,selected.Shape(sample));
        else HideOutline();
    }

    private long lastReadout;
    private void ShowPoint(PenPoint p)
    {
        // Only text layout is throttled. Every pressure value still reaches the chart.
        long now = Environment.TickCount64;
        chart.InvalidateVisual();
        if (data.Latest.Phase==Phase.Move && now-lastReadout<32) return;
        lastReadout=now;
        var s = data.Latest;
        fields["Pointer"].Text = "Pen";
        fields["Desktop px"].Text = $"{p.DesktopX:F2}, {p.DesktopY:F2}";
        fields["Canvas px"].Text = $"{s.X:F2}, {s.Y:F2}";
        fields["Pressure"].Text = $"{s.Pressure:F4}";
        fields["Raw / max"].Text = $"{p.Pressure} / {session.MaxPressure}";
        fields["Tilt X, Y"].Text = $"{s.TiltX:F1}°, {s.TiltY:F1}°";
        fields["Azimuth, altitude"].Text = $"{s.ScreenAzimuth:F1}°, {p.Altitude:F1}°";
        fields["Twist"].Text = data.SawRotation ? $"{s.Twist:F1}° · seen" : "0° · none yet";
        var b = stream.Buttons;
        List<string> buttons = [];
        if (b.IsTipDown) buttons.Add("tip");
        for (int i = 1; i <= 3; i++)
            if (b.IsBarrelDown(i)) buttons.Add($"barrel {i}");
        if (s.Eraser) buttons.Add("eraser");
        fields["Buttons"].Text = $"{b.LastRawButtons} · {(buttons.Count == 0 ? "none" : string.Join(", ", buttons))}";
        fields["Cursor"].Text = s.Eraser ? "Eraser" : "Pen";
        fields["Eraser"].Text = s.Eraser ? "Yes" : "No";
        fields["Proximity"].Text = session.Capabilities.HasFlag(PenCapabilities.Proximity)
            ? (p.IsInProximity ? "In range" : "Out of range") : "Unavailable";
    }
}
