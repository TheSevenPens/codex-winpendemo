using System.Globalization;
using System.Text.Json;
using WinPenKit;

namespace Pen.Replay;

public sealed record Recording(PenPoint[] Points, int Maximum)
{
    public static Recording Load(string path)
    {
        var result = path.EndsWith(".json",StringComparison.OrdinalIgnoreCase) ? Corpus(path) : Csv(path);
        if (result.Maximum <= 0 || result.Points.Length == 0) throw new InvalidDataException("Missing samples or maximum");
        return result;
    }

    private static Recording Corpus(string path)
    {
        using var file = JsonDocument.Parse(File.ReadAllBytes(path));
        var root = file.RootElement;
        var columns = root.GetProperty("columns").EnumerateArray().Select(c=>c.GetString()!).ToArray();
        int max = root.GetProperty("device").GetProperty("fullScalePressure").GetInt32();
        var points = new List<PenPoint>();
        void AddRun(JsonElement run)
        {
            foreach (var row in run.GetProperty("readings").EnumerateArray())
            {
                double Read(string key, double fallback = 0)
                {
                    int i = Array.IndexOf(columns,key);
                    return i<0 || row[i].ValueKind == JsonValueKind.Null ? fallback : row[i].GetDouble();
                }
                double az = Read("azimuth"), alt = 90-Read("lean");
                var tilt = PenTilt.ToPlanar(az,alt);
                points.Add(new PenPoint
                {
                    DesktopX = Read("x"), DesktopY = Read("y"), Pressure = (uint)Read("pressure"),
                    TimestampMicroseconds = (long)Read("arrived",Read("at",points.Count*5000)),
                    Azimuth = az, Altitude = alt, TiltX = tilt.TiltX, TiltY = tilt.TiltY, Twist = Read("twist"),
                    Cursor = PenCursorType.PenTip, Source = InputApi.AvaloniaPointer
                });
            }
            if (points.Count>0 && points[^1].Pressure>0) points.Add(points[^1] with { Pressure = 0 });
        }
        if (root.TryGetProperty("strokes",out var strokes))
            foreach (var stroke in strokes.EnumerateArray()) AddRun(stroke);
        else AddRun(root);
        return new(points.ToArray(),max);
    }

    private static Recording Csv(string path)
    {
        var points = new List<PenPoint>();
        int maximum = 1024;
        string[]? columns = null;
        foreach (string line in File.ReadLines(path))
        {
            if (line.StartsWith("# MaxPressure:")) maximum = int.Parse(line.Split(':')[1],CultureInfo.InvariantCulture);
            if (line.StartsWith('#') || string.IsNullOrWhiteSpace(line)) continue;
            if (columns == null) { columns = line.Split(','); continue; }
            var values = line.Split(',');
            double Read(string key, double fallback = 0)
            {
                int i = Array.IndexOf(columns,key);
                return i < 0 ? fallback : double.Parse(values[i],CultureInfo.InvariantCulture);
            }
            int buttons = (int)Read("buttons");
            int phase = Array.IndexOf(columns,"phase");
            double raw = phase >= 0 && values[phase] is "u" or "h" ? 0 : Read("pressure");
            points.Add(new PenPoint
            {
                DesktopX = Read("desktopX",Read("x")), DesktopY = Read("desktopY",Read("y")),
                Pressure = maximum == 1 ? (uint)Math.Round(raw*1000000000) : (uint)raw,
                TimestampMicroseconds = (long)Read("timeUs",points.Count*5000),
                TiltX = Read("tiltX"), TiltY = Read("tiltY"), Twist = Read("twist"),
                Buttons = (uint)(buttons>>1 & 1), Cursor = (buttons&32)!=0 ? PenCursorType.Eraser : PenCursorType.PenTip,
                Source = InputApi.AvaloniaPointer
            });
        }
        if (points.Count>0 && points[^1].Pressure>0) points.Add(points[^1] with { Pressure = 0 });
        return new(points.ToArray(), maximum == 1 ? 1000000000 : maximum);
    }

    public PenPoint[] Fit(int width,int height)
    {
        double left = Points.Min(p=>p.DesktopX), top = Points.Min(p=>p.DesktopY);
        double scale = Math.Min(1, Math.Min((width-80)/Math.Max(1,Points.Max(p=>p.DesktopX)-left),
            (height-80)/Math.Max(1,Points.Max(p=>p.DesktopY)-top)));
        long start = Points[0].TimestampMicroseconds;
        return Points.Select(p=>p with { DesktopX = 40+(p.DesktopX-left)*scale,
            DesktopY = 40+(p.DesktopY-top)*scale, TimestampMicroseconds = p.TimestampMicroseconds-start }).ToArray();
    }
}
