using Pen.Core;

namespace Pen.Interaction;

public enum Device { None, Pen, Mouse, Touch }

public sealed class Telemetry
{
    public const int HistoryLength = 180;
    private readonly Queue<long> deliveries = new();
    private readonly Queue<double> history = new();
    public IReadOnlyCollection<double> History => history;
    public bool SawRotation { get; private set; }
    public Device Device { get; private set; }
    public Sample Latest { get; private set; }

    public void Accept(Sample sample, long arrivalMs)
    {
        Latest = sample;
        SawRotation |= sample.Twist != 0;
        if (Device != Device.Pen) deliveries.Clear();
        Device = Device.Pen;
        deliveries.Enqueue(arrivalMs);
        if (history.Count == HistoryLength) history.Dequeue();
        history.Enqueue(sample.Pressure);
    }

    public void OtherPointer(Device device) => Device = device;

    public int Rate(long nowMs)
    {
        while (deliveries.TryPeek(out long t) && nowMs - t >= 1000)
            deliveries.Dequeue();
        return deliveries.Count;
    }

    public string Status(long nowMs) => Device switch
    {
        Device.Mouse => "Mouse: no pressure",
        Device.Touch => "Touch ignored",
        Device.Pen => Rate(nowMs) == 0 ? "No new samples" : "Pen detected",
        _ => "No input yet"
    };
}
