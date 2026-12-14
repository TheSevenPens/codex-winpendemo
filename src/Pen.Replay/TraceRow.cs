using System.Text.Json;

namespace Pen.Replay;

// Keep archival fields lossless, independently of integer session clocks.
public record TraceRow(double X,double Y,double Pressure,double TimeUs,double TiltX,double TiltY,
    double Twist,uint Buttons,string Phase,string Pointer)
{
    public static void Save(Stream output, TraceRow[] rows)
    {
#if FAULTS
        if (Faults.Has("round-time")) { rows=rows.Select(r=>r with { TimeUs=Math.Round(r.TimeUs) }).ToArray(); }
#endif
        JsonSerializer.Serialize(output,rows);
    }
    public static TraceRow[] Load(Stream input) => JsonSerializer.Deserialize<TraceRow[]>(input) ?? throw new InvalidDataException();
}
