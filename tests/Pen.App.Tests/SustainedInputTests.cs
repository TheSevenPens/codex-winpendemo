using Pen.Core;
using Pen.Replay;
using WinPenKit.Diagnostics;

public class SustainedInputTests
{
    private sealed class Clock : TimeProvider
    {
        public long Milliseconds;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => Milliseconds;
    }

    [Theory]
    [InlineData(-1, "")]
    [InlineData(5000, "Sustain.Hover")]
    [InlineData(15000, "Sustain.Draw")]
    public async Task MeasuresFullMinuteAndChargesStallsToPriorPhase(int stall, string failure)
    {
        var clock = new Clock();
        var test = new SelfTest();
        var samples = new List<Sample>();
        var frames = new Queue<Action<TimeSpan>>();
        int presents = 0;
        var finished = SustainedInput.Run(test, frames.Enqueue, samples.Add, () => presents++, clock);
        while (frames.TryDequeue(out var frame))
        {
            Assert.True(clock.Milliseconds < 60100);
            frame(TimeSpan.Zero);
            clock.Milliseconds += clock.Milliseconds == stall ? 40 : 20;
        }
        await finished;
        Assert.Equal(samples.Count, presents);
        Assert.Equal(60_000_000, samples[^1].Microseconds);
        Assert.Equal(Phase.Up, samples[^1].Phase);
        Assert.Equal(3, samples.Count(p => p.Phase == Phase.Down));
        Assert.Equal(3, samples.Count(p => p.Phase == Phase.Up));
        Assert.All(samples, p => Assert.Equal(p.Phase is Phase.Down or Phase.Move, p.Pressure > 0));
        Assert.Equal(stall < 0, test.AllPassed);
        if (stall >= 0) Assert.Contains("[FAIL] " + failure, test.Format());
    }
}
