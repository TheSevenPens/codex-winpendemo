using System.Runtime.InteropServices;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Pen.Core;
using Pen.Interaction;

namespace Pen.Controls;

/// <summary>Render a supplied pressure ramp in a scratch document, isolated from the user's drawing.</summary>
public sealed class BrushPreview : Image, IDisposable
{
    public const int PixelWidth = 220, PixelHeight = 80;
    private readonly WriteableBitmap bitmap = new(new(PixelWidth, PixelHeight), new(96, 96),
        PixelFormat.Bgra8888, AlphaFormat.Opaque);
    private readonly int[] pixels = new int[PixelWidth * PixelHeight];

    public BrushPreview()
    {
        MaxWidth = PixelWidth;
        Height = PixelHeight;
        Stretch = Stretch.Uniform;
        Source = bitmap;
        AutomationProperties.SetName(this, "Brush stroke preview");
    }

    public void Update(Tool tool, Settings settings, uint color, ReadOnlySpan<Sample> samples)
    {
        RenderPixels(tool, settings, color, samples, pixels);
        using (var frame = bitmap.Lock())
        {
            for (int y = 0; y < PixelHeight; y++)
                Marshal.Copy(pixels, y * PixelWidth, frame.Address + y * frame.RowBytes, PixelWidth);
        }
        InvalidateVisual();
    }

    /// <summary>Produce opaque BGRA pixels independently of the window's rendering backend.</summary>
    public static void RenderPixels(Tool tool, Settings settings, uint color, ReadOnlySpan<Sample> samples, Span<int> output)
    {
        if (output.Length < PixelWidth * PixelHeight) throw new ArgumentException("Preview buffer too small.", nameof(output));
        var document = new Document(PixelWidth, PixelHeight);
        var brush = new Painter(document) { Tool = tool, Color = color };
        brush.Options[tool] = settings;
        if (tool == Tool.Eraser || settings.Erase) Array.Fill(document.Current.Pixels, 0xff604020u);
        if(tool is Tool.Smudge or Tool.Blender)
            for(int i=0;i<document.Current.Pixels.Length;i++)
                document.Current.Pixels[i]=i%PixelWidth<PixelWidth/2?0xff5060df:0xffd69320;
        foreach (var sample in samples) brush.Feed(sample);
        brush.Feed(new Sample { Phase = Phase.Up });
        for (int y = 0; y < PixelHeight; y++)
        for (int x = 0; x < PixelWidth; x++)
        {
            uint c = document.Composite(x, y);
            output[y * PixelWidth + x] = (int)((c & 0xff00ff00) | ((c & 255) << 16) | ((c >> 16) & 255));
        }
    }

    public void Dispose() => bitmap.Dispose();
}
