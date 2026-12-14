using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Pen.Controls;
using Pen.Core;
using Pen.Interaction;

public class BrushPreviewTests
{
    [Fact]
    public void ColorOrderOpacityAndEraserUseFreshPaperWithSameBuffer()
    {
        var pixels = new int[BrushPreview.PixelWidth * BrushPreview.PixelHeight];
        uint Pixel(int x, int y) => (uint)pixels[y * BrushPreview.PixelWidth + x];
        var settings = new Settings { Size = 20 };
        Sample[] dot = [new() { X = 110, Y = 40, Pressure = 1, Phase = Phase.Down }];
        BrushPreview.RenderPixels(Tool.Round, settings, 0x0000ff, dot, pixels);
        Assert.Equal(0xffff0000u, Pixel(110, 40));
        Assert.Equal(0xffffffffu, Pixel(0, 0));
        settings.Opacity = 0;
        BrushPreview.RenderPixels(Tool.Round, settings, 0x0000ff, dot, pixels);
        Assert.Equal(0xffffffffu, Pixel(110, 40));
        settings.Opacity = 1;
        BrushPreview.RenderPixels(Tool.Eraser, settings, 0, dot, pixels);
        Assert.Equal(0xffffffffu, Pixel(110, 40));
        Assert.Equal(0xff204060u, Pixel(0, 0));
    }

    [AvaloniaFact]
    public void PreviewScalesDownAndLeavesLiveDrawingAlone()
    {
        using var preview = new BrushPreview();
        var painter = new Painter(new Document(32, 32));
        var window = new Window { Content = preview, Width = 210, Height = 100 };
        try
        {
            window.Show();
            window.UpdateLayout();
            Assert.Equal("Brush stroke preview", AutomationProperties.GetName(preview));
            Assert.Equal(210, preview.Bounds.Width);
            Assert.Equal(210 * 80d / 220, preview.Bounds.Height, 5);
            var bitmap = preview.Source;
            foreach (var tool in Enum.GetValues<Tool>())
                preview.Update(tool, painter.Options[tool], 0, [new Sample { X = 10, Y = 10, Pressure = 1, Phase = Phase.Down }]);
            Assert.Same(bitmap, preview.Source);
            Assert.Equal(0, painter.Document.Count);
            Assert.False(painter.Document.Active);
            Assert.Equal(16, painter.Current.Size);
        }
        finally { window.Close(); }
    }
}
