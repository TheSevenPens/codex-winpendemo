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
        test.Check("Display", scale > 0, $"scale {scale:P0}, loaded graphics modules suggest {path}, gap threshold {1500d/59:F2} ms");
    }

    public static Task Run(SelfTest test, Action<Action<TimeSpan>> requestFrame,
        Action<Sample> feed, Action present, TimeProvider? clock = null)
    {
        clock ??= TimeProvider.System;
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var hover = new List<double>(2400);
        var draw = new List<double>(2400);
        long first = 0, previous = 0;
        bool started = false;
        bool contact = false;
        int strokes = 0;
        void Frame(TimeSpan _)
        {
            try
            {
                long now = clock.GetTimestamp();
                if (!started) { first = now; started = true; }
                else (contact ? draw : hover).Add(clock.GetElapsedTime(previous, now).TotalMilliseconds);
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
                previous = now;
                contact = ink;
                if (seconds < Seconds) requestFrame(Frame);
                else
                {
                    test.Check("Sustain.Duration", strokes == 3 && phase == Phase.Up,
                        $"{seconds:F2}s, {strokes} strokes, final {phase}");
                    Report("Hover", hover);
                    Report("Draw", draw);
                    done.SetResult();
                }
            }
            catch (Exception ex) { done.SetException(ex); }
        }
        void Report(string name, List<double> gaps)
        {
            int drops = gaps.Count(ms => ms > 1500d / 59);
            test.Check("Sustain." + name, gaps.Count > 0 && drops == 0,
                $"{gaps.Count} intervals, drops {drops}, max {gaps.DefaultIfEmpty().Max():F2} ms");
        }
        requestFrame(Frame);
        return done.Task;
    }
}
