using System.Diagnostics;
using System.Numerics;
using Avalonia;
using Pen.Core;
using WinPenKit.Diagnostics;

namespace Pen.App.Stage1;

public sealed partial class TesterWindow
{
    private async Task SurfaceChecks(SelfTest test, nint hwnd)
    {
        var surface = canvas.Paper;
        var offset = canvas.TranslatePoint(default,this)!.Value * RenderScaling;
        test.CheckSurfacePhysical(surface.Width,surface.Height,canvas.Bounds.Width,canvas.Bounds.Height,RenderScaling);
        test.CheckSurfaceAlignment(offset.X,offset.Y);
        test.CheckPresentation1To1(surface.Width,surface.Height,
            canvas.Bounds.Width*RenderScaling,canvas.Bounds.Height*RenderScaling);
        var probe = new PresentationProbe(surface.Width,surface.Height);
        probe.Draw(m => surface.Rectangle(m.X,m.Y,m.Size,m.Size,new Vector4(m.R,m.G,m.B,255)/255));
        canvas.Upload();
        await probe.MeasureAsync(test,hwnd,TimeSpan.FromSeconds(3));
        surface.Clear();
        // Alternating primaries expose interpolation, channel swaps and tile seams.
        for (int y=0; y<200; y++)
        for (int x=0; x<300; x++)
            surface.Rectangle(x+1,y+1,1,1, (x+y)%2 == 0 ? new(1,0,0,1) : new(0,0,1,1));
        canvas.Upload();
        await Task.Delay(200);
        var p = canvas.PointToScreen(default);
        using var patch = new System.Drawing.Bitmap(302,202);
        using (var g = System.Drawing.Graphics.FromImage(patch))
            g.CopyFromScreen(p.X,p.Y,0,0,patch.Size);
        int wrong = 0;
        for (int y=0; y<202; y++)
        for (int x=0; x<302; x++)
        {
            int expected = x is 0 or 301 || y is 0 or 201 ? 0xffffff : (x+y)%2 == 0 ? 0xff0000 : 0xff;
            if ((patch.GetPixel(x,y).ToArgb() & 0xffffff) != expected) wrong++;
        }
        test.Check("V9",wrong == 0,$"300x200 + white border, {wrong} mismatches");
        surface.Clear();
        canvas.Upload();
        var bench = new Surface(512,512);
        foreach (int size in new[] {50,70})
        {
            var start = Stopwatch.GetTimestamp();
            for (int i=0; i<200; i++)
            {
                if (i==100) start = Stopwatch.GetTimestamp();
                bench.Dab(100+i,100+i,size,size==50 ? 50 : 20,0.6,Vector4.One);
            }
            double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds/100;
            test.Check($"PF1.{size}",ms < (size==50 ? .1 : .25),$"{ms:F4} ms/dab");
        }
        var color = new Vector4(0,0,0,1);
        int bytes = 0;
        long clock = Stopwatch.GetTimestamp();
        for (int i=0; i<110; i++)
        {
            surface.Rectangle(0,0,64,64,color);
            if (i == 10) clock = Stopwatch.GetTimestamp();
            bytes = canvas.Upload();
        }
        double cost = Stopwatch.GetElapsedTime(clock).TotalMilliseconds/100;
        test.Check("PF3",cost < .5 && bytes == Surface.Tile*Surface.Tile*4,$"{cost:F4} ms/change, {bytes} bytes");
        test.Check("WP1",canvas.Upload() == 0 && bytes == 262144,"one dirty tile, zero on unchanged upload");
        foreach (int scale in new[] {1,3})
        {
            using var simulated = new TileCanvas();
            simulated.Resize(new(300,300,scale));
            long start = 0;
            for (int i=0; i<120; i++)
            {
                if (i==20) start = Stopwatch.GetTimestamp();
                simulated.Paper.Rectangle(0,0,64,64,color);
                bytes = simulated.Upload();
            }
            double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds/100;
            test.Check($"PF3.WP1.{scale}",bytes == 262144 && simulated.Upload()==0 && ms < .5,
                $"simulated {scale}x, {bytes} bytes, {ms:F4} ms/change");
        }
        surface.Clear();
        canvas.Upload();
        await Task.Delay(150);
        int before = callbacks;
        await Task.Delay(1020);
        test.Check("WP3",callbacks == before,$"{callbacks-before} idle callbacks, last render {canvas.RenderMs:F3} ms");
    }
}
