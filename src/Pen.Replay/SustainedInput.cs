using System.Diagnostics;
using Pen.Core;
using WinPenKit.Diagnostics;

namespace Pen.Replay;

/// <summary>Sixty seconds of real animation callbacks alternating hover and ink every ten seconds.</summary>
public static class SustainedInput
{
    public const int Seconds = 60;
    private static bool Drawing(double seconds) => seconds >= 0 && seconds < Seconds && (int)(seconds / 10) % 2 == 1;

    public static void EnvironmentInfo(SelfTest test, double scale)
    {
        using var process = Process.GetCurrentProcess();
        var modules = process.Modules.Cast<ProcessModule>().Select(m => m.ModuleName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var path = modules.Contains("av_libGLESv2.dll") ? "ANGLE" :
            modules.Contains("opengl32.dll") ? "OpenGL" : "unknown";
        test.Check("Display", scale > 0, $"scale {scale:P0}, loaded graphics modules suggest {path}, gap threshold {FrameIntervals.LimitMs:F2} ms");
    }

    public static Task Run(SelfTest test, Action<Action<TimeSpan>> requestFrame,
        Action<Sample> feed, Action present, TimeProvider? clock = null, Func<long>? renderEnd = null)
    {
        var trace = clock is null ? CallbackTrace.Create() : null;
        clock ??= TimeProvider.System;
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var hover = new FrameIntervals();
        var draw = new FrameIntervals();
        long first = 0, previous = 0;
        TimeSpan priorTick = default;
        int previousGC = 0;
        double work = 0;
        Phase previousPhase = Phase.Hover;
        bool started = false;
        bool contact = false;
        int strokes = 0;
        void Frame(TimeSpan tick)
        {
            try
            {
                long now = clock.GetTimestamp();
                trace?.Mark(now);
                int collections = GC.CollectionCount(0);
                if (!started) { first = now; started = true; }
                else
                {
                    double gap = clock.GetElapsedTime(previous, now).TotalMilliseconds;
                    (contact ? draw : hover).Record(gap, work, collections - previousGC, (tick - priorTick).TotalMilliseconds,
                        renderEnd?.Invoke() is long end && end >= previous ? clock.GetElapsedTime(previous, end).TotalMilliseconds : null,
                        clock.GetElapsedTime(first, previous).TotalSeconds, previousPhase);
                }
                priorTick = tick;
                previousGC = collections;
                double seconds = clock.GetElapsedTime(first, now).TotalSeconds;
                bool ink = Drawing(seconds);
                if (ink && !contact) strokes++;
                var phase = ink ? (contact ? Phase.Move : Phase.Down) : contact ? Phase.Up : Phase.Hover;
                feed(new Sample
                {
                    X = .5 + .36 * Math.Sin(3 * seconds), Y = .5 + .32 * Math.Sin(4.7 * seconds),
                    Pressure = ink ? .6 + .3 * Math.Sin(5 * seconds) : 0,
                    TiltX = 35, TiltY = 15, Phase = phase, Microseconds = (long)(seconds * 1_000_000)
                });
                present();
                work = clock.GetElapsedTime(now, clock.GetTimestamp()).TotalMilliseconds;
                previousPhase = phase;
                previous = now;
                contact = ink;
                if (seconds < Seconds) requestFrame(Frame);
                else
                {
                    test.Check("Sustain.Duration", strokes == 3 && phase == Phase.Up,
                        $"{seconds:F2}s, {strokes} strokes, final {phase}");
                    Report("Hover", hover);
                    Report("Draw", draw);
                    trace?.Save("Sustain");
                    done.SetResult();
                }
            }
            catch (Exception ex) { done.SetException(ex); }
        }
        void Report(string name, FrameIntervals gaps)
        {
            test.Check("Sustain." + name, gaps.Count > 0 && gaps.Drops == 0,
                $"{gaps.Count} intervals, drops {gaps.Drops}, max {gaps.MaximumMs:F2} ms, gaps [{gaps.Details()}]");
        }
        requestFrame(Frame);
        return done.Task;
    }
}
