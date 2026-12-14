using Pen.Core;

namespace Pen.Replay;

/// <summary>Track the three sustained strokes without formatting messages during drawing.</summary>
public sealed class StrokeHistory(int before)
{
    private readonly List<(bool Started, bool Deactivated, int Count, bool Active)> lifts = new(3);
    private bool started, deactivated;

    public void OnDeactivated(object? sender, EventArgs args) => deactivated = true;

    public void AfterFeed(Phase phase, bool active, int count)
    {
        if (phase == Phase.Down)
        {
            started = active;
            deactivated = false;
        }
        else if (phase == Phase.Up) lifts.Add((started, deactivated, count, active));
    }

    public bool Passed => lifts.Count == 3 && lifts.Select((lift, i) =>
        lift.Started && !lift.Active && lift.Count == before + i + 1).All(ok => ok);

    public string Details() => string.Join(", ", lifts.Select((s,i) =>
        $"stroke {i+1} started {s.Started} deactivated {s.Deactivated} history {s.Count} active {s.Active}"));
}
