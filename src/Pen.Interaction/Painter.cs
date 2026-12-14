using Pen.Core;

namespace Pen.Interaction;

public enum Tool { Round,Eraser }
public sealed class Settings
{
    public double Size=16,Opacity=1;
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
    private Sample previous;
    private double gap;

    public void Feed(Sample p)
    {
        if(p.Phase==Phase.Cancel) { document.Cancel();return; }
        if(p.Phase==Phase.Up) { document.Commit();return; }
        if(p.Phase==Phase.Down)
        {
            var tool=p.Eraser ? Tool.Eraser : Tool;
            active=Options[tool];
            if(!document.Begin(Color,active.Opacity,tool==Tool.Eraser))
            {
                Message=document.Current.Visible ? "Layer locked" : "Layer hidden";
                return;
            }
            Message="";
            Stamp(p);
            previous=p;
        }
        else if(p.Phase==Phase.Move && document.Active)
        {
            double dx=p.X-previous.X,dy=p.Y-previous.Y,length=double.Hypot(dx,dy);
            double distance=0;
            while(distance+gap<=length)
            {
                distance+=gap;
                double t=distance/length;
                Stamp(p with { X=previous.X+t*dx,Y=previous.Y+t*dy,Pressure=previous.Pressure+(p.Pressure-previous.Pressure)*t });
            }
            gap-=length-distance;
            previous=p;
        }
    }

    private void Stamp(Sample p)
    {
        double size=active.Size*p.Pressure;
        gap=Math.Max(.5,size*.12);
        document.Dab(p.X,p.Y,size);
    }
}
