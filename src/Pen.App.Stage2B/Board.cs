using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Pen.Interaction;
using System.Runtime.InteropServices;

namespace Pen.App.Stage2B;

internal sealed class Board : Control, IDisposable
{
    public View View { get; }=new();
    public double Scale => TopLevel.GetTopLevel(this)?.RenderScaling??1;
    public double W => Bounds.Width*Scale;
    public double H => Bounds.Height*Scale;
    private readonly Dictionary<(int,int),WriteableBitmap> tiles=[];
    public event Action? Changed;
    public IBrush Workspace { get; set; } = Brushes.Gray;
    public Point? CursorPoint { get; set; }
    public double Radius { get; set; } = 8;
    private double lastW,lastH;

    public void LayoutChanged()
    {
        if(W<1 || H<1) return;
        if(lastW==0) View.Fit(W,H);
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

    private readonly Dictionary<(int,int),ILockedFramebuffer> locks=[];
    public void FinishUpdates()
    {
        foreach(var fb in locks.Values) fb.Dispose();
        locks.Clear();
    }

    public void UpdateRegion(int x,int y,int w,int h,int[] bgra,bool ink)
    {
        int left=x/256*256,top=y/256*256;
        if(!tiles.TryGetValue((left,top),out var tile))
        {
            if(!ink) return;
            int width=Math.Min(256,4000-left),height=Math.Min(256,3000-top);
            tiles[(left,top)]=tile=new(new(width,height),new(96,96),PixelFormat.Bgra8888,AlphaFormat.Premul);
        }
        if(!locks.TryGetValue((left,top),out var fb)) locks[(left,top)]=fb=tile.Lock();
        for(int j=0;j<h;j++)
            Marshal.Copy(bgra,j*w,fb.Address+(j+y-top)*fb.RowBytes+(x-left)*4,w);
    }

    public void Remove(int x,int y)
    {
        if(tiles.Remove((x,y),out var tile)) tile.Dispose();
    }

    public void Upload(int x,int y,int w,int h,int[] bgra)
    {
        if (!tiles.TryGetValue((x,y),out var tile))
            tiles[(x,y)]=tile=new(new(w,h),new(96,96),PixelFormat.Bgra8888,AlphaFormat.Premul);
        using var fb=tile.Lock();
        for(int j=0;j<h;j++) Marshal.Copy(bgra,j*w,fb.Address+j*fb.RowBytes,w);
    }

    public override void Render(DrawingContext dc)
    {
        dc.FillRectangle(Workspace,new Rect(Bounds.Size));
        var v=View;
        using(var clip=dc.PushClip(new Rect(Bounds.Size)))
        using(var tr=dc.PushTransform(new Matrix(v.A/Scale,v.B/Scale,v.C/Scale,v.D/Scale,v.X/Scale,v.Y/Scale)))
        {
            dc.FillRectangle(Brushes.White,new Rect(0,0,4000,3000));
            // Tile borders are internal. Blending both edges against the paper
            // leaves a pale seam. Keep filtering the image within each tile.
            using var edges=dc.PushRenderOptions(new RenderOptions { EdgeMode=EdgeMode.Aliased });
            foreach(var ((x,y),tile) in tiles)
            {
                var centre=v.Map(x+tile.PixelSize.Width/2d,y+tile.PixelSize.Height/2d);
                double pad=182*v.Zoom;
                if(centre.X < -pad || centre.Y < -pad || centre.X>W+pad || centre.Y>H+pad) continue;
                dc.DrawImage(tile,new Rect(x,y,tile.PixelSize.Width,tile.PixelSize.Height));
            }
        }
        if(CursorPoint is { } p)
        {
            double r=Math.Max(2,Radius*v.Zoom)/Scale;
            dc.DrawEllipse(null,new Avalonia.Media.Pen(Brushes.White,3/Scale),p,r,r);
            dc.DrawEllipse(null,new Avalonia.Media.Pen(Brushes.Black,1/Scale),p,r,r);
        }
    }

    public void Dispose()
    {
        foreach(var t in tiles.Values) t.Dispose();
        tiles.Clear();
    }
}
