using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Pen.Core;
using Pen.Interaction;
using System.Runtime.InteropServices;

namespace Pen.App.Stage2B;

internal sealed partial class Board : Control, IDisposable
{
    public View View { get; private set; }=new();
    public int PaperWidth {get;private set;}=4000;
    public int PaperHeight {get;private set;}=3000;
    public void ShowPage(Document d,View view,bool fit)
    {
        Dispose();View=view;CursorPoint=null;
        full.Width=half.Width=PaperWidth=d.Width;
        full.Height=half.Height=PaperHeight=d.Height;
        if(fit)View.Fit(W,H,d.Width,d.Height);
        d.RefreshAll();Refresh();
    }
    public double Scale => TopLevel.GetTopLevel(this)?.RenderScaling??1;
    public double W => Bounds.Width*Scale;
    public double H => Bounds.Height*Scale;
    // Each level covers the same document. At 50% and below the viewport can
    // show all 12 MP, so keep a 3 MP display copy in just twelve larger tiles.
    private readonly TileSet full = new(256, 1);
    private readonly TileSet half = new(1024, 2);
    private readonly int[] reduced = new int[Document.Tile * Document.Tile / 4];
    private TileSet Display => View.Zoom <= .5 && (PaperWidth%2+PaperHeight%2)==0 ? half : full;
    internal int DisplayTileCount => Display.Tiles.Count;
    public event Action? Changed;
    public IBrush Workspace { get; set; } = Brushes.Gray;
    public Point? CursorPoint { get; set; }
    public double Radius { get; set; } = 8;
    private double lastW,lastH;

    public void LayoutChanged()
    {
        if(W<1 || H<1) return;
        if(lastW==0) View.Fit(W,H,PaperWidth,PaperHeight);
        else View.Pan((W-lastW)/2,(H-lastH)/2);
        lastW=W;lastH=H;
        Refresh();
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        LayoutChanged();
    }

    public void Refresh()
    {
        RenderOptions.SetBitmapInterpolationMode(this,View.Sharp ? BitmapInterpolationMode.None : BitmapInterpolationMode.MediumQuality);
        InvalidateVisual();
        Changed?.Invoke();
    }

    public void FinishUpdates()
    {
        full.FinishUpdates();
        half.FinishUpdates();
    }

    public void UpdateRegion(int x,int y,int w,int h,int[] bgra,bool ink)
    {
        // Document updates are 64-pixel aligned. The right and bottom partial
        // regions are also even, so no 2x2 block crosses an update boundary.
        full.UpdateRegion(x,y,w,h,bgra,ink);
        if ((w%2+h%2)!=0 || !ink && half.Tiles.Count == 0) return;
        Reduce(bgra,w,h,reduced);
        half.UpdateRegion(x,y,w/2,h/2,reduced,ink);
    }

    internal static void Reduce(ReadOnlySpan<int> src, int width, int height, Span<int> dst)
    {
        // Average two channels at once, with room for carry and rounding.
        const uint mask = 0x00ff00ff;
        int k = 0;
        for (int y = 0; y < height; y += 2)
        for (int x = 0; x < width; x += 2)
        {
            int i = y * width + x;
            uint a = (uint)src[i], b = (uint)src[i+1], c = (uint)src[i+width], d = (uint)src[i+width+1];
            uint rb = (a & mask) + (b & mask) + (c & mask) + (d & mask);
            uint ga = ((a >> 8) & mask) + ((b >> 8) & mask) + ((c >> 8) & mask) + ((d >> 8) & mask);
            dst[k++] = (int)((((rb + 0x20002) >> 2) & mask) | ((((ga + 0x20002) >> 2) & mask) << 8));
        }
    }

    // Keys and span are in document pixels. Only bitmap dimensions and
    // destination offsets are scaled. Lock each touched bitmap once per batch.
    private sealed class TileSet(int span, int factor) : IDisposable
    {
        public int Width=4000,Height=3000;
        public int Factor => factor;
        public readonly Dictionary<(int,int),WriteableBitmap> Tiles = [];
        private readonly Dictionary<(int,int),ILockedFramebuffer> locks = [];

        public void FinishUpdates()
        {
            foreach (var fb in locks.Values) fb.Dispose();
            locks.Clear();
        }

        public void UpdateRegion(int x, int y, int w, int h, int[] bgra, bool ink)
        {
            int left = x / span * span, top = y / span * span;
            var key = (left,top);
            if (!Tiles.TryGetValue(key, out var tile))
            {
                if (!ink) return;
                int width = Math.Min(span,Width-left)/factor;
                int height = Math.Min(span,Height-top)/factor;
                Tiles[key] = tile = new(new(width,height),new(96,96),PixelFormat.Bgra8888,AlphaFormat.Premul);
            }
            if (!locks.TryGetValue(key, out var fb)) locks[key] = fb = tile.Lock();
            var address = fb.Address + (y-top)/factor * fb.RowBytes + (x-left)/factor * 4;
            for (int j = 0; j < h; j++)
                Marshal.Copy(bgra, j*w, address + j*fb.RowBytes, w);
        }

        public void Dispose()
        {
            FinishUpdates();
            foreach (var tile in Tiles.Values) tile.Dispose();
            Tiles.Clear();
        }
    }

    internal long LastRenderEnd { get; private set; }

    public override void Render(DrawingContext dc)
    {
        dc.FillRectangle(Workspace,new Rect(Bounds.Size));
        var v=View;
        using(var clip=dc.PushClip(new Rect(Bounds.Size)))
        using(var tr=dc.PushTransform(new Matrix(v.A/Scale,v.B/Scale,v.C/Scale,v.D/Scale,v.X/Scale,v.Y/Scale)))
        {
            dc.FillRectangle(Brushes.White,new Rect(0,0,PaperWidth,PaperHeight));
            // Tile borders are internal. Blending both edges against the paper
            // leaves a pale seam. Keep filtering the image within each tile.
            using var edges=dc.PushRenderOptions(new RenderOptions { EdgeMode=EdgeMode.Aliased });
            var display = Display;
            foreach(var ((x,y),tile) in display.Tiles)
            {
                int width = tile.PixelSize.Width * display.Factor;
                int height = tile.PixelSize.Height * display.Factor;
                var centre = v.Map(x + width/2d, y + height/2d);
                double pad = double.Hypot(width,height) * v.Zoom / 2;
                if(centre.X < -pad || centre.Y < -pad || centre.X>W+pad || centre.Y>H+pad) continue;
                dc.DrawImage(tile,new Rect(x,y,width,height));
            }
        }
#if STAGE3B
        DrawGuides(dc);
#if STAGE5A
        DrawVectors(dc);
#endif
#endif
        if(CursorPoint is { } p)
        {
            double r=Math.Max(2,Radius*v.Zoom)/Scale;
            dc.DrawEllipse(null,new Avalonia.Media.Pen(Brushes.White,3/Scale),p,r,r);
            dc.DrawEllipse(null,new Avalonia.Media.Pen(Brushes.Black,1/Scale),p,r,r);
        }
        LastRenderEnd = System.Diagnostics.Stopwatch.GetTimestamp();
    }

    public void Dispose()
    {
        full.Dispose();
        half.Dispose();
    }
}
