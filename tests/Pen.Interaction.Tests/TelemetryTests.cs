using Pen.Core;
using Pen.Interaction;

public class TelemetryTests
{
    [Fact]
    public void WA1_InspectBothAssemblies()
    {
        foreach (var assembly in new[] { typeof(Sample).Assembly, typeof(Telemetry).Assembly })
        {
            Assert.True(assembly.GetTypes().Length > 1);
            Assert.DoesNotContain(assembly.GetReferencedAssemblies(),
                a => a.Name!.StartsWith("Avalonia") || a.Name.StartsWith("WinPenKit"));
        }
    }

    [Fact]
    public void CountsDeliveredPointsAndFreezesWhenStill()
    {
        var data = new Telemetry();
        Assert.Equal("No input yet", data.Status(0));
        for (int i = 0; i < 181; i++)
            data.Accept(new Sample { Twist = i == 0 ? 80 : 0, Pressure = i / 180d }, 10);
        Assert.Equal(181, data.Rate(1009));
        Assert.Equal("No new samples", data.Status(1010));
        Assert.True(data.SawRotation);
        Assert.Equal(180, data.History.Count);
        Assert.Equal(1 / 180d, data.History.First());
        Assert.Equal(1, data.History.Last());
    }
}
