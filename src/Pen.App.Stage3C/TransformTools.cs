using Avalonia.Controls;
using Pen.Core;
using Pen.Controls;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    private Document.Floating? floating;
    private bool proportional=true,snap;
    private PixelTransform initial;
    private int handle;
    private (double X,double Y) grab;
    private readonly TextBlock warning=new(){TextWrapping=Avalonia.Media.TextWrapping.Wrap};
    private NumericSetting tx=null!,ty=null!,scaleX=null!,scaleY=null!,rotation=null!;

    private void TransformOptions()
    {
        var t=overlay.Transform;
        tx=Field("X offset",-12000,12000,t.X,v=>Exact(overlay.Transform with {X=v}));
        ty=Field("Y offset",-12000,12000,t.Y,v=>Exact(overlay.Transform with {Y=v}));
        scaleX=Field("Width %",1,800,t.ScaleX*100,v=>Exact(overlay.Transform with {
            ScaleX=v/100,ScaleY=proportional?v/100:overlay.Transform.ScaleY}));
        scaleY=Field("Height %",1,800,t.ScaleY*100,v=>Exact(overlay.Transform with {
            ScaleY=v/100,ScaleX=proportional?v/100:overlay.Transform.ScaleX}));
        rotation=Field("Angle °",-180,180,t.Angle,v=>Exact(overlay.Transform with {Angle=v}));
        Switch("Keep proportions",proportional,v=>proportional=v);
        Switch("Snap to 15°",snap,v=>snap=v);
        var filter=new CompactSelector<Sampling>("Filter",Enum.GetValues<Sampling>(),t.Filter,labelWidth:58);
        filter.Changed+=v=>Exact(overlay.Transform with {Filter=v});
        regionPanel.Children.Add(filter);
        var flips=Row();
        flips.Children.Add(ButtonFor("Flip H","Flip horizontally",()=>Exact(overlay.Transform with {FlipX=!overlay.Transform.FlipX})));
        flips.Children.Add(ButtonFor("Flip V","Flip vertically",()=>Exact(overlay.Transform with {FlipY=!overlay.Transform.FlipY})));
        flips.Children.Add(ButtonFor("90°","Turn clockwise",()=>Exact(overlay.Transform with {Angle=WrapAngle(overlay.Transform.Angle+90)})));
        regionPanel.Children.Add(flips);
        var actions=Row();
        actions.Children.Add(ButtonFor("Apply","Apply transform (Enter)",ApplyTransform));
        actions.Children.Add(ButtonFor("Cancel","Cancel transform (Escape)",LeaveRegion));
        regionPanel.Children.Add(actions);regionPanel.Children.Add(warning);
        UpdateTransform();
    }
    private static double WrapAngle(double degrees)=>((degrees+540)%360)-180;

    private void UpdateTransform()
    {
        if(floating==null)return;
        var t=overlay.Transform;
        warning.Text=$"{t.Method} · {t.Angle:0.#}°";
        if(floating.Outside(t))
        {
            if(regionDown)warning.Text+=" · Apply may clip pixels.";
            else if(floating.ClippedFraction(t) is >0 and var fraction)
                warning.Text+=$" · Apply will clip {fraction:P1} outside the canvas.";
        }
        if(!regionDown)
        {
            tx.Value=t.X;ty.Value=t.Y;scaleX.Value=t.ScaleX*100;scaleY.Value=t.ScaleY*100;rotation.Value=t.Angle;
        }
        overlay.InvalidateVisual();
    }

    private void Exact(PixelTransform t)
    {
        if(floating==null)return;
        overlay.Transform=t;overlay.Dragging=false;regionDown=false;
        floating.Preview(t,Flush);UpdateTransform();
    }

    private void ApplyTransform()
    {
        if(floating==null)return;
        var item=floating;floating=null;
        bool applied=item.Apply(overlay.Transform);
        if(!applied)item.Cancel();
        LeaveRegion();RebuildLayers();Flush();
        if(!applied)notice.Text="Layer changed. Transform canceled.";
    }

    private void TransformInput((double X,double Y) p,Phase phase)
    {
        if(floating==null)return;
        var b=floating.Bounds;
        if(phase==Phase.Down)
        {
            initial=overlay.Transform;grab=p;
            handle=Array.FindIndex(overlay.Handles(),q=>double.Hypot(q.X-p.X,q.Y-p.Y)*board.View.Zoom/board.Scale<=12);
            var at=initial.Matrix(b).Inverse().Map(p.X,p.Y);
            if(handle<0 && (at.X<b.Left || at.X>b.Right || at.Y<b.Top || at.Y>b.Bottom))return;
            regionDown=overlay.Dragging=true;
            floating.Preview(null,Flush);overlay.InvalidateVisual();
            return;
        }
        if(!regionDown)return;
        if(phase==Phase.Cancel){Exact(initial);return;}
        if(phase is not (Phase.Move or Phase.Up))return;
        double x=Math.Round(b.X)+initial.X,y=Math.Round(b.Y)+initial.Y;
        var t=initial;
        if(handle<0)t=t with {X=Math.Round(t.X+p.X-grab.X),Y=Math.Round(t.Y+p.Y-grab.Y)};
        else if(handle==4)
            t=t with {Angle=WrapAngle(t.Angle+180/Math.PI*(Math.Atan2(p.Y-y,p.X-x)-Math.Atan2(grab.Y-y,grab.X-x)))};
        else
        {
            var (s,c)=Math.SinCos(initial.Angle*Math.PI/180);
            double Factor(double a,double divisor)=>Math.Abs(divisor)<.001?1:Math.Abs(a/divisor);
            double fx=Factor((p.X-x)*c+(p.Y-y)*s,(grab.X-x)*c+(grab.Y-y)*s);
            double fy=Factor((p.Y-y)*c-(p.X-x)*s,(grab.Y-y)*c-(grab.X-x)*s);
            if(proportional || modifiers.HasFlag(Avalonia.Input.KeyModifiers.Shift))
                fx=fy=Factor(double.Hypot(p.X-x,p.Y-y),double.Hypot(grab.X-x,grab.Y-y));
            t=t with {ScaleX=Math.Clamp(t.ScaleX*fx,.01,8),ScaleY=Math.Clamp(t.ScaleY*fy,.01,8)};
        }
        if(handle==4 && (snap || modifiers.HasFlag(Avalonia.Input.KeyModifiers.Shift)))
            t=t with {Angle=15*Math.Round(t.Angle/15)};
        if(handle is 5 or 7)t=t with {ScaleX=initial.ScaleX};
        if(handle is 6 or 8)t=t with {ScaleY=initial.ScaleY};
        overlay.Transform=t;
        if(phase==Phase.Up)Exact(t);else UpdateTransform();
    }
}
