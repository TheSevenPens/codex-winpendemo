using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Pen.Controls;
using Pen.Interaction;

public class ColorWheelTests
{
    private sealed class Host : IDisposable
    {
        public readonly Palette Palette = new() { RGB = 0x0000ff };
        public readonly ColorWheel Wheel;
        public readonly Window Window;
        public int Changes, Commits, Cancels;

        public Host(int size = 182)
        {
            Wheel = new ColorWheel(Palette) { Width = size, Height = size };
            Wheel.Changed += () => Changes++;
            Wheel.Committed += () => Commits++;
            Wheel.Canceled += () => Cancels++;
            Window = new Window { Content = Wheel, Width = size, Height = size };
            Window.Show();
            Window.UpdateLayout();
        }

        public void Down(Point p)
        {
            Window.MouseMove(p);
            Window.MouseDown(p, MouseButton.Left);
        }

        public void Tap(Point p)
        {
            Down(p);
            Window.MouseUp(p, MouseButton.Left);
        }

        public void Key(PhysicalKey key, RawInputModifiers mods = RawInputModifiers.None)
        {
            Window.KeyPressQwerty(key, mods);
            Window.KeyReleaseQwerty(key, mods);
        }

        public void Dispose() => Window.Close();
    }

    [AvaloniaFact]
    public void RingPreservesSaturationAndValueAcrossSizes()
    {
        foreach (int size in new[] { 182, 210, 320 })
        {
            using var h = new Host(size);
            Assert.Equal("Color wheel", AutomationProperties.GetName(h.Wheel));
            h.Tap(new Point(size / 2, size * .05));
            Assert.Equal("#FFFF00", h.Palette.Hex);
            h.Tap(new Point(size / 2, size * .95));
            Assert.Equal("#0000FF", h.Palette.Hex);
            Assert.Equal(2, h.Commits);
            Assert.Equal(2, h.Changes);
        }
    }

    [AvaloniaFact]
    public void TriangleKeepsHueAndClampsDragsBeyondTheEdges()
    {
        using var h = new Host();
        h.Palette.Hue = 120;
        h.Down(new Point(91, 91));
        h.Window.MouseMove(new Point(174, 91));
        Assert.Equal("#00FF00", h.Palette.Hex);
        h.Window.MouseMove(new Point(4, 1));
        Assert.Equal("#FFFFFF", h.Palette.Hex);
        h.Window.MouseUp(new Point(4, 180), MouseButton.Left);
        Assert.Equal("#000000", h.Palette.Hex);
        Assert.Equal(120, h.Palette.Hue);
        Assert.Equal(1, h.Commits);
        Assert.False(h.Wheel.IsEditing);
    }

    [AvaloniaFact]
    public void GapOutsideAndDisabledPressesDoNothing()
    {
        using var h = new Host();
        h.Tap(new Point(2, 2));
        h.Tap(new Point(91, 30));
        h.Tap(new Point(162, 91));
        h.Wheel.IsEnabled = false;
        h.Tap(new Point(91, 9));
        Assert.Equal(0, h.Changes + h.Commits + h.Cancels);
        Assert.Equal("#FF0000", h.Palette.Hex);
    }

    [AvaloniaFact]
    public void EscapeAndLostCaptureRestoreTheFullStartingState()
    {
        using var h = new Host();
        h.Palette.Hue = 120;
        h.Palette.RGB = 0x808080;
        var start = new Point(91, 9);
        h.Down(start);
        Assert.Equal(60, h.Palette.Hue);
        Assert.Equal("#808080", h.Palette.Hex);
        h.Key(PhysicalKey.Escape);
        h.Window.MouseUp(start, MouseButton.Left);
        Assert.Equal(120, h.Palette.Hue);
        Assert.Equal(1, h.Cancels);
        IPointer? captured = null;
        h.Wheel.AddHandler(InputElement.PointerPressedEvent, (_, e) => captured = e.Pointer, handledEventsToo: true);
        h.Down(new Point(154, 91));
        Assert.NotEqual("#808080", h.Palette.Hex);
        captured!.Capture(null);
        Assert.False(h.Wheel.IsEditing);
        Assert.Equal("#808080", h.Palette.Hex);
        Assert.Equal(120, h.Palette.Hue);
        Assert.Equal(2, h.Cancels);
        Assert.Equal(0, h.Commits);
    }

    [AvaloniaFact]
    public void KeyboardCanRecoverColorFromGrayAndExternalRefreshIsSilent()
    {
        using var h = new Host();
        h.Palette.Hue = 359;
        h.Palette.RGB = 0x808080;
        h.Wheel.InvalidateVisual();
        Assert.Equal(0, h.Changes);
        h.Wheel.Focus();
        h.Key(PhysicalKey.ArrowRight);
        Assert.Equal(0, h.Palette.Hue);
        h.Key(PhysicalKey.ArrowUp, RawInputModifiers.Shift);
        Assert.Equal(.01, h.Palette.Saturation, 5);
        h.Key(PhysicalKey.ArrowDown);
        Assert.Equal(128 / 255d - .01, h.Palette.Value, 5);
        Assert.Equal(3, h.Commits);
    }
}
