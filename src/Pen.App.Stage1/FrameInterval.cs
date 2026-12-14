namespace Pen.App.Stage1;

/// <summary>One measured callback interval in milliseconds. Only wall time determines a drop.</summary>
internal readonly record struct FrameInterval(double Elapsed, double AnimationTick, double PriorWork,
    double? RenderStart, double RenderDuration, int Collections)
{
    public bool Dropped => Elapsed > 1500d / 59;

    public static string Report(FrameInterval[] intervals)
    {
        // Format after the run so reporting a drop cannot delay the next callback.
        var details = new List<string>();
        for (int i = 0; i < intervals.Length; i++)
        {
            var gap = intervals[i];
            if (!gap.Dropped) continue;
            var render = gap.RenderStart is double start
                ? $"render start {start:F2}, render {gap.RenderDuration:F2}" : "no canvas render";
            details.Add($"{i+1}={gap.Elapsed:F2} (tick {gap.AnimationTick:F2}, prior work {gap.PriorWork:F2}, {render}, GC {gap.Collections})");
        }
        return $"avg {intervals.Average(g => g.Elapsed):F2}, max {intervals.Max(g => g.Elapsed):F2}, gaps {string.Join(", ", details)}";
    }
}
