using System.Diagnostics;
using Avalonia;
using Pen.Core;
using WinPenKit;
using WinPenKit.Diagnostics;

namespace Pen.App.Stage1;

public sealed partial class TesterWindow
{
    private static Sample Wave(int i,int w,int h)
    {
        double f = i/299d;
        return new(w*(.12+.76*f),h*(.12+.76*f+.08*Math.Sin(f*12)),.6+.3*Math.Sin(f*15),
            55,25,180*f,false,i*5333,i==0 ? Phase.Down : Phase.Move);
    }

    private static void Sweep(Ink ink)
    {
        for (int i=0;i<300;i++) ink.Feed(Wave(i,ink.Display.Width,ink.Display.Height));
        ink.Preview();
        ink.Display.Dirty.Clear();
    }

    private async Task Sustain(SelfTest test)
    {
        var origin = canvas.PointToScreen(default);
        selected = new(BrushKind.TiltDirection, Size: 16);
        replaying = true;
        stream.Reset();
        canvas.Ink.Clear();
        Present();
        await NextFrame();
        try
        {
            await Pen.Replay.SustainedInput.Run(test, RequestAnimationFrame, sample =>
            {
                var packet = new PenPoint
                {
                    DesktopX = origin.X + sample.X * canvas.Paper.Width,
                    DesktopY = origin.Y + sample.Y * canvas.Paper.Height,
                    Pressure = (uint)(sample.Pressure * session.MaxPressure),
                    TiltX = sample.TiltX, TiltY = sample.TiltY, TimestampMicroseconds = sample.Microseconds,
                    Source = session.Api, Cursor = PenCursorType.PenTip
                };
                Accept(packet, Environment.TickCount64);
                ShowPoint(packet);
            }, Present, renderEnd: () => canvas.LastRenderEnd);
            test.Check("Sustain.Ink", !canvas.Ink.Active && canvas.Paper.Pixels.Any(p => p.W > 0),
                "visible ink and no active stroke after lift");
        }
        finally { replaying = false; }
    }

    private async Task SpeedChecks(SelfTest test)
    {
        replaying = true;
        var large = new Ink(new(2048,1536));
        foreach (BrushKind kind in Enum.GetValues<BrushKind>())
        {
            large.Brush = new(kind);
            Sweep(large);
            large.End(true);
            long baseline = GC.GetAllocatedBytesForCurrentThread();
            Sweep(large);
            long start = Stopwatch.GetTimestamp();
            large.End(true);
            double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            long alloc = GC.GetAllocatedBytesForCurrentThread()-baseline;
            test.Check("WP2."+kind,alloc<65536,$"{alloc} core bytes");
            if (kind==BrushKind.Width)
                test.Check("PF2",ms<4 && large.Display.Dirty.Count==0,$"{ms:F3} ms, {large.Display.Dirty.Count} dirty");
        }
        var origin = canvas.PointToScreen(default);
        // Warm the real renderer, font paths, readout updates and outline, not only the core.
        selected = new(BrushKind.TiltDirection);
        for (int i=0;i<180;i++)
        {
            await NextFrame();
            var p = new PenPoint { DesktopX=origin.X+50+3*i, DesktopY=origin.Y+100,
                Pressure=i<50 ? 500u : 0u, TiltX=30,TiltY=i%45,Source=session.Api };
            Accept(p,Environment.TickCount64);
            ShowPoint(p);
            Present();
        }
        foreach (int mode in new[]{-1,0,1,2,3,4})
        {
            selected = new(mode<0 ? BrushKind.TiltDirection : (BrushKind)mode, Size:mode<0 ? 90 : 24);
            canvas.Ink.Clear();
            Present();
            stream.Reset();
            await Task.Delay(120);
            // Exercise the exact nib before timing to include each renderer in warmup.
            canvas.Ink.Brush = selected;
            Sweep(canvas.Ink);
            canvas.Ink.End(true);
            canvas.Ink.Clear();
            Present();
            await NextFrame();
            await NextFrame();
            int frames = mode<0 ? 200 : 100;
            double[] times = new double[frames];
            double[] renders = new double[frames];
            int changed = 0;
            int gc = GC.CollectionCount(0), previousGc = gc;
            var trace = Pen.Replay.CallbackTrace.Create();
            var intervals = new FrameInterval[frames-1];
            TimeSpan previousTick = default;
            long previous = 0;
            var complete = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            int frame=0;
            void DrawFrame(TimeSpan timestamp)
            {
                long start = Stopwatch.GetTimestamp();
                trace?.Mark(start);
                int collections = GC.CollectionCount(0);
                if (frame > 0)
                {
                    // The canvas render observed here belongs to the preceding callback.
                    intervals[frame-1] = new(Stopwatch.GetElapsedTime(previous,start).TotalMilliseconds,
                        (timestamp-previousTick).TotalMilliseconds, times[frame-1],
                        canvas.LastRenderStart >= previous
                            ? Stopwatch.GetElapsedTime(previous,canvas.LastRenderStart).TotalMilliseconds : null,
                        canvas.RenderMs, collections-previousGc);
                }
                previousTick = timestamp;
                previousGc = collections;
                previous = start;
                PenPoint packet = default;
                for (int j=0;j<3;j++)
                {
                    var p = Wave((frame%100)*3+j,canvas.Paper.Width,canvas.Paper.Height);
                    packet = new PenPoint
                    {
                        DesktopX=origin.X+p.X,DesktopY=origin.Y+p.Y,
                        Pressure=mode<0 ? 0 : (uint)(p.Pressure*session.MaxPressure),
                        TiltX=p.TiltX,TiltY=p.TiltY,Twist=p.Twist,TimestampMicroseconds=p.Microseconds,
                        Source=session.Api,Cursor=PenCursorType.PenTip
                    };
                    Accept(packet,Environment.TickCount64);
                }
                changed += canvas.Paper.Dirty.Count;
                Present();
                ShowPoint(packet);
                times[frame] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                renders[frame] = canvas.RenderMs;
                if (++frame<frames) RequestAnimationFrame(DrawFrame);
                else complete.SetResult();
            }
            RequestAnimationFrame(DrawFrame);
            await complete.Task;
            await NextFrame();
            long up = Stopwatch.GetTimestamp();
            Accept(new PenPoint { DesktopX=origin.X+50,DesktopY=origin.Y+50,Source=session.Api },Environment.TickCount64);
            Present();
            double lift = Stopwatch.GetElapsedTime(up).TotalMilliseconds;
            int drops = intervals.Count(interval => interval.Dropped);
            Array.Sort(times);
            Array.Sort(renders);
            int p95 = frames*95/100-1;
            bool ok = mode<0 ? times[p95]<.5 && changed==0 && canvas.Paper.Pixels.All(p=>p.W==0) : times[94]<5;
            trace?.Save(mode<0 ? "PF4" : "PF5."+selected.Kind);
            test.Check(mode<0 ? "PF4" : "PF5."+selected.Kind,ok && (mode>1 || drops==0),
                $"work {times[frames/2-1]:F3}/{times[p95]:F3} ms, up {lift:F3}, render p95 {renders[p95]:F3}, drops {drops}, GC {GC.CollectionCount(0)-gc}, {FrameInterval.Report(intervals)}");
        }
        selected = new();
        HideOutline();
        canvas.Ink.Clear();
        Present();
        replaying=false;
    }
}
