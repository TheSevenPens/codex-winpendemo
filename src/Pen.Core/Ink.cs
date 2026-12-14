using System.Numerics;

namespace Pen.Core;

public enum BrushKind { Width, Opacity, TiltDirection, TiltAmount, Rotation }
public enum Placement { Distance, EverySample, NewPosition }
public readonly record struct Nib(double Major, double Minor, double Angle);

public sealed record Brush(BrushKind Kind = BrushKind.Width, double Size = 24, double Spacing = .15,
    double Opacity = 1, bool Flow = false, int Hertz = 0, Placement Placement = Placement.Distance)
{
    public Nib Shape(Sample p)
    {
        if (Kind == BrushKind.Width)
        {
            double d = Size*(.1+.9*p.Pressure);
            return new(d,d,0);
        }
        if (Kind == BrushKind.Opacity) return new(Size,Size,0);
        double angle = (Kind == BrushKind.Rotation ? p.Twist : p.ScreenAzimuth)*Math.PI/180;
        double lean = Math.Atan(double.Hypot(Math.Tan(p.TiltX*Math.PI/180),Math.Tan(p.TiltY*Math.PI/180)));
        return new(Kind == BrushKind.TiltAmount ? Size*(.4+lean) : Size*1.8, Size*.4, angle);
    }
}

public sealed class Ink(Surface display)
{
    public Surface Display => display;
    public void LoadBackground() => Array.Copy(display.Pixels,paint.Pixels,paint.Pixels.Length);
    private readonly Surface paint = new(display.Width,display.Height);
    private readonly Surface mask = new(display.Width,display.Height);
    private readonly HashSet<int> affected = [];
    public bool Active { get; private set; }
    public Brush Brush { get; set; } = new();
    private Brush current = new();
    private Sample previous;
    private double gap;
    private double nextTime;
    public Action<Sample,Nib>? Observe { get; set; }

    public void Feed(Sample p)
    {
#if FAULTS
        if (Faults.Has("commit-cancel")) { if (p.Phase==Phase.Cancel) End(true); }
#endif
#if FAULTS
        if (Faults.Has("release-tail")) { if (p.Phase==Phase.Up && Active) Move(p with {Pressure=1}); }
#endif
        switch (p.Phase)
        {
            case Phase.Cancel: End(false); return;
            case Phase.Up: End(true); return;
            case Phase.Down:
                End(false);
                if (p.X < 0 || p.Y < 0 || p.X >= display.Width || p.Y >= display.Height) return;
                current = Brush;
                Active = true;
                previous = p;
                nextTime = p.Microseconds + 1e6/current.Hertz;
                Stamp(p);
                return;
            case Phase.Move when Active: Move(p); break;
        }
    }

    private void Move(Sample p)
    {
#if FAULTS
        if (Faults.Has("no-interpolation")) { p = p with { Pressure=previous.Pressure }; }
#endif
#if FAULTS
        if (Faults.Has("no-airbrush")) { current = current with { Hertz=0 }; }
#endif
        if (current.Hertz>0)
            while (nextTime <= p.Microseconds)
            {
                Stamp(previous, false);
                nextTime += 1e6/current.Hertz;
            }
#if FAULTS
        if (Faults.Has("gap-blob")) { if(p.Microseconds-previous.Microseconds>20000) mask.Dab(previous.X,previous.Y,50,50,0,Vector4.One); }
#endif
        double dx = p.X-previous.X, dy = p.Y-previous.Y;
        double length = double.Hypot(dx,dy);
        if (current.Placement != Placement.Distance)
        {
            if (length>0 || current.Placement==Placement.EverySample) Stamp(p);
        }
        else
        {
            double walked = 0;
            while (walked + gap <= length)
            {
                walked += gap;
                double t = walked/length;
                double turn = (p.Twist-previous.Twist+540)%360-180;
                Stamp(p with
                {
                    X = previous.X+dx*t, Y = previous.Y+dy*t,
                    Pressure = previous.Pressure+(p.Pressure-previous.Pressure)*t,
                    TiltX = previous.TiltX+(p.TiltX-previous.TiltX)*t,
                    TiltY = previous.TiltY+(p.TiltY-previous.TiltY)*t,
                    Twist = previous.Twist+turn*t
                });
            }
            gap -= length-walked;
        }
        previous = p;
    }

    private void Stamp(Sample p, bool advance = true)
    {
#if FAULTS
        if (Faults.Has("wide-gaps")) { current = current with { Spacing=3 }; }
#endif
#if FAULTS
        if (Faults.Has("flow-only")) { current = current with { Flow=true }; }
#endif
        var shape = current.Shape(p);
        if (advance) gap = Math.Max(.5,current.Spacing*shape.Minor);
#if FAULTS
        if (Faults.Has("ignore-eraser")) { p = p with { Eraser=false }; }
#endif
        var color = p.Eraser ? new Vector4(1,0,0,1) : new Vector4(.035f,.075f,.13f,1);
        double strength = current.Kind == BrushKind.Opacity ? p.Pressure : 1;
        mask.Dab(p.X,p.Y,shape.Major,shape.Minor,shape.Angle,
            color*(float)(strength*current.Opacity),current.Flow);
        Observe?.Invoke(p,shape);
    }

    public void Preview()
    {
        foreach (int id in mask.Dirty)
        {
            affected.Add(id);
            display.Dirty.Add(id);
            var (x,y,w,h) = mask.TileBounds(id);
            for (int j=y; j<y+h; j++)
            {
                int start = j*display.Width+Math.Max(x,mask.Left[j]);
                int end = j*display.Width+Math.Min(x+w,mask.Right[j]);
                for (int i=start; i<end; i++)
                    display.Pixels[i] = Surface.Over(mask.Pixels[i],paint.Pixels[i]);
            }
        }
        mask.Dirty.Clear();
    }

    public void End(bool commit)
    {
        if (!Active) return;
        Preview();
        foreach (int id in affected)
        {
            var (x,y,w,h) = mask.TileBounds(id);
            if (!commit) display.Dirty.Add(id);
            for (int j=y; j<y+h; j++)
            {
                int left = Math.Max(x,mask.Left[j]);
                int count = Math.Min(x+w,mask.Right[j])-left;
                if (count<=0) continue;
                int i = j*display.Width+left;
                if (commit) Array.Copy(display.Pixels,i,paint.Pixels,i,count);
                else Array.Copy(paint.Pixels,i,display.Pixels,i,count);
                Array.Clear(mask.Pixels,i,count);
            }
        }
        Array.Fill(mask.Left,display.Width);
        Array.Clear(mask.Right);
        affected.Clear();
        Active = false;
    }

    public void Clear()
    {
#if FAULTS
        if (Faults.Has("keep-after-clear")) { if (Active) { display.Clear(); return; } }
#endif
        End(false);
        paint.Clear();
        display.Clear();
    }
}
