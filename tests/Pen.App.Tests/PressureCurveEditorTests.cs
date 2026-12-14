using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Pen.Controls;
using Pen.Interaction;

public class PressureCurveEditorTests
{
    private sealed class Host : IDisposable
    {
        public readonly Settings Settings = new();
        public readonly PressureCurveEditor Plot;
        public readonly Window Window;
        public int Changes, Commits, Cancels;

        public Host(int size = 192)
        {
            Plot = new PressureCurveEditor(Settings) { Width = size, Height = size };
            Plot.Changed += () => Changes++;
            Plot.Committed += () => Commits++;
            Plot.Canceled += () => Cancels++;
            Window = new Window { Content = Plot, Width = size, Height = size };
            Window.Show();
            Window.UpdateLayout();
        }

        public void Down(Point p)
        {
            Window.MouseMove(p);
            Window.MouseDown(p, MouseButton.Left);
        }

        public void Key(PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
        {
            Window.KeyPressQwerty(key, modifiers);
            Window.KeyReleaseQwerty(key, modifiers);
        }

        public void Dispose() => Window.Close();
    }

    [AvaloniaFact]
    public void DragKeepsTheOriginalEndpointAndCommitsOnce()
    {
        foreach (int size in new[] { 192, 210, 270 })
        {
            using var h = new Host(size);
            h.Down(new Point(10, size - 10));
            h.Window.MouseMove(new Point(size / 2, 10));
            Assert.Equal(.5, h.Settings.Low, 6);
            Assert.Equal(1, h.Settings.High);
            Assert.Equal(0, h.Commits);
            h.Window.MouseUp(new Point(size - 1, 10), MouseButton.Left);
            Assert.Equal(.99, h.Settings.Low, 6);
            Assert.Equal(1, h.Commits);
            Assert.False(h.Plot.IsEditing);
        }
    }

    [AvaloniaFact]
    public void UpperThresholdCannotCrossLowerThreshold()
    {
        using var h = new Host();
        h.Settings.Low = .35;
        h.Down(new Point(182, 10));
        h.Window.MouseUp(new Point(1, 190), MouseButton.Left);
        Assert.Equal(.36, h.Settings.High, 6);
        Assert.Equal(0, h.Settings.Curve(.35));
        Assert.Equal(.5, h.Settings.Curve(.355), 6);
        Assert.Equal(1, h.Settings.Curve(.36));
    }

    [AvaloniaFact]
    public void EscapeAndLostCaptureRestoreTheStartingThreshold()
    {
        using var h = new Host();
        IPointer? captured = null;
        h.Plot.AddHandler(InputElement.PointerPressedEvent, (_, e) => captured = e.Pointer, handledEventsToo: true);
        h.Settings.Low = .2;
        h.Down(new Point(96, 180));
        Assert.Equal(.5, h.Settings.Low, 6);
        h.Key(PhysicalKey.Escape);
        h.Window.MouseUp(new Point(130, 120), MouseButton.Left);
        Assert.Equal(.2, h.Settings.Low);
        h.Down(new Point(96, 10));
        captured!.Capture(null);
        Assert.Equal(1, h.Settings.High);
        Assert.Equal(2, h.Cancels);
        Assert.Equal(0, h.Commits);
        Assert.False(h.Plot.IsEditing);
    }

    [AvaloniaFact]
    public void KeyboardSelectsThresholdAndAdjustsByOneOrTenPercent()
    {
        using var h = new Host();
        Assert.Equal("Pressure curve", AutomationProperties.GetName(h.Plot));
        h.Plot.Focus();
        h.Key(PhysicalKey.ArrowUp);
        h.Key(PhysicalKey.ArrowLeft, RawInputModifiers.Shift);
        h.Key(PhysicalKey.ArrowDown);
        h.Key(PhysicalKey.ArrowRight);
        Assert.Equal(.9, h.Settings.High, 6);
        Assert.Equal(.01, h.Settings.Low, 6);
        Assert.Equal(2, h.Commits);
    }

    [AvaloniaFact]
    public void ResetIsIdempotentAndSamplesNeverChangeTheBrush()
    {
        using var h = new Host();
        h.Settings.Low = .25;
        h.Settings.High = .75;
        h.Settings.Bend = .5;
        h.Settings.Size = 42;
        h.Plot.SamplePressure = 2;
        Assert.Equal(1, h.Plot.SamplePressure);
        Assert.Equal(0, h.Changes);
        h.Plot.Reset();
        h.Plot.Reset();
        Assert.Equal(0, h.Settings.Low);
        Assert.Equal(1, h.Settings.High);
        Assert.Equal(0, h.Settings.Bend);
        Assert.Equal(42, h.Settings.Size);
        Assert.Equal(1, h.Changes);
        Assert.Equal(1, h.Commits);
        h.Plot.IsEnabled = false;
        h.Down(new Point(96, 150));
        h.Window.MouseUp(new Point(96, 150), MouseButton.Left);
        Assert.Equal(0, h.Settings.Low);
    }
}
