using Pen.Core;
using WinPenKit;

namespace Pen.Replay;

public sealed class PenStream
{
    public PenButtonTracker Buttons { get; } = new();
    private bool contact;

    public Sample Convert(PenPoint point, int maximum, double x, double y)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximum);
        Buttons.Update(point);
        bool down = Buttons.IsTipDown && point.Pressure > 0;
#if FAULTS
        if (Faults.Has("no-pressure")) { if (point.Buttons==1) down=false; }
#endif
        var phase = (contact, down) switch
        {
            (false, true) => Phase.Down,
            (true, true) => Phase.Move,
            (true, false) => Phase.Up,
            _ => Phase.Hover
        };
        contact = down;
        return new(x, y, Math.Min(1, point.Pressure / (double)maximum),
            point.TiltX, point.TiltY, point.Twist, Buttons.IsEraser, point.TimestampMicroseconds, phase);
    }

    public void Reset()
    {
        Buttons.Reset();
        contact = false;
    }
}
