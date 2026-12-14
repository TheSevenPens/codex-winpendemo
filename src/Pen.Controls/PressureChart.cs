using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Pen.Interaction;

namespace Pen.Controls;

/// <summary>Read-only rolling trace. Invalidate once after a batch of samples.</summary>
public sealed class PressureChart : Control
{
    private static readonly IPen Light = new Avalonia.Media.Pen(Compact.Light.Emphasis, 2);
    private static readonly IPen Dark = new Avalonia.Media.Pen(Compact.Dark.Emphasis, 2);
    private static readonly IPen Guide = new Avalonia.Media.Pen(Brush.Parse("#668296AF"));
    public IReadOnlyCollection<double> Samples { get; }

    public PressureChart(IReadOnlyCollection<double> samples)
    {
        Samples = samples ?? throw new ArgumentNullException(nameof(samples));
        Height = 84;
        AutomationProperties.SetName(this, $"Pressure history, last {Telemetry.HistoryLength} samples");
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    public Point PlotPoint(int age, double pressure)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(age);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(age, Telemetry.HistoryLength);
        return new(2 + Math.Max(0, Bounds.Width - 4) * (1 - age / (Telemetry.HistoryLength - 1d)),
            2 + Math.Max(0, Bounds.Height - 4) * (1 - Math.Clamp(pressure, 0, 1)));
    }

    public override void Render(DrawingContext context)
    {
        if (Bounds.Width <= 4 || Bounds.Height <= 4) return;
        var line = ActualThemeVariant == ThemeVariant.Dark ? Dark : Light;
        for (int i = 0; i <= 4; i++)
        {
            double y = PlotPoint(0, i / 4d).Y;
            context.DrawLine(Guide, new(0, y), new(Bounds.Width, y));
        }
        int age = Samples.Count;
        Point? last = null;
        foreach (double p in Samples)
        {
            if (--age >= Telemetry.HistoryLength) continue;
            if (!double.IsFinite(p)) { last = null; continue; }
            Point next = PlotPoint(age, p);
            if (last is Point start) context.DrawLine(line, start, next);
            else context.DrawEllipse(line.Brush, null, next, 1.5, 1.5);
            last = next;
        }
    }
}
