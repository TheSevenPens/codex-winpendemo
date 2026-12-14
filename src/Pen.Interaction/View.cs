using Pen.Core;

namespace Pen.Interaction;

public sealed class View
{
    private static readonly double[] Steps = [1d/32,1d/16,1d/12,.125,1d/6,.25,1d/3,.5,2d/3,1,1.5,2,3,4,6,8,12,16,24,32,64];
    public double Zoom { get; private set; } = 1;
    public double Angle { get; private set; }
    public bool Horizontal { get; private set; }
    public bool Vertical { get; private set; }
    public double X { get; private set; }
    public double Y { get; private set; }
    public double A { get; private set; } = 1;
    public double B { get; private set; }
    public double C { get; private set; }
    public double D { get; private set; } = 1;
    public bool Sharp => Zoom>=2 || (Zoom>=1 && Angle%90==0);

    public (double X,double Y) Map(double x,double y) => (A*x+C*y+X,B*x+D*y+Y);
    public (double X,double Y) Inverse(double x,double y)
    {
#if FAULTS
        if(Faults.Has("bad-inverse")) { x+=1; }
#endif
        x-=X; y-=Y;
        double det=A*D-B*C;
        return ((D*x-C*y)/det,(A*y-B*x)/det);
    }

    public Sample Transform(Sample p)
    {
        var pos=Inverse(p.X,p.Y);
        double dx=Math.Tan(p.TiltX*Math.PI/180),dy=Math.Tan(p.TiltY*Math.PI/180);
        var (s,c)=Math.SinCos(p.Twist*Math.PI/180);
#if FAULTS
        if(Faults.Has("no-tilt")) { return p with { X=pos.X,Y=pos.Y }; }
#endif
#if FAULTS
        if(Faults.Has("no-view")) { return p; }
#endif
        return p with { X=pos.X,Y=pos.Y,TiltX=Math.Atan((A*dx+B*dy)/Zoom)*180/Math.PI,
            TiltY=Math.Atan((C*dx+D*dy)/Zoom)*180/Math.PI,
            Twist=(Math.Atan2(C*c+D*s,A*c+B*s)*180/Math.PI+360)%360 };
    }

    public void Pan(double dx,double dy)
    {
#if FAULTS
        if(Faults.Has("no-pan")) { if(dx==100 && dy==50) return; }
#endif
        X+=dx; Y+=dy;
#if FAULTS
        if(Faults.Has("fractional")) { return; }
#endif
        if (Angle%90==0 && Zoom==Math.Round(Zoom)) { X=Math.Round(X); Y=Math.Round(Y); }
    }

    public void Set(double cx,double cy,double? zoom=null,double? angle=null,bool flipX=false,bool flipY=false)
    {
#if FAULTS
        if(Faults.Has("no-zoom-rung")) { if(zoom==1) zoom=1.25; }
#endif
        var anchor=Inverse(cx,cy);
        Zoom=Math.Clamp(zoom??Zoom,.001,64);
        Angle=(((angle??Angle)+180)%360+360)%360-180;
#if FAULTS
        if(Faults.Has("unbounded")) { Angle=angle??Angle; }
#endif
        Horizontal^=flipX; Vertical^=flipY;
#if FAULTS
        if(Faults.Has("no-vertical")) { Vertical=false; }
#endif
        var (s,c)=Math.SinCos(Angle*Math.PI/180);
        if (Angle%90==0) { s=Math.Round(s); c=Math.Round(c); }
        double zx=Horizontal ? -Zoom : Zoom, zy=Vertical ? -Zoom : Zoom;
        A=c*zx; B=s*zx; C=-s*zy; D=c*zy;
        var now=Map(anchor.X,anchor.Y);
#if FAULTS
        if(Faults.Has("lost-anchor")) { return; }
#endif
        Pan(cx-now.X,cy-now.Y);
    }

    public void Fit(double w,double h,int width=4000,int height=3000)
    {
        Set(0,0,Math.Min((w-32)/width,(h-32)/height),0,Horizontal,Vertical);
        X=(w-width*Zoom)/2; Y=(h-height*Zoom)/2;
        Pan(0,0);
    }

    public void Navigate(string command, double viewportWidth, double viewportHeight,
        int documentWidth = 4000, int documentHeight = 3000)
    {
        double x = viewportWidth / 2, y = viewportHeight / 2;
        switch (command)
        {
            case "fit": Fit(viewportWidth, viewportHeight, documentWidth, documentHeight); break;
            case "actual": Set(x, y, 1); break;
            case "in": case "out": Step(command == "in" ? 1 : -1, x, y); break;
            case "left": case "right": Set(x, y, angle: Math.Round(Angle) + (command == "left" ? -15 : 15)); break;
            case "reset": Set(x, y, angle: 0); break;
            case "h": case "v": Set(x, y, flipX: command == "h", flipY: command == "v"); break;
            default: throw new ArgumentException("Unknown view command.", nameof(command));
        }
    }

    public void Step(int direction,double x,double y) => Set(x,y,direction>0 ?
        Steps.FirstOrDefault(z=>z>Zoom+1e-9,64) : Steps.LastOrDefault(z=>z<Zoom-1e-9,Steps[0]));
}
