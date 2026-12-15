using Pen.Core;

namespace Pen.Interaction;

public enum Tool { Round,Eraser,Airbrush,Pencil,Smudge,Blender }
public sealed partial class Settings
{
    public double Size=16,Opacity=1,Low,High=1,Bend,Position,Pressure,Taper,Minimum=1;
    public bool EndTaper,Spray,Erase;
    public double Flow=.04,Rate=60,Grain=.35,Hardness=1;
    public HashSet<string> Promoted=new(){"Size","Opacity"};
    public void Node(bool high,double value)
    {
#if FAULTS
        if(Faults.Has("cross")) { Low=value;return; }
#endif
        if(high) High=Math.Clamp(value,Low+.01,1);
        else Low=Math.Clamp(value,0,High-.01);
    }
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

public sealed partial class Painter(Document initial)
{
    private Document document=initial;
    public Document Document => document;
    public void Switch(Document next)
    {
        if(document.Active)throw new InvalidOperationException("Finish the stroke before switching.");
        document=next;
    }
    public Tool Tool { get; set; }
    public Dictionary<Tool,Settings> Options { get; }=Enum.GetValues<Tool>().ToDictionary(k=>k,k=>k switch
    {
        Tool.Airbrush=>new Settings { Size=60,Promoted=["Size","Opacity","Spray"] },
        Tool.Pencil=>new Settings { Size=10 },
        Tool.Smudge or Tool.Blender=>new Settings { Size=48,Spacing=.16,Promoted=["Size","Strength","Length"] },
        _=>new Settings()
    });
    public Settings Current => Options[Tool];
    public uint Color { get; set; }=0x302010;
    public string Message { get; private set; }="";
    private Settings active=new();
    private Sample previous,last;
    private Tool strokeTool;
    private double sprayDebt;
    public bool Spraying=>document.Active && strokeTool==Tool.Airbrush && active.Spray;
    public void Tick(double seconds)
    {
#if FAULTS
        if(Faults.Has("no-clock")) return;
        if(Faults.Has("always-spray")) active.Spray=true;
#endif
        if(!Spraying) return;
        sprayDebt=Math.Min(10,sprayDebt+seconds*active.Rate);
        while(sprayDebt>=1)
        {
            Draw(previous,Diameter(previous,length,false));
            sprayDebt--;
        }
    }

    public bool PickCurrentLayer { get; set; }
    public void Pick(int x,int y)
    {
        if(x>=0 && y>=0 && x<document.Width && y<document.Height)
        {
            if(!PickCurrentLayer) Color=document.Composite(x,y)&0xffffff;
            else
            {
                uint p=document.LayerPixel(document.Current,y*document.Width+x),a=p>>24;
                uint Straight(int n)=>a==0?0:Math.Min(255,(((p>>n)&255)*255+a/2)/a);
                Color=Straight(0)|(Straight(8)<<8)|(Straight(16)<<16);
            }
        }
#if FAULTS
        if(Faults.Has("no-pick")) Color=0;
#endif
    }
    private double gap,length,lastStamp;
    public void FinishVertex()
    {
        if(!document.Active)return;
        if(previous.X!=last.X || previous.Y!=last.Y)Move(last);
        if(length>lastStamp+1e-8)Stamp(previous,length);
    }
    private readonly List<(Sample Point,double Distance,double Direction,double Speed,double Random)> path=[];
    public bool FullRedraw { get; set; }
    private readonly HashSet<string> erasers=[];
    public void HoldEraser(string source,bool on)
    {
        if(on) erasers.Add(source); else erasers.Remove(source);
    }
    public Tool Effective => erasers.Count>0 ? Tool.Eraser : Tool;

    public void Feed(Sample p)
    {
        if(p.Phase==Phase.Cancel) { CancelSwipe();document.Cancel();return; }
        if(document.Current.Vector && !document.PaintingMask && VectorInput(p))return;
        if(p.Phase==Phase.Up)
        {
            if(!document.Active) return;
#if FAULTS
        if(Faults.Has("no-catchup")) { active.Position=0; }
#endif
            if(StringLength>0 && CatchUp)
            {
                var end=p.X==0 && p.Y==0?last:p;
                Move(previous with { X=end.X,Y=end.Y });
                if(gap>0) Stamp(previous,length);
            }
            else if(StringLength==0 && active.Position>0) Move(previous with { X=last.X,Y=last.Y });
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
            strokeTool=tool;
            sprayDebt=0;
            active=Options[tool];
            if(!document.Begin(Color,active.Opacity,tool==Tool.Eraser || active.Erase))
            {
                Message=!document.Current.IsVisible?"Layer hidden":document.Current.Kind!=LayerKind.Paint && !document.PaintingMask
                    ?"Select a paint layer or a mask.":"Layer locked";
                return;
            }
            Message="";
            if(document.Current.Vector && !document.PaintingMask)document.RecordBrush(tool.ToString());
            Speed=direction=length=0;measured=false;sequence=12345;
            path.Clear();
            Stamp(p,0);
            previous=last=p;
        }
        else if(p.Phase==Phase.Move && document.Active)
        {
            Track(p);
        }
    }

