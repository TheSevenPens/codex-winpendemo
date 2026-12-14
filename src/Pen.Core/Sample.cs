namespace Pen.Core;

public enum Phase { Hover, Down, Move, Up, Cancel }

public readonly record struct Sample(
    double X, double Y, double Pressure, double TiltX, double TiltY,
    double Twist, bool Eraser, long Microseconds, Phase Phase)
{
    // Screen convention: clockwise from right. WinPenKit uses a different zero.
    public double ScreenAzimuth
    {
        get
        {
            double x = Math.Tan(TiltX * Math.PI / 180);
            double y = Math.Tan(TiltY * Math.PI / 180);
            return (Math.Atan2(y, x) * 180 / Math.PI + 360) % 360;
        }
    }
}
