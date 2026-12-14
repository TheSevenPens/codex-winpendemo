using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Pen.Interaction;

namespace Pen.Controls;

/// <summary>A fixed HSV triangle inside a hue ring, sharing the host's palette.</summary>
public sealed class ColorWheel : Control
{
    // Geometry is expressed in the original 182 DIP drawing's coordinate system.
    private const double Radius = 91, Inner = 73, Tip = 70;
    private static readonly double Root3 = Math.Sqrt(3);
    private readonly Palette palette;
    private IPointer? pointer;
    private bool ring;
    private (double H, double S, double V) baseline;
    private (double H, double S, double V) State => (palette.Hue, palette.Saturation, palette.Value);
    private WriteableBitmap? bitmap;
    private double renderedHue = -1;

    public event Action? Changed;
    public event Action? Committed;
    public event Action? Canceled;
    public bool IsEditing => pointer != null;

    public ColorWheel(Palette palette)
    {
        this.palette = palette;
        Width = Height = 2 * Radius;
        Focusable = true;
        AutomationProperties.SetName(this, "Color wheel");
        AutomationProperties.SetHelpText(this, "Left and right change hue. Up and down change value. Shift with up or down changes saturation.");
        PointerPressed += Begin;
        PointerMoved += (_, e) => { if (pointer == e.Pointer) Update(e); };
        PointerReleased += (_, e) =>
        {
            if (pointer != e.Pointer) return;
            Update(e);
            pointer = null;
            e.Pointer.Capture(null);
            e.Handled = true;
            if (State != baseline) Committed?.Invoke();
        };
        PointerCaptureLost += (_, e) => { if (pointer == e.Pointer) Cancel(); };
        KeyDown += HandleKey;
        DetachedFromVisualTree += (_, _) =>
        {
            Cancel();
            bitmap?.Dispose();
            bitmap = null;
        };
    }

    private Rect Face
    {
        get
        {
            double size = Math.Min(Bounds.Width, Bounds.Height);
            return new Rect((Bounds.Width - size) / 2, (Bounds.Height - size) / 2, size, size);
        }
    }

    private Vector Position(PointerEventArgs e) => (e.GetPosition(this) - Face.Center) * (2 * Radius / Face.Width);

    private static bool InTriangle(double x, double y) =>
        x >= -Tip / 2 && Math.Abs(y) <= (Tip - x) / Root3;

    private void Begin(object? sender, PointerPressedEventArgs e)
    {
        if (pointer != null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        var p = Position(e);
        if (p.Length > Radius) return;
        ring = p.Length >= Inner;
        if (!ring && !InTriangle(p.X, p.Y)) return;
        Focus();
        baseline = State;
        pointer = e.Pointer;
        pointer.Capture(this);
        Update(e);
    }

    private void Update(PointerEventArgs e)
    {
        e.Handled = true;
        var p = Position(e);
        var before = State;
        // Keep the starting region throughout the drag, even across the gap.
        palette.Wheel(p.X / Tip, p.Y / Tip, ring);
        if (State != before) Notify();
    }

    private void Notify()
    {
        InvalidateVisual();
        Changed?.Invoke();
    }

    public void Cancel()
    {
        if (pointer == null) return;
        var active = pointer;
        pointer = null;
        if (active.Captured == this) active.Capture(null);
        if (State != baseline)
        {
            (palette.Hue, palette.Saturation, palette.Value) = baseline;
            Notify();
        }
        Canceled?.Invoke();
    }

    private void HandleKey(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && IsEditing) { Cancel(); e.Handled = true; return; }
        if (IsEditing || e.KeyModifiers is not (KeyModifiers.None or KeyModifiers.Shift)) return;
        var before = State;
        switch (e.Key)
        {
            case Key.Left or Key.Right when e.KeyModifiers == KeyModifiers.None:
                palette.Hue = (palette.Hue + (e.Key == Key.Left ? 359 : 1)) % 360;
                break;
            case Key.Up or Key.Down:
                double delta = e.Key == Key.Up ? .01 : -.01;
                if (e.KeyModifiers == KeyModifiers.Shift)
                    palette.Saturation = Math.Clamp(palette.Saturation + delta, 0, 1);
                else palette.Value = Math.Clamp(palette.Value + delta, 0, 1);
                break;
            default: return;
        }
        e.Handled = true;
        if (State == before) return;
        Notify();
        Committed?.Invoke();
    }

    public override void Render(DrawingContext context)
    {
        var face = Face;
        if (face.Width <= 0) return;
        if (bitmap == null || renderedHue != palette.Hue) PaintFace();
        context.DrawImage(bitmap!, face);
        void Mark(double x, double y)
        {
            var center = face.Center + new Vector(x, y) * (face.Width / (2 * Radius));
            context.DrawEllipse(null, new Avalonia.Media.Pen(Brushes.Black, 3), center, 5, 5);
            context.DrawEllipse(null, new Avalonia.Media.Pen(Brushes.White, 1.5), center, 5, 5);
        }
        double angle = (palette.Hue - 150) * Math.PI / 180;
        Mark(82 * Math.Cos(angle), 82 * Math.Sin(angle));
        double c = palette.Value * palette.Saturation;
        Mark(Tip * (1.5 * c - .5), Tip / 2 * Root3 * (1 - 2 * palette.Value + c));
    }

    private void PaintFace()
    {
        const int size = 512;
        bool first = bitmap == null;
        bitmap ??= new WriteableBitmap(new(size, size), new(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        using var fb = bitmap.Lock();
        var row = new int[size];
        var sample = new Palette();
        for (int j = 0; j < size; j++)
        {
            double y = ((j + .5) * 2 / size - 1) * Radius;
            // Only the triangle changes with hue. Leave the ring and transparent pixels intact.
            int start = first ? 0 : (int)Math.Ceiling((1 - Tip / (2 * Radius)) * size / 2 - .5);
            int end = first ? size : (int)Math.Floor((1 + (Tip - Math.Abs(y) * Root3) / Radius) * size / 2 - .5) + 1;
            if (end <= start) continue;
            for (int i = start; i < end; i++)
            {
                double x = ((i + .5) * 2 / size - 1) * Radius;
                double r = x * x + y * y;
                if (r >= Inner * Inner && r < Radius * Radius)
                {
                    sample.Saturation = sample.Value = 1;
                    sample.Wheel(x, y, true);
                }
                else if (InTriangle(x, y))
                {
                    sample.Hue = palette.Hue;
                    sample.Wheel(x / Tip, y / Tip, false);
                }
                else { row[i] = 0; continue; }
                uint n = sample.RGB;
                row[i] = (int)(0xff000000 | (n & 255) << 16 | (n & 0xff00) | n >> 16);
            }
            Marshal.Copy(row, start, fb.Address + j * fb.RowBytes + start * 4, end - start);
        }
        renderedHue = palette.Hue;
    }
}
