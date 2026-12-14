using Pen.Core;

namespace Pen.Interaction;

public enum Tool { Round,Eraser }
public sealed class Settings
{
    public double Size=16,Opacity=1,Low,High=1,Bend,Position,Pressure,Taper,Minimum=1;
    public bool EndTaper;
    public double Curve(double raw)
    {
#if FAULTS
        if(Faults.Has("no-deadzone")) { Low=0; }
#endif
        if(raw<=Low) return 0;
        if(raw>=High) return 1;
        return Math.Pow((raw-Low)/(High-Low),Math.Pow(4,-Bend));
    }
    public void Resize(bool increase) => Size=Math.Clamp(increase ?
        Math.Max(Size+1,Math.Round(Size*1.12)) : Math.Min(Size-1,Math.Round(Size/1.12)),1,300);
    public Sample Smooth(Sample last,Sample p)
    {
#if FAULTS
        if(Faults.Has("no-pressure-ema")) { Pressure=0; }
#endif
#if FAULTS
        if(Faults.Has("no-position-ema")) { Position=0; }
#endif
        return p with
    {
        X=p.X+(last.X-p.X)*Position,Y=p.Y+(last.Y-p.Y)*Position,
        Pressure=p.Pressure+(last.Pressure-p.Pressure)*Pressure
        };
    }
}

public sealed class Painter(Document document)
{
    public Document Document => document;
    public Tool Tool { get; set; }
    public Dictionary<Tool,Settings> Options { get; }=Enum.GetValues<Tool>().ToDictionary(k=>k,_=>new Settings());
    public Settings Current => Options[Tool];
    public uint Color { get; set; }=0x302010;
    public string Message { get; private set; }="";
    private Settings active=new();
    private Sample previous,last;
    private double gap,length;
    private readonly List<(Sample Point,double Distance)> path=[];
    public bool FullRedraw { get; set; }
    private readonly HashSet<string> erasers=[];
    public void HoldEraser(string source,bool on)
    {
        if(on) erasers.Add(source); else erasers.Remove(source);
    }
    public Tool Effective => erasers.Count>0 ? Tool.Eraser : Tool;

    public void Feed(Sample p)
    {
        if(p.Phase==Phase.Cancel) { document.Cancel();return; }
        if(p.Phase==Phase.Up)
        {
            if(!document.Active) return;
#if FAULTS
        if(Faults.Has("no-catchup")) { active.Position=0; }
#endif
            if(active.Position>0) Move(previous with { X=last.X,Y=last.Y });
            if(active.EndTaper && active.Taper>0 && length>0) Redraw();
            document.Commit();
            return;
        }
        if(p.Phase==Phase.Down)
        {
#if FAULTS
        if(Faults.Has("sticky-eraser")) { if(p.Eraser) Tool=Tool.Eraser; }
#endif
            var tool=p.Eraser ? Tool.Eraser : Effective;
#if FAULTS
        if(Faults.Has("shared-curve")) { Options[Tool.Round].Bend=Options[Tool.Eraser].Bend; }
#endif
            active=Options[tool];
            if(!document.Begin(Color,active.Opacity,tool==Tool.Eraser))
            {
                Message=document.Current.Visible ? "Layer locked" : "Layer hidden";
                return;
            }
            Message="";
            length=0;
            path.Clear();
            Stamp(p,0);
            previous=last=p;
        }
        else if(p.Phase==Phase.Move && document.Active)
        {
            last=p;
            Move(active.Smooth(previous,p));
        }
    }

    private static Sample Between(Sample a,Sample b,double t) => b with
    {
        X=a.X+t*(b.X-a.X),Y=a.Y+t*(b.Y-a.Y),Pressure=a.Pressure+t*(b.Pressure-a.Pressure)
    };

    private void Move(Sample p)
    {
        double segment=double.Hypot(p.X-previous.X,p.Y-previous.Y);
        double distance=0;
        while(distance+gap<=segment)
        {
            distance+=gap;
            Stamp(Between(previous,p,distance/segment),length+distance);
        }
        gap-=segment-distance;
        length+=segment;
        previous=p;
    }

    private double Diameter(Sample p,double distance,bool end)
    {
#if FAULTS
        if(Faults.Has("no-minimum")) { active.Minimum=0; }
#endif
        double pressure=active.Curve(p.Pressure);
#if FAULTS
        if(Faults.Has("minimum-deadzone")) { if(pressure==0) return 3; }
#endif
        if(pressure==0) return 0;
        double t=active.Taper==0 ? 1 : Math.Clamp((end ? Math.Min(distance,length-distance) : distance)/active.Taper,0,1);
        return Math.Max(active.Minimum,active.Size*pressure*t*t*(3-2*t));
    }

    private void Stamp(Sample p,double distance)
    {
        double size=Diameter(p,distance,false);
        gap=Math.Max(.5,size*.12);
#if FAULTS
        if(Faults.Has("start-spacing")) { gap=active.Size*.15; }
#endif
        document.Dab(p.X,p.Y,size);
        if(active.EndTaper && active.Taper>0) path.Add((p,distance));
    }

    private void Redraw()
    {
#if FAULTS
        if(!Faults.Has("short-lift"))
#endif
        if(path[^1].Distance<length) path.Add((previous,length));
        int start=Math.Max(0,path.FindIndex(d=>d.Distance>=length-active.Taper)-1);
        for(int i=FullRedraw?0:start;i<path.Count;i++)
        {
            var (p,d)=path[i];
            document.StartRedraw(p.X,p.Y,Diameter(p,d,false)+2);
        }
#if FAULTS
        if(Faults.Has("lost-crossing")) { if(!FullRedraw) path.RemoveRange(0,start); }
#endif
        for(int i=0;i<path.Count;i++)
        {
            var (p,d)=path[i];
            double size=Diameter(p,d,true);
            document.Dab(p.X,p.Y,size);
            if(i<start || i==path.Count-1) continue;
            var next=path[i+1];
            double delta=next.Distance-d;
            double smaller=Math.Min(size,Diameter(next.Point,next.Distance,true));
            int parts=(int)Math.Ceiling(delta/Math.Max(.5,.12*smaller));
#if FAULTS
        if(Faults.Has("end-spacing")) { parts=1; }
#endif
            for(int j=1;j<parts;j++)
            {
                double t=(double)j/parts;
                var q=Between(p,next.Point,t);
                document.Dab(q.X,q.Y,Diameter(q,d+t*delta,true));
            }
        }
        document.FinishRedraw();
    }
}
