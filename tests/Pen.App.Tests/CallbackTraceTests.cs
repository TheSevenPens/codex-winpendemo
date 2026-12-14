using System.Diagnostics;
using Pen.Replay;

public class CallbackTraceTests
{
    [Fact]
    public void OptInTracePreservesRawTicksAndSeparatesWorkloads()
    {
        Assert.Null(CallbackTrace.Create(null));
        Assert.Null(CallbackTrace.Create(" "));
        if (!OperatingSystem.IsWindows()) return;
        var path = Path.GetTempFileName();
        try
        {
            var trace = Assert.IsType<CallbackTrace>(CallbackTrace.Create(path));
            trace.Mark(1234567890123);
            trace.Mark(1234567990123);
            Assert.Empty(File.ReadAllText(path));
            trace.Save("Fit.Round");
            trace.Mark(1234569990123);
            trace.Save("Fit.Pencil");
            var rows = File.ReadAllLines(path);
            var tid = uint.Parse(rows[0].Split(',')[1]);
            Assert.NotEqual(0u, tid);
            var prefix = $"{Environment.ProcessId},{tid},{Stopwatch.Frequency},";
            Assert.Equal(new[] {
                prefix + "Fit.Round,0,1234567890123",
                prefix + "Fit.Round,1,1234567990123",
                prefix + "Fit.Pencil,0,1234569990123"
            }, rows);
        }
        finally { File.Delete(path); }
    }
}
