using Pen.Controls;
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
    private readonly CompactSelector<BrushKind> brush = new("Brush", Enum.GetValues<BrushKind>(), BrushKind.Width,
        kind => kind switch
        {
            BrushKind.TiltDirection => "Tilt direction",
            BrushKind.TiltAmount => "Tilt amount",
            _ => kind.ToString()
        }, fieldWidth: 138);
    private Brush selected = new();
    private readonly TextBlock status = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly CompactSelector<string> api = new("Input API", ["Avalonia Pointer"], "Avalonia Pointer", fieldWidth: 154);
    private readonly Telemetry data = new();
    private readonly PenStream stream = new();
    private readonly PressureChart chart;
    private readonly IPenSession session;
    private readonly Dictionary<string, TextBlock> fields = new();
    private bool running;
    private string? error;

    public TesterWindow()
    {
        Title = "Pen tester · Stage 1";
        Width = 960;
        Height = 680;
        MinWidth = 800;
        MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        session = new AvaloniaPointerSession(this);
        chart = new(data) { Height = 84 };
        BuildLayout();
        brush.Changed += kind =>
        {
            selected = new(kind);
            HideOutline();
        };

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
