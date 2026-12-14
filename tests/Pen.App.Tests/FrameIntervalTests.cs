using Pen.App.Stage1;

public class FrameIntervalTests
{
    [Fact]
    public void OnlyWallTimeOverOneAndAHalfRefreshPeriodsCounts()
    {
        var boundary = new FrameInterval(1500d / 59, 33, 1, 2, .05, 0);
        Assert.False(boundary.Dropped);
        Assert.True((boundary with { Elapsed = Math.BitIncrement(boundary.Elapsed), AnimationTick = 16 }).Dropped);
        Assert.True((boundary with { Elapsed = 33, Collections = 1 }).Dropped);
    }

    [Fact]
    public void ThreeCallbacksProduceTwoIntervalsAndIdentifyTheSlowOne()
    {
        FrameInterval[] gaps = [new(17, 16, 1, 2, .05, 0), new(33, 32, 3, null, .05, 1)];
        string report = FrameInterval.Report(gaps);
        Assert.Contains($"avg {25:F2}, max {33:F2}", report);
        Assert.Contains($"2={33:F2} (tick {32:F2}, prior work {3:F2}, no canvas render, GC 1)", report);
        Assert.DoesNotContain("1=", report);
    }
}
