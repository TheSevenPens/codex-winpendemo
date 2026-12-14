using Pen.Core;
using Pen.Replay;
using WinPenKit.Diagnostics;

public class SustainedInputTests
{
    [Theory]
    [InlineData(true, 12, true)]
    [InlineData(false, 12, false)]
    [InlineData(true, 11, false)]
    public void ChecksEveryStrokeEvenWhenFinalCountMatches(bool started, int middle, bool passes)
    {
        var history = new StrokeHistory(10);
        history.OnDeactivated(null, EventArgs.Empty);
        for (int i = 1; i <= 3; i++)
        {
            history.AfterFeed(Phase.Down, i != 2 || started, 9+i);
            if (i == 2) history.OnDeactivated(null, EventArgs.Empty);
            history.AfterFeed(Phase.Up, false, i == 2 ? middle : 10+i);
        }
        Assert.Equal(passes, history.Passed);
        Assert.Contains("stroke 1 started True deactivated False", history.Details());
        Assert.Contains($"stroke 2 started {started} deactivated True history {middle}", history.Details());
        Assert.Contains("stroke 3 started True deactivated False", history.Details());
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(9.999, false)]
    [InlineData(10, true)]
    [InlineData(19.999, true)]
    [InlineData(20, false)]
    [InlineData(30, true)]
    [InlineData(40, false)]
    [InlineData(50, true)]
    [InlineData(60, false)]
    public void TraceUsesPhaseAtBeginningOfInterval(double at, bool draw)
    {
        Assert.Equal(draw, SustainedInput.Drawing(at));
    }

    private sealed class Clock : TimeProvider
    {
        public long Milliseconds;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => Milliseconds;
    }

    [Fact]
    public void CountsEveryLateIntervalAndBoundsTraceWithoutLosingMaximum()
    {
        var intervals = new FrameIntervals();
        intervals.Record(1500d / 59, 0, 0, 17);
        Assert.Equal(0, intervals.Drops);
        for (int i = 0; i < 15; i++) intervals.Record(26 + i, 1.25, 2, 33);
        Assert.Equal(16, intervals.Count);
        Assert.Equal(15, intervals.Drops);
        Assert.Equal(40d, intervals.MaximumMs);
        Assert.StartsWith($"2={26d:F2}ms/work {1.25:F2}/GC 2/tick {33d:F2}", intervals.Details());
        Assert.EndsWith("+3 more", intervals.Details());
    }

    [Theory]
    [InlineData(-1, "")]
    [InlineData(5000, "Sustain.Hover")]
    [InlineData(9980, "Sustain.Hover")]
    [InlineData(10000, "Sustain.Draw")]
    [InlineData(15000, "Sustain.Draw")]
    [InlineData(19980, "Sustain.Draw")]
    [InlineData(20000, "Sustain.Hover")]
    public async Task MeasuresFullMinuteAndChargesStallsToPriorPhase(int stall, string failure)
    {
        var clock = new Clock();
        var test = new SelfTest();
        var samples = new List<Sample>();
        var frames = new Queue<Action<TimeSpan>>();
        int presents = 0;
        long lastRender = -1;
        var finished = SustainedInput.Run(test, frames.Enqueue, samples.Add, () =>
        {
            presents++;
            clock.Milliseconds += 2;
        }, clock, () => lastRender);
        while (frames.TryDequeue(out var frame))
        {
            Assert.True(clock.Milliseconds < 60100);
            long start = clock.Milliseconds;
            frame(TimeSpan.FromMilliseconds(start));
            if (start != 5000) lastRender = start + 5;
            clock.Milliseconds = start + (start == stall ? 40 : 20);
        }
        await finished;
        Assert.Equal(samples.Count, presents);
        Assert.Equal(60_000_000, samples[^1].Microseconds);
        Assert.Equal(Phase.Up, samples[^1].Phase);
        Assert.Equal(3, samples.Count(p => p.Phase == Phase.Down));
        Assert.Equal(3, samples.Count(p => p.Phase == Phase.Up));
        Assert.All(samples, p => Assert.Equal(p.Phase is Phase.Down or Phase.Move, p.Pressure > 0));
        Assert.Equal(stall < 0, test.AllPassed);
        if (stall >= 0)
        {
            var prior = samples.Single(s => s.Microseconds == stall * 1000L);
            var line = test.Format().Split('\n').Single(l => l.Contains("[FAIL] " + failure));
            Assert.Contains($"{stall / 1000d:F3}s {prior.Phase} {40d:F2}ms/work {2d:F2}/GC ", line);
            string render = stall == 5000 ? "none" : $"{5d:F2}";
            Assert.Contains($"/tick {40d:F2}/render end {render}", line);
        }
    }
}
