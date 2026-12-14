using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Pen.Core;
using Pen.Interaction;

namespace Pen.App.Stage1;

internal sealed class TileCanvas : Control, IDisposable
{
    private readonly Dictionary<int, WriteableBitmap> tiles = [];
    private readonly int[] row = new int[Surface.Tile];
    private double scale;
    public Surface Paper { get; private set; } = new(1,1);
    internal bool PointerAllowed(bool touch, bool mouseDrawing, bool left)
    {
#if FAULTS
        if (Faults.Has("accept-touch")) { if(touch) return true; }
#endif
#if FAULTS
        if (Faults.Has("steal-pen")) { if(Ink.Active) return true; }
#endif
        if (touch) return false;
        if (!mouseDrawing && Ink.Active) return false;
        return left || mouseDrawing;
    }

    internal void LoseCapture()
    {
#if FAULTS
        if (Faults.Has("ignore-capture")) { return; }
#endif
        Ink.End(false);
    }
    internal void Leave()
    {
#if FAULTS
        if (Faults.Has("ignore-leave")) { return; }
#endif
        Outline = null;
    }

    private Ink? ink;
    public Ink Ink => ink ??= new(Paper);
    public (Sample Point, Nib Shape)? Outline { get; set; }
    internal long LastRenderEnd { get; private set; }
    public long LastRenderStart { get; private set; }
    public double RenderMs { get; private set; }

    public TileCanvas()
    {
        ClipToBounds = true;
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.None);
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        Resize();
    }

    public void Resize()
    {
        if (TopLevel.GetTopLevel(this) is not { } window || Bounds.Width <= 0 || Bounds.Height <= 0) return;
        var view = new Viewport(Bounds.Width, Bounds.Height, window.RenderScaling);
        Resize(view);
    }

    internal void Resize(Viewport view)
    {
#if FAULTS
        if (Faults.Has("no-grow")) { if (scale>0) return; }
#endif
        if (scale == view.Scale && Paper.Width == view.PixelWidth && Paper.Height == view.PixelHeight) return;
        Dispose();
        scale = view.Scale;
        bool hadInk = ink != null;
        ink?.End(false);
        ink = null;
        var previous = Paper;
        Paper = new(view.PixelWidth, view.PixelHeight);
        for (int y=0; y<Math.Min(previous.Height,Paper.Height); y++)
            Array.Copy(previous.Pixels, y*previous.Width, Paper.Pixels, y*Paper.Width, Math.Min(previous.Width,Paper.Width));
        if (hadInk) Ink.LoadBackground();
        for (int i=0; i<Paper.Columns*((Paper.Height+Surface.Tile-1)/Surface.Tile); i++)
            Paper.Dirty.Add(i);
        Upload();
    }

    public int Upload()
    {
        if (Paper.Dirty.Count == 0) return 0;
        int bytes = 0;
        foreach (int id in Paper.Dirty)
        {
            var (x,y,w,h) = Paper.TileBounds(id);
            if (!tiles.TryGetValue(id, out var bitmap))
                tiles[id] = bitmap = new(new(w,h),new(96,96),PixelFormat.Bgra8888,AlphaFormat.Premul);
            using var fb = bitmap.Lock();
            for (int j=0; j<h; j++)
            {
                int offset = (y+j)*Paper.Width+x;
                for (int i=0; i<w; i++)
                {
                    var p = Paper.Pixels[offset+i] * 255;
                    row[i] = ((int)(p.W+.5f)<<24) | ((int)(p.X+.5f)<<16) | ((int)(p.Y+.5f)<<8) | (int)(p.Z+.5f);
                }
                Marshal.Copy(row,0,fb.Address + j*fb.RowBytes,w);
            }
            bytes += w*h*4;
        }
        Paper.Dirty.Clear();
        InvalidateVisual();
        return bytes;
    }

    public override void Render(DrawingContext context)
    {
        long start = LastRenderStart = Stopwatch.GetTimestamp();
        context.FillRectangle(Brushes.White, new Rect(Bounds.Size));
        foreach (var (id, bitmap) in tiles)
        {
            var (x,y,_,_) = Paper.TileBounds(id);
            // Use the entire 96-DPI source. At monitor DPI Avalonia 12.1.2 samples
            // only part of the tile on this backend (WS5 and V9 at 225%).
            context.DrawImage(bitmap, new Rect(x/scale,y/scale,bitmap.PixelSize.Width/scale,bitmap.PixelSize.Height/scale));
        }
        if (Outline is { } guide)
        {
            var center = new Point(guide.Point.X/scale,guide.Point.Y/scale);
            using var transform = context.PushTransform(Matrix.CreateRotation(guide.Shape.Angle,center));
            var rx = guide.Shape.Major/scale;
            var ry = guide.Shape.Minor/scale;
            context.DrawEllipse(null,new Avalonia.Media.Pen(Brushes.White,3/scale),center,rx,ry);
            context.DrawEllipse(null,new Avalonia.Media.Pen(Brushes.Black,1/scale),center,rx,ry);
        }
        LastRenderEnd = Stopwatch.GetTimestamp();
        RenderMs = Stopwatch.GetElapsedTime(start, LastRenderEnd).TotalMilliseconds;
    }

    public void Dispose()
    {
        foreach (var bitmap in tiles.Values) bitmap.Dispose();
        tiles.Clear();
    }
}
