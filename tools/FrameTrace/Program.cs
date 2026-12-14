using System.Globalization;
using Microsoft.Diagnostics.Tracing;
using Pen.Replay;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: FrameTrace callbacks.csv capture.etl");
    return 2;
}

var rows = File.ReadLines(args[0]).Select(line => line.Split(',')).ToArray();
if (rows.Length < 2 || rows.Any(r => r.Length != 6 || !r.Take(3).SequenceEqual(rows[0].Take(3))))
    throw new InvalidDataException("Expected one process, UI thread and QPC frequency per file.");
int pid = int.Parse(rows[0][0]), ui = int.Parse(rows[0][1]);
long hz = long.Parse(rows[0][2]);
double Ms(long ticks) => ticks * 1000d / hz;
var gaps = new List<(long Start, long End, string Label)>();
long previous = 0;
foreach (var row in rows)
{
    long stamp = long.Parse(row[5]);
    if (stamp <= previous) throw new InvalidDataException("Non-increasing QPC timestamps.");
    if (row[4] != "0" && Ms(stamp - previous) > FrameIntervals.LimitMs)
        gaps.Add((previous, stamp, $"{row[3]} #{row[4]}"));
    previous = stamp;
}

using var source = new ETWTraceEventSource(args[1]);
var switches = new List<(long Time, int Thread, char State)>();
var presents = new List<(long Time, int Thread)>();
var waits = new List<long>();
var dwm = new List<long>();
// Raw QPC shares the app's Stopwatch epoch. Relative ETL time would need a separate anchor.
#pragma warning disable CS0618
source.Kernel.ThreadCSwitch += e =>
{
    if (e.OldProcessID == pid) switches.Add((e.TimeStampQPC, e.OldThreadID, '-'));
    if (e.NewProcessID == pid) switches.Add((e.TimeStampQPC, e.NewThreadID, '+'));
};
source.Kernel.DispatcherReadyThread += e =>
{
    if (e.AwakenedThreadID == ui) switches.Add((e.TimeStampQPC, ui, 'R'));
};
source.Dynamic.All += e =>
{
    if (e.ProcessID == pid && e.ProviderName == "Microsoft-Windows-DxgKrnl")
    {
        if (e.EventName == "Present") presents.Add((e.TimeStampQPC, e.ThreadID));
        if (e.EventName == "WaitForVerticalBlankEventInternal") waits.Add(e.TimeStampQPC);
    }
    if (e.ProviderName == "Microsoft-Windows-Dwm-Core" && e.EventName == "SCHEDULE_PRESENT/Start")
        dwm.Add(e.TimeStampQPC);
};
#pragma warning restore CS0618
source.Process();
Console.WriteLine($"PID {pid}, UI thread {ui}, {gaps.Count} long intervals, {source.EventsLost} events lost");
if (source.EventsLost != 0 || presents.Count == 0 || dwm.Count == 0 || !switches.Any(s => s.State == 'R'))
{
    Console.Error.WriteLine("Incomplete trace. Check profiles, PID and lost events.");
    return 1;
}

long first = long.Parse(rows[0][5]);
if (dwm[0] > first || dwm[^1] < previous || !presents.Any(p => p.Time >= first && p.Time <= previous))
    throw new InvalidDataException("Capture does not cover the workload.");
var render = presents.Where(p => p.Time >= first && p.Time <= previous)
    .GroupBy(p => p.Thread).MaxBy(g => g.Count())!.Key;
Console.WriteLine($"Most frequent Present thread {render}. All times in ms from the preceding callback.");
foreach (var (start, end, label) in gaps)
{
    string Times(IEnumerable<long> times) => string.Join(",", times.Where(t => t >= start && t < end)
        .Select(t => Ms(t-start).ToString("F2")));
    string OffCpu(int thread)
    {
        long? off = null, ready = null;
        var spans = new List<string>();
        foreach (var s in switches)
        {
            if (s.Time >= end) break;
            if (s.Thread != thread) continue;
            if (s.State == '-') { off = s.Time; ready = null; }
            else if (s.State == 'R') ready = s.Time;
            else if (off is long from)
            {
                double begin = Ms(Math.Max(start, from)-start), finish = Ms(s.Time-start);
                if (finish-begin >= .5)
                    spans.Add($"{begin:F2}-{finish:F2}" + (ready is long r ? $" (ready {Ms(r-start):F2})" : ""));
                off = null;
            }
        }
        if (off is long last) spans.Add($"{Ms(Math.Max(start,last)-start):F2}-end");
        return string.Join(", ", spans);
    }
    Console.WriteLine($"{label} {Ms(end-start):F2} | Present [{Times(presents.Select(p=>p.Time))}] | VBlank wait event [{Times(waits)}] | DWM [{Times(dwm)}]");
    Console.WriteLine($"  UI off CPU [{OffCpu(ui)}] | Present thread off CPU [{OffCpu(render)}]");
}
return 0;
