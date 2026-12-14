using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Pen.Interaction;

namespace Pen.App.Stage1;

internal sealed class PressureChart(Telemetry data) : Control
{
    private static readonly IBrush Trace = Brush.Parse("#357DF5");
    private static readonly IPen Line = new Avalonia.Media.Pen(Trace, 2);
    private static readonly IPen GridLine = new Avalonia.Media.Pen(Brush.Parse("#508296AF"));

    public override void Render(DrawingContext context)
    {
        double width = Bounds.Width, height = Bounds.Height - 4;
        for (int i = 0; i <= 4; i++)
        {
            double y = 2 + height * i / 4;
            context.DrawLine(GridLine, new(0, y), new(width, y));
        }
        int index = 180 - data.History.Count;
        Point? last = null;
        foreach (double p in data.History)
        {
            Point next = new(index++ * width / 179, 2 + height * (1 - p));
            if (last is Point start) context.DrawLine(Line, start, next);
            else context.DrawEllipse(Trace, null, next, 1, 1);
            last = next;
        }
    }
}
