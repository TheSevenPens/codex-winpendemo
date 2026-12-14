using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Pen.Controls;
using Pen.Interaction;

namespace Pen.ControlGallery;

/// <summary>Exercise the painters' view math on a small asymmetric drawing.</summary>
internal sealed class ViewExamples : StackPanel
{
    private const int PaperWidth = 176, PaperHeight = 120;
    private readonly View view = new();
    private readonly ViewControls controls = new(showPresets: true, doubleTapReset: true);
    private readonly TextBlock readout = new() { HorizontalAlignment = HorizontalAlignment.Center };
    private readonly Paper paper = new();
    private readonly Action<string> log;

    public ViewExamples(Action<string> log)
    {
        this.log = log;
        Spacing = 8;
        var viewport = new Canvas
        {
            Height = 206, ClipToBounds = true, Background = Brush.Parse("#354052"), Children = { paper }
        };
        Children.Add(viewport);
        Children.Add(readout);
        Children.Add(controls);
        viewport.SizeChanged += (_, _) =>
        {
            if (viewport.Bounds.Width > 32) Navigate("fit", false);
        };
        controls.CommandRequested += id => Navigate(id, true);
        controls.ZoomRequested += percent =>
        {
            view.Set(viewport.Bounds.Width / 2, viewport.Bounds.Height / 2, percent / 100d);
            Refresh("Zoom");
        };
        controls.AngleCommitted += degrees =>
        {
            view.Set(viewport.Bounds.Width / 2, viewport.Bounds.Height / 2, angle: degrees);
            Refresh("Angle");
        };

        void Navigate(string id, bool report)
        {
            view.Navigate(id, viewport.Bounds.Width, viewport.Bounds.Height, PaperWidth, PaperHeight);
            Refresh(report ? ViewControls.Commands.Single(c => c.Id == id).Label : null);
        }
    }

    private void Refresh(string? action)
    {
        paper.RenderTransform = new MatrixTransform(new Matrix(view.A, view.B, view.C, view.D, view.X, view.Y));
        controls.Refresh(view.Zoom, view.Angle, view.Horizontal, view.Vertical);
        readout.Text = $"{view.Zoom:P0} · {view.Angle:0.##}°" +
            (view.Horizontal ? " · H" : "") + (view.Vertical ? " · V" : "");
        if (action != null) log($"{action}  {readout.Text}");
    }

    private sealed class Paper : Control
    {
        private readonly Geometry mountains = Geometry.Parse("M0 75 L39 37 63 60 105 19 147 61 161 51 176 65 V90 H0 Z");
        private readonly Geometry snow = Geometry.Parse("M80 44 L105 19 128 42 111 37 101 43 96 36 Z");
        private readonly Geometry coast = Geometry.Parse("M0 63 Q34 59 65 77 Q105 59 135 70 L176 58 V90 H0 Z");
        private readonly Geometry sail = Geometry.Parse("M121 60 L121 93 97 93 Z M125 71 L140 93 125 93 Z");
        private readonly Geometry hull = Geometry.Parse("M94 96 H144 L136 103 H104 Z");
        private readonly IBrush sky = Brush.Parse("#FBE8CE"), sun = Brush.Parse("#F47B51"),
            blue = Brush.Parse("#6284AC"), teal = Brush.Parse("#235A66"), sea = Brush.Parse("#51A5B2");

        public Paper()
        {
            Width = PaperWidth;
            Height = PaperHeight;
            RenderTransformOrigin = RelativePoint.TopLeft;
        }

        public override void Render(DrawingContext context)
        {
            context.FillRectangle(sky, new Rect(Bounds.Size));
            context.DrawEllipse(sun, null, new Point(35, 25), 13, 13);
            context.DrawGeometry(blue, null, mountains);
            context.DrawGeometry(Brushes.White, null, snow);
            context.DrawGeometry(teal, null, coast);
            context.FillRectangle(sea, new Rect(0, 81, PaperWidth, 39));
            context.DrawGeometry(Brushes.White, null, sail);
            context.DrawGeometry(teal, null, hull);
            var pen = new Avalonia.Media.Pen(Brushes.White, 1.5);
            context.DrawLine(pen, new Point(20, 94), new Point(50, 94));
            context.DrawLine(pen, new Point(42, 101), new Point(72, 101));
            context.DrawLine(pen, new Point(111, 108), new Point(132, 108));
        }
    }
}
