using Pen.Core;

namespace Pen.Replay;

/// <summary>Count every callback gap while retaining bounded detail off the timing path.</summary>
public sealed class FrameIntervals
{
    public const double LimitMs = 1500d / 59;
    private readonly List<(int Index, double? At, Phase Phase, double Gap, double Work, int Collections, double Tick, double? RenderEnd)> slow = new(12);

    public int Count { get; private set; }
    public int Drops { get; private set; }
    public double MaximumMs { get; private set; }

    public void Record(double gapMs, double previousWorkMs, int collections, double tickMs,
        double? renderEndMs = null, double? previousSeconds = null, Phase previousPhase = default)
    {
        Count++;
        MaximumMs = Math.Max(MaximumMs, gapMs);
        if (gapMs <= LimitMs) return;
        Drops++;
        if (slow.Count < 12)
            slow.Add((Count, previousSeconds, previousPhase, gapMs, previousWorkMs, collections, tickMs, renderEndMs));
    }

    public string Details()
    {
        var trace = string.Join(", ", slow.Select(g =>
        {
            string at = g.At is double t ? $"{t:F3}s {g.Phase} " : $"{g.Index}=";
            string render = g.RenderEnd is double end ? $"{end:F2}" : "none";
            return $"{at}{g.Gap:F2}ms/work {g.Work:F2}/GC {g.Collections}/tick {g.Tick:F2}/render end {render}";
        }));
        return Drops > slow.Count ? $"{trace}, +{Drops - slow.Count} more" : trace;
    }
}