    private static Sample Between(Sample a,Sample b,double t) => b with
    {
        X=a.X+t*(b.X-a.X),Y=a.Y+t*(b.Y-a.Y),Pressure=a.Pressure+t*(b.Pressure-a.Pressure)
    };

    private void Move(Sample p)
    {
        double segment=double.Hypot(p.X-previous.X,p.Y-previous.Y);
        if(segment>0)direction=Math.Atan2(p.Y-previous.Y,p.X-previous.X);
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
        double pressure=active.Factor(Property.Size,p,Speed,random,Wet?1:active.Curve(p.Pressure));
#if FAULTS
        if(Faults.Has("minimum-deadzone")) { if(pressure==0) return 3; }
#endif
        if(pressure==0) return 0;
        double t=active.Taper==0 ? 1 : Math.Clamp((end ? Math.Min(distance,length-distance) : distance)/active.Taper,0,1);
        return Math.Max(active.Minimum,active.Size*pressure*t*t*(3-2*t));
    }

    private void Draw(Sample p,double size)=>Imprint(p,size);

    private void Stamp(Sample p,double distance)
    {
        lastStamp=distance;
        sequence=unchecked(sequence*1664525+1013904223);
        random=sequence/4294967296d;
        double size=Diameter(p,distance,false);
        gap=Math.Max(.5,size*active.Spacing);
        if(Wet && active.EndTaper && active.Taper>0)document.SavePickup(path.Count,distance,active.Taper);
#if FAULTS
        if(Faults.Has("start-spacing")) { gap=active.Size*.15; }
#endif
        Draw(p,size);
        if(active.EndTaper && active.Taper>0) path.Add((p,distance,direction,Speed,random));
    }

    private void Redraw()
    {
        if(document.Current.Vector && !document.PaintingMask)document.RecordBrush(strokeTool.ToString());
#if FAULTS
        if(!Faults.Has("short-lift"))
#endif
        if(path[^1].Distance<length) path.Add((previous,length,direction,Speed,random));
        int start=Math.Max(0,path.FindIndex(d=>d.Distance>=length-active.Taper)-1);
        int replay=Wet?document.RestorePickup(start):0;
        for(int i=Wet?path.Count:FullRedraw?0:start;i<path.Count;i++)
        {
            var (p,d,heading,speed,seed)=path[i];
            direction=heading;Speed=speed;random=seed;
            int copies=Symmetry switch {Symmetry.Off=>1,Symmetry.Both=>4,Symmetry.Radial=>Copies,_=>2};
            for(int copy=0;copy<copies;copy++)
            {
                var mark=Copy(Symmetry,copy,copies,p.X,p.Y,0,double.IsNaN(CenterX)?document.Width/2d:CenterX,double.IsNaN(CenterY)?document.Height/2d:CenterY);
                document.StartRedraw(mark.X,mark.Y,Diameter(p,d,false)*((strokeTool==Tool.Pencil?3:1)+2*active.Scatter)+2);
            }
        }
#if FAULTS
        if(Faults.Has("lost-crossing")) { if(!FullRedraw) path.RemoveRange(0,start); }
#endif
        for(int i=replay;i<path.Count;i++)
        {
            var (p,d,heading,speed,seed)=path[i];
            direction=heading;Speed=speed;random=seed;
            double size=Diameter(p,d,true);
            Draw(p,size);
            if(i<start || i==path.Count-1) continue;
            var next=path[i+1];
            double delta=next.Distance-d;
            double smaller=Math.Min(size,Diameter(next.Point,next.Distance,true));
            int parts=(int)Math.Ceiling(delta/Math.Max(.5,active.Spacing*smaller));
#if FAULTS
        if(Faults.Has("end-spacing")) { parts=1; }
#endif
            for(int j=1;j<parts;j++)
            {
                double t=(double)j/parts;
                var q=Between(p,next.Point,t);
                Draw(q,Diameter(q,d+t*delta,true));
            }
        }
        if(!Wet)document.FinishRedraw();
    }
}
