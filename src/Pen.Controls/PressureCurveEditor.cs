using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Pen.Interaction;
using Stroke = Avalonia.Media.Pen;

namespace Pen.Controls;

/// <summary>Edits the two pressure thresholds of one brush using the painter's response function.</summary>
public sealed class PressureCurveEditor : Control
{
    private const double Pad = 10;
    private readonly Settings settings;
    private IPointer? pointer;
    private bool high;
    private double baseline;
    private double? sample;

    public event Action? Changed;
    public event Action? Committed;
    public event Action? Canceled;
    public bool IsEditing => pointer != null;

    /// <summary>Optional live input marker, independent of the editable curve.</summary>
    public double? SamplePressure
    {
        get => sample;
        set
        {
            sample = value is double n && double.IsFinite(n) ? Math.Clamp(n, 0, 1) : null;
            InvalidateVisual();
        }
    }

    public PressureCurveEditor(Settings settings)
    {
        this.settings = settings;
        Width = Height = 192;
        Focusable = true;
        AutomationProperties.SetName(this, "Pressure curve");
        AutomationProperties.SetHelpText(this, "Down selects low, Up selects high. Left and Right adjust the selected threshold.");
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
        GotFocus += (_, _) => InvalidateVisual();
        LostFocus += (_, _) => InvalidateVisual();
        PointerPressed += Begin;
        PointerMoved += (_, e) => { if (pointer == e.Pointer) Drag(e); };
        PointerReleased += (_, e) =>
        {
            if (pointer != e.Pointer) return;
            Drag(e);
            pointer = null;
            e.Pointer.Capture(null);
            if (Threshold != baseline) Committed?.Invoke();
        };
        PointerCaptureLost += (_, e) => { if (pointer == e.Pointer) Cancel(); };
        DetachedFromVisualTree += (_, _) => Cancel();
        KeyDown += HandleKey;
    }

    private double Threshold => high ? settings.High : settings.Low;

    private Rect Plot
    {
        get
        {
            double side = Math.Max(0, Math.Min(Bounds.Width, Bounds.Height) - 2 * Pad);
            return new Rect((Bounds.Width - side) / 2, (Bounds.Height - side) / 2, side, side);
        }
    }

    private void Begin(object? sender, PointerPressedEventArgs e)
    {
        if (IsEditing || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || Plot.Width == 0) return;
        Focus();
        high = e.GetPosition(this).Y < Plot.Center.Y;
        baseline = Threshold;
        pointer = e.Pointer;
        pointer.Capture(this);
        InvalidateVisual();
        Drag(e);
    }

    private void Drag(PointerEventArgs e)
    {
        e.Handled = true;
        if (Plot.Width > 0) SetThreshold((e.GetPosition(this).X - Plot.Left) / Plot.Width);
    }

    private void SetThreshold(double value)
    {
        double before = Threshold;
        settings.Node(high, value);
        if (Threshold == before) return;
        InvalidateVisual();
        Changed?.Invoke();
    }

    public void Cancel()
    {
        if (pointer is not { } active) return;
        pointer = null;
        if (active.Captured == this) active.Capture(null);
        SetThreshold(baseline);
        Canceled?.Invoke();
    }

    public void Reset()
    {
        Cancel();
        if (settings.Low == 0 && settings.High == 1 && settings.Bend == 0) return;
        settings.Low = settings.Bend = 0;
        settings.High = 1;
        InvalidateVisual();
        Changed?.Invoke();
        Committed?.Invoke();
    }

    private void HandleKey(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && IsEditing) { Cancel(); e.Handled = true; return; }
        if (IsEditing || e.KeyModifiers is not (KeyModifiers.None or KeyModifiers.Shift)) return;
        if (e.Key is Key.Up or Key.Down)
        {
            high = e.Key == Key.Up;
            InvalidateVisual();
        }
        else if (e.Key is Key.Left or Key.Right)
        {
            double before = Threshold;
            double step = e.KeyModifiers == KeyModifiers.Shift ? .1 : .01;
            SetThreshold(before + (e.Key == Key.Right ? step : -step));
            if (Threshold != before) Committed?.Invoke();
        }
        else return;
        e.Handled = true;
    }

    public override void Render(DrawingContext context)
    {
        var plot = Plot;
        if (plot.Width <= 0) return;
        var colors = Compact.Palette(ActualThemeVariant == ThemeVariant.Dark);
        Point At(double x, double y) => new(plot.Left + x * plot.Width, plot.Bottom - y * plot.Height);
        context.FillRectangle(colors.Surface, new Rect(Bounds.Size));
        var grid = new Stroke(colors.Divider);
        for (int i = 0; i <= 4; i++)
        {
            double n = i / 4d;
            context.DrawLine(grid, At(n, 0), At(n, 1));
            context.DrawLine(grid, At(0, n), At(1, n));
        }
        context.DrawLine(new Stroke(colors.Outline, 1, DashStyle.Dash), At(0, 0), At(1, 1));

        // Sample the active interval so even the narrowest allowed response has a smooth bend.
        var path = new StreamGeometry();
        using (var geometry = path.Open())
        {
            geometry.BeginFigure(At(0, 0), false);
            for (int i = 0; i <= 128; i++)
            {
                double x = settings.Low + (settings.High - settings.Low) * i / 128;
                geometry.LineTo(At(x, settings.Curve(x)));
            }
            geometry.LineTo(At(1, 1));
            geometry.EndFigure(false);
        }
        context.DrawGeometry(null, new Stroke(colors.Emphasis, 2), path);
        if (sample is double input)
        {
            double output = settings.Curve(input);
            var point = At(input, output);
            var guide = new Stroke(colors.Emphasis, 1, DashStyle.Dot);
            context.DrawLine(guide, At(input, 0), point);
            context.DrawLine(guide, At(0, output), point);
            context.DrawEllipse(Brushes.Orange, new Stroke(colors.Surface, 1), point, 5, 5);
        }
        void Handle(Point center, bool active)
        {
            context.DrawEllipse(Compact.Accent, new Stroke(colors.Surface, 1.5), center, 7, 7);
            if (active && IsFocused) context.DrawEllipse(null, new Stroke(colors.Emphasis, 1.5), center, 9, 9);
        }
        Handle(At(settings.Low, 0), !high);
        Handle(At(settings.High, 1), high);
    }
}
