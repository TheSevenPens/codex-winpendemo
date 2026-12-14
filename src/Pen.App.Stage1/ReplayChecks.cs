using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Avalonia;
using Pen.Core;
using Pen.Replay;
using WinPenKit;
using WinPenKit.Diagnostics;

namespace Pen.App.Stage1;

public sealed partial class TesterWindow
{
    private Task NextFrame()
    {
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        RequestAnimationFrame(_=>ready.SetResult());
        return ready.Task;
    }

    private void SavePng(string name)
    {
        var s = canvas.Paper;
        using var bitmap = new System.Drawing.Bitmap(s.Width,s.Height);
        var pixels = bitmap.LockBits(new(0,0,s.Width,s.Height),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
        var row = new int[s.Width];
        for (int y=0; y<s.Height; y++)
        {
            for (int x=0; x<s.Width; x++)
            {
                var p = Surface.Over(s[x,y],System.Numerics.Vector4.One)*255;
                row[x] = unchecked((int)0xff000000) | ((int)(p.X+.5)<<16) | ((int)(p.Y+.5)<<8) | (int)(p.Z+.5);
            }
            Marshal.Copy(row,0,pixels.Scan0+y*pixels.Stride,row.Length);
        }
        bitmap.UnlockBits(pixels);
        bitmap.Save(Path.Combine(AppContext.BaseDirectory,name+".png"),ImageFormat.Png);
    }

    internal async Task<int> ReplayAsync(string? path)
    {
        replaying = true;
        var test = new SelfTest { AppName = "Stage1.Replay" };
        try
        {
            await Task.Delay(350);
            var folder = Path.Combine(AppContext.BaseDirectory,"recordings");
            string[] files = path == null ? Directory.GetFiles(folder).Where(f=>f.EndsWith(".json") || f.EndsWith(".csv")).ToArray() : [path];
            foreach (string file in files)
            {
                var recording = Recording.Load(file);
                var points = recording.Fit(canvas.Paper.Width,canvas.Paper.Height);
                stream.Reset();
                canvas.Ink.Clear();
                Present();
                var origin = canvas.PointToScreen(default);
                var expected = new Ink(new(canvas.Paper.Width,canvas.Paper.Height)) { Brush = selected };
                var converter = new PenStream();
                foreach (var p in points)
                    expected.Feed(converter.Convert(p,recording.Maximum,(p.DesktopX+origin.X)-origin.X,(p.DesktopY+origin.Y)-origin.Y));
                var timing = new List<double>();
                long previous = 0;
                int drops = 0;
                int i=0, frames=0;
                var timer = Stopwatch.StartNew();
                received = [];
                while (i < points.Length)
                {
                    // Never spin requesting empty frames while waiting for a packet.
                    long wait = points[i].TimestampMicroseconds - timer.Elapsed.Ticks/10;
                    if (wait>0) await Task.Delay((int)Math.Ceiling(wait/1000d));
                    await NextFrame();
                    long work = Stopwatch.GetTimestamp();
                    if (previous!=0 && Stopwatch.GetElapsedTime(previous,work).TotalMilliseconds>1500d/59) drops++;
                    previous=work;
                    frames++;
                    long now = timer.Elapsed.Ticks/10;
                    while (i<points.Length && points[i].TimestampMicroseconds<=now)
                    {
                        var p = points[i++];
                        Accept(p with { DesktopX=p.DesktopX+origin.X, DesktopY=p.DesktopY+origin.Y },
                            Environment.TickCount64,recording.Maximum);
                    }
                    Present();
                    timing.Add(Stopwatch.GetElapsedTime(work).TotalMilliseconds);
                }
                double up = timing[^1];
                timing.Sort();
                if (frames>=600)
                    test.Check("LongStroke",points[^1].TimestampMicroseconds>=10000000,
                        $"median {timing[frames/2]:F3}, p95 {timing[frames*95/100]:F3}, p99 {timing[frames*99/100]:F3}, max {timing[^1]:F3}, up {up:F3} ms, gaps {drops}");
                string name = Path.GetFileNameWithoutExtension(file);
                SavePng(name);
                bool same = expected.Display.Pixels.AsSpan().SequenceEqual(canvas.Paper.Pixels);
                test.Check("WA3.I2."+name,same && received.Count == points.Length && !canvas.Ink.Active &&
                    canvas.Paper.Pixels.Any(p=>p.W>0),$"{i} packets in {frames} frames, equal {same}");
                double error = points.Select((p,k)=>double.Hypot(p.DesktopX-received[k].X,p.DesktopY-received[k].Y)).Max();
                if (points.Any(p=>p.DesktopX!=Math.Truncate(p.DesktopX)))
                {
                    test.Check("WI1."+name,error < 1e-8 && received.Any(p=>p.X!=Math.Truncate(p.X)),$"max error {error:G3} px");
                    var input = points.Select(p=>(p.DesktopX,p.DesktopY)).ToArray();
                    double delta = Math.Abs(Turn(input)-Turn(received.Select(p=>(p.X,p.Y)).ToArray()));
                    test.Check("WI2."+name,delta<1e-8,$"mean turn delta {delta:G3} rad");
                }
                received = null;
            }
        }
        catch (Exception ex) { test.Check("replay",false,ex.ToString()); }
        int code = test.AllPassed ? 0 : 1;
        WriteReport(test,code,"replay");
        return code;
    }

    private static double Turn((double X,double Y)[] points)
    {
        double total = 0;
        int n = 0;
        for (int i=2; i<points.Length; i++)
        {
            var a = points[i-2]; var b = points[i-1]; var c = points[i];
            double x = b.X-a.X, y = b.Y-a.Y, u = c.X-b.X, v = c.Y-b.Y;
            if ((x==0 && y==0) || (u==0 && v==0)) continue;
            total += Math.Abs(Math.Atan2(x*v-y*u,x*u+y*v));
            n++;
        }
        return total/Math.Max(1,n);
    }
}
