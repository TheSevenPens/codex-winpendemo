using Pen.Core;

public class SampleTests
{
    [Theory]
    [InlineData(30, 0, 0)]
    [InlineData(0, 30, 90)]
    [InlineData(-30, 0, 180)]
    [InlineData(0, -30, 270)]
    [InlineData(45, -45, 315)]
    public void ScreenAngles(double x, double y, double degrees)
    {
        var sample = new Sample { TiltX = x, TiltY = y };
        Assert.Equal(degrees, sample.ScreenAzimuth, 8);
    }

    [Fact]
    public void WA2_NoClock()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "Pen.slnx"))) root = root.Parent;
        Assert.NotNull(root);
        var files = Directory.GetFiles(Path.Combine(root.FullName, "src", "Pen.Core"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Split(Path.DirectorySeparatorChar).Intersect(["bin", "obj"]).Any()).ToList();
        Assert.NotEmpty(files);
        foreach (var file in files)
            Assert.DoesNotMatch(@"DateTime(Offset)?\s*\.\s*(Utc)?Now|Stopwatch|Environment\s*\.\s*TickCount", File.ReadAllText(file));
    }
}
