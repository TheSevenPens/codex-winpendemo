using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Pen.Replay;

/// <summary>Optional QPC markers for matching self-test callbacks to Windows ETW events.</summary>
public sealed class CallbackTrace
{
    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    private readonly uint thread = GetCurrentThreadId();
    private readonly List<long> samples = new(8192);
    private readonly string path;
    private CallbackTrace(string path) => this.path = path;

    public static CallbackTrace? Create() => Create(Environment.GetEnvironmentVariable("PEN_CALLBACK_TRACE"));

    public static CallbackTrace? Create(string? path) =>
        OperatingSystem.IsWindows() && !string.IsNullOrWhiteSpace(path)
            ? new(path) : null;

    public void Mark(long timestamp) => samples.Add(timestamp);

    public void Save(string workload)
    {
        using var file = File.AppendText(path);
        for (int i = 0; i < samples.Count; i++)
            file.WriteLine($"{Environment.ProcessId},{thread},{Stopwatch.Frequency},{workload},{i},{samples[i]}");
        samples.Clear();
    }
}
