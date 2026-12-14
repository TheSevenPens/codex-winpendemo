using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Controls;

using Pen.App.Stage1;
using Pen.Core;
using Pen.Replay;
using WinPenKit;

[assembly: AvaloniaTestApplication(typeof(SessionTests))]

public class SessionTests
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<TesterApp>()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions());

    [AvaloniaFact]
    public void PointerOnly()
    {
        var window = new TesterWindow();
        var header = Assert.Single(Assert.IsType<Grid>(window.Content).Children.OfType<Grid>());
        var combo = Assert.Single(header.Children.OfType<Pen.Controls.CompactSelector<string>>().SelectMany(s => s.Children.OfType<ComboBox>()), c => c.ItemCount == 1);
        Assert.Equal(1, combo.ItemCount);
        Assert.Equal("Avalonia Pointer", combo.SelectedItem);
        window.Close();
    }

    [Fact]
    public void FractionsPressureButtonsAndRepeatedTime()
    {
        var stream = new PenStream();
        var point = new PenPoint { Pressure = 512, Buttons = 1, Source = InputApi.AvaloniaPointer,
            Cursor = PenCursorType.Eraser, TimestampMicroseconds = 7000 };
        var sample = stream.Convert(point, 1024, 11.25, -0.75);
        Assert.Equal(11.25, sample.X);
        Assert.Equal(-0.75, sample.Y);
        Assert.Equal(0.5, sample.Pressure);
        Assert.True(sample.Eraser);
        Assert.True(stream.Buttons.IsBarrelDown(1));
        Assert.Equal(Phase.Down, sample.Phase);
        Assert.Equal(Phase.Move, stream.Convert(point, 1024, 12, 0).Phase);
        Assert.Equal(Phase.Up, stream.Convert(point with { Pressure = 0 }, 1024, 12, 0).Phase);
        stream.Reset();
        Assert.False(stream.Buttons.IsBarrelDown(1));
    }
}
