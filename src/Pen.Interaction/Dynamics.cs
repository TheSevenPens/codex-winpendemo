using Pen.Core;

namespace Pen.Interaction;

public enum Driver { Pressure, TiltAmount, TiltDirection, Twist, Speed, Random }
public enum Property { Size, Opacity, Flow, Angle, Scatter, Strength }
public enum Orientation { Fixed, Direction, Tilt }
public enum Symmetry { Off, LeftRight, TopBottom, Both, Radial }

public sealed class Pairing(Driver input,Property output)
{
    public Driver Input=input;
    public Property Output=output;
    public readonly Settings Response=new();
    public double Evaluate(Sample p,double speed,double random)
    {
        double value=Input switch {
            Driver.Pressure=>p.Pressure,
            Driver.TiltAmount=>Math.Atan(double.Hypot(Math.Tan(p.TiltX*Math.PI/180),Math.Tan(p.TiltY*Math.PI/180)))*2/Math.PI,
            Driver.TiltDirection=>p.ScreenAzimuth/360,
            Driver.Twist=>p.Twist/360,
            Driver.Speed=>speed,
            _=>random
        };
#if FAULTS
        if(Faults.Has("no-driver-curve"))return value;
#endif
        return Response.Curve(value);
    }
}

public sealed partial class Settings
{
    public Tip Tip;
    public Orientation Orientation;
    public double Angle,Scatter,Spacing=.12,Texture,Scale=1,Strength=.7,Carry=.85,Tint=.12,TopSpeed=2000;
    public bool VisibleSample;
    public readonly List<Pairing> Dynamics=[];
    public double Factor(Property property,Sample sample,double speed,double random,double fallback=1)
    {
        double result=1;
        bool found=false;
        foreach(var pair in Dynamics)if(pair.Output==property)
        {
            found=true;
            result*=pair.Evaluate(sample,speed/TopSpeed,random);
        }
        return found?result:fallback;
    }
}

public sealed partial class Painter
{
    public double Zoom=1,StringLength;
    public bool CatchUp=true;
    public Symmetry Symmetry;
    public int Copies=6;
    public double CenterX=double.NaN,CenterY=double.NaN;
    public double Speed {get;private set;}
    public Sample BrushPoint=>previous;
    private bool measured;
    private double direction,random;
    private uint sequence;
    public bool MovingPaint=>document.Active && Wet;
    private bool Wet=>strokeTool is Tool.Smudge or Tool.Blender && !active.Erase;
    private void Track(Sample p)
    {
        long elapsed=p.Microseconds-last.Microseconds;
        if(elapsed>0)
        {
            double speed=double.Hypot(p.X-last.X,p.Y-last.Y)*Zoom*1e6/elapsed;
#if FAULTS
            if(Faults.Has("speed-in-document"))speed/=Zoom;
#endif
            Speed=measured?Speed*.7+speed*.3:speed;
            measured=true;
        }
        last=p;
        var next=active.Smooth(previous,p);
        double dx=next.X-previous.X,dy=next.Y-previous.Y;
        double distance=double.Hypot(dx,dy);
        if(StringLength>0)
        {
            double lag=StringLength/Zoom;
#if FAULTS
            if(Faults.Has("slack-string"))lag=0;
#endif
            if(distance<=lag)return;
            next=next with {X=next.X-dx*lag/distance,Y=next.Y-dy*lag/distance};
        }
        Move(next);
    }

    public static (double X,double Y,double Angle,bool Mirror) Copy(Symmetry symmetry,int copy,int count,
        double x,double y,double angle,double cx,double cy)
    {
        if(copy==0)return(x,y,angle,false);
        if(symmetry==Symmetry.Radial)
        {
            double turn=copy*2*Math.PI/count;
            var (s,c)=Math.SinCos(turn);
            return(cx+(x-cx)*c-(y-cy)*s,cy+(x-cx)*s+(y-cy)*c,angle+turn,false);
        }
        bool horizontal=symmetry==Symmetry.LeftRight || symmetry==Symmetry.Both && (copy&1)!=0;
        bool vertical=symmetry==Symmetry.TopBottom || symmetry==Symmetry.Both && (copy&2)!=0;
        if(horizontal){x=2*cx-x;angle=Math.PI-angle;}
        if(vertical){y=2*cy-y;angle=-angle;}
#if FAULTS
        if(Faults.Has("unmirrored-tip"))return(x,y,angle,false);
#endif
        return(x,y,angle,horizontal!=vertical);
    }

    private void Imprint(Sample p,double size)
    {
        if(size<=0)return;
        double Value(Property key,double fallback=1)=>active.Factor(key,p,Speed,random,fallback);
        double angle=active.Angle*Math.PI/180+(active.Orientation switch {
            Orientation.Tilt=>p.ScreenAzimuth*Math.PI/180,
            Orientation.Direction=>direction,
            _=>0
        })+2*Math.PI*Value(Property.Angle,0);
        double aspect=1,texture=active.Texture;
        if(strokeTool==Tool.Pencil)
        {
            texture=active.Grain;
            if(active.Tip==Tip.Round)
            {
                double lean=Math.Atan(double.Hypot(Math.Tan(p.TiltX*Math.PI/180),Math.Tan(p.TiltY*Math.PI/180)));
#if FAULTS
                if(Faults.Has("upright"))lean=0;
#endif
                aspect+=2*Math.Min(1,lean*180/Math.PI/65);
                if(active.Orientation==Orientation.Fixed)angle+=p.ScreenAzimuth*Math.PI/180;
            }
        }
        double scatter=active.Scatter*size*Value(Property.Scatter)*(2*random-1);
        var (sin,cos)=Math.SinCos(direction+Math.PI/2);
        int n=Symmetry switch {Symmetry.Off=>1,Symmetry.Both=>4,Symmetry.Radial=>Math.Clamp(Copies,2,12),_=>2};
        double cx=double.IsNaN(CenterX)?document.Width/2d:CenterX,cy=double.IsNaN(CenterY)?document.Height/2d:CenterY;
        double opacity=Value(Property.Opacity),flow=Value(Property.Flow);
        for(int i=0;i<n;i++)
        {
            var (x,y,a,flip)=Copy(Symmetry,i,n,p.X+scatter*cos,p.Y+scatter*sin,angle,cx,cy);
            if(Wet)
                document.Smear(i,x,y,size,active.Strength*Value(Property.Strength,active.Curve(p.Pressure))*opacity*flow,
                    active.Carry,strokeTool==Tool.Blender?active.Tint:0,active.VisibleSample,active.Tip,a,flip,texture,active.Scale,active.Hardness,active.Size);
            else
            {
                bool spray=strokeTool==Tool.Airbrush;
                if(document.Current.Vector && !document.PaintingMask)
                {
                    var centre=Copy(Symmetry,i,n,p.X,p.Y,angle,cx,cy);
                    document.Remember(i,new(centre.Item1,centre.Item2,size,opacity*flow*(spray?active.Flow:1),spray || flow<1,
                        spray?.05:active.Hardness,aspect,a,texture,active.Tip,flip,active.Scale,x-centre.Item1,y-centre.Item2,p.Pressure));
                }
                document.Dab(x,y,size,opacity*flow*(spray?active.Flow:1),spray || flow<1,
                    spray?.05:active.Hardness,aspect,a,texture,active.Tip,flip,active.Scale);
            }
        }
    }
}
