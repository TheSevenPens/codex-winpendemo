using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Styling;
using Pen.Controls;
using Pen.Interaction;

namespace Pen.ControlGallery;

internal sealed class ReadoutExamples : StackPanel
{
    public ReadoutExamples(Action<string> log, bool showChart = false)
    {
        Spacing = Compact.Gap;
        var grid = new ReadoutGrid("Pointer", "Pad DIPs", "Pressure", "Tilt X, Y", "Buttons");
        var fields = grid.Fields;
        var history = new Queue<double>();
        var chart = new PressureChart(history);
        void Add(double p)
        {
            if (history.Count == Telemetry.HistoryLength) history.Dequeue();
            history.Enqueue(p);
            chart.InvalidateVisual();
        }
        var pad = new Border
        {
            Height = 90, CornerRadius = new(4), BorderThickness = new(1),
            Child = new TextBlock { Text = "Press and drag here", HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center }
        };
        AutomationProperties.SetName(pad, "Sample pointer");
        void StylePad()
        {
            var colors = Compact.Palette(ActualThemeVariant == ThemeVariant.Dark);
            pad.Background = colors.Selected;
            pad.BorderBrush = colors.Outline;
            fields["Pressure"].Foreground = colors.Emphasis;
        }
        ActualThemeVariantChanged += (_, _) => StylePad();
        StylePad();

        IPointer? active = null;
        void Sample(PointerEventArgs e)
        {
            var point = e.GetCurrentPoint(pad);
            var p = point.Properties;
            bool pen = e.Pointer.Type == PointerType.Pen;
            if (showChart && pen) Add(p.Pressure);
            fields["Pointer"].Text = e.Pointer.Type.ToString();
            fields["Pad DIPs"].Text = $"{point.Position.X:F2}, {point.Position.Y:F2}";
            fields["Pressure"].Text = pen ? $"{p.Pressure:F4}" : "Unavailable";
            fields["Tilt X, Y"].Text = pen ? $"{p.XTilt:F1}°, {p.YTilt:F1}°" : "Unavailable";
            fields["Buttons"].Text = p.IsBarrelButtonPressed ? "Tip + barrel" : pen ? "Tip" : "Primary";
        }
        pad.PointerPressed += (_, e) =>
        {
            if (active != null || !e.GetCurrentPoint(pad).Properties.IsLeftButtonPressed) return;
            active = e.Pointer;
            active.Capture(pad);
            Sample(e);
        };
        pad.PointerMoved += (_, e) => { if (active == e.Pointer) Sample(e); };
        pad.PointerCaptureLost += (_, _) => active = null;
        pad.PointerReleased += (_, e) =>
        {
            if (active != e.Pointer) return;
            e.Pointer.Capture(null);
            log($"Held       {fields["Pointer"].Text} at {fields["Pad DIPs"].Text}");
        };

        var stress = new Button { Content = showChart ? "Ramp" : "Long values" };
        stress.Click += (_, _) =>
        {
            if (showChart)
            {
                for (int i = 0; i < Telemetry.HistoryLength; i++) Add(i / (Telemetry.HistoryLength - 1d));
                log("Example    Pressure ramp");
                return;
            }
            fields["Pointer"].Text = "Example";
            fields["Pad DIPs"].Text = "-123456.78, -987654.32";
            fields["Pressure"].Text = "1.0000";
            fields["Tilt X, Y"].Text = "-90.0°, 90.0°";
            fields["Buttons"].Text = "7 · tip, barrel 1, barrel 2";
            log("Example    Long values");
        };
        var reset = new Button { Content = "Reset" };
        reset.Click += (_, _) => {
            history.Clear();
            chart.InvalidateVisual();
            foreach (var field in fields.Values) field.Text = "—";
        };
        Children.Add(pad);
        if (showChart) Children.Add(new CollapsibleSection("Pressure history", chart, dense: true));
        Children.Add(new CollapsibleSection("Last sample", grid, dense: true));
        Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = Compact.Gap,
            Children = { stress, reset } });
    }
}
