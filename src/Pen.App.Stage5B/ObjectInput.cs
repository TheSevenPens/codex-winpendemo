using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using Pen.Core;
using Pen.Interaction;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    private (InkPoint Center,InkPoint Corner,InkPoint Rotation) Frame()
    {
        var points=Selected.SelectMany(l=>l.Points).ToArray();
        double x=points.Min(p=>p.X),y=points.Min(p=>p.Y),r=points.Max(p=>p.X),b=points.Max(p=>p.Y);
        return(new((x+r)/2,(y+b)/2,1),new(r+Reach,b+Reach,1),new((x+r)/2,y-Reach*3,1));
    }
    private Mapping ObjectMatrix(InkPoint p)
    {
        if(operation=="move")return new(1,0,0,1,p.X-gesture[0].X,p.Y-gesture[0].Y);
        var c=Frame().Center;var a=gesture[0];
        double scale=operation=="scale"?Math.Clamp(c.Distance(p)/Math.Max(.01,c.Distance(a)),.01,100):1;
        double angle=operation=="rotate"?Math.Atan2(p.Y-c.Y,p.X-c.X)-Math.Atan2(a.Y-c.Y,a.X-c.X):0;
        double u=scale*Math.Cos(angle),v=scale*Math.Sin(angle);
        return new(u,v,-v,u,c.X-u*c.X+v*c.Y,c.Y-v*c.X-u*c.Y);
    }

    private void ObjectInput(InkPoint p,Phase phase)
    {
        if(phase==Phase.Cancel){regionDown=false;gesture.Clear();operation="";board.InvalidateVisual();return;}
        if(phase is not (Phase.Down or Phase.Move or Phase.Up))return;
        if(regionTool=="shapeTool")
        {
            bool shift=modifiers.HasFlag(KeyModifiers.Shift),center=modifiers.HasFlag(KeyModifiers.Alt);
            if(figure==ShapeKind.Polyline)
            {
                if(phase==Phase.Down)gesture.Add(gesture.Count==0?p:PathEdit.Shape(figure,gesture[^1],p,shift,false)[1]);
            }
            else if(phase==Phase.Down){regionDown=true;gesture.Clear();shapeOrigin=p;gesture.Add(p);}
            else if(regionDown && gesture.Count>0)
            {
                gesture.Clear();gesture.AddRange(PathEdit.Shape(figure,shapeOrigin,p,shift,center));
                if(phase==Phase.Up)FinishLine();
            }
            board.InvalidateVisual();return;
        }
        if(!Doc.Current.Vector || !Doc.CanEditPixels || Doc.PaintingMask){notice.Text="Select an unlocked vector layer.";return;}
        if(phase==Phase.Down)
        {
            operation="";gesture.Clear();gesture.Add(p);regionDown=true;
            var hit=Lines.Reverse().MinBy(s=>PathEdit.Nearest(s,p).Distance);
            if(hit!=null && PathEdit.Nearest(hit,p).Distance>Reach)hit=null;
            if(regionTool=="object")
            {
                if(Selected.Length>0)
                {
                    var frame=Frame();
                    if(p.Distance(frame.Corner)<=Reach)operation="scale";
                    if(p.Distance(frame.Rotation)<=Reach)operation="rotate";
                }
                if(operation=="")
                {
                    if(!modifiers.HasFlag(KeyModifiers.Shift) && (hit==null || !picked.Contains(hit)))picked.Clear();
                    if(hit==null)operation="marquee";
                    else {picked.Add(hit);operation="move";}
                }
            }
            else if(regionTool=="connect" || pointAction==4)
            {
                if(regionTool=="connect")ends.Clear();
                PickEnd(p);operation="join";
            }
            else PointDown(p,hit);
            board.InvalidateVisual();return;
        }
        if(!regionDown || gesture.Count==0)return;
        if(gesture.Count>1 && !(operation=="marquee" && lasso))gesture.RemoveAt(gesture.Count-1);
        gesture.Add(p);board.InvalidateVisual();
        if(phase!=Phase.Up)return;
        regionDown=false;
        if(operation=="join" && regionTool=="connect"){PickEnd(p);JoinEnds();}
        else if(operation=="marquee")
        {
            var poly=Marquee();
            foreach(var s in Lines)if(s.Points.Any(q=>Inside(poly,q)))picked.Add(s);
        }
        else if(operation is "move" or "rotate" or "scale" && Selected.Length>0 && gesture[0].Distance(p)>.01)
        {
            var m=ObjectMatrix(p);ChangeLines(s=>s.Map(m,scaleWidth));
        }
        else if(operation is "anchor" or "in" or "out" or "width")CommitPoint(DragPoint(p));
        operation="";gesture.Clear();RefreshObjects();
    }
    private InkPoint[] Marquee()=>lasso?gesture.ToArray():PathEdit.Shape(ShapeKind.Rectangle,gesture[0],gesture[^1],false,false);
    private static bool Inside(InkPoint[] polygon,InkPoint p)
    {
        bool inside=false;var a=polygon[^1];
        foreach(var b in polygon)
        {
            if((a.Y>p.Y)!=(b.Y>p.Y) && p.X<(b.X-a.X)*(p.Y-a.Y)/(b.Y-a.Y)+a.X)inside=!inside;
            a=b;
        }
        return inside;
    }

    private void PickEnd(InkPoint p)
    {
        if(Lines.Length==0)return;
        var nearest=Lines.SelectMany(s=>new[]{(Stroke:s,Start:true),(Stroke:s,Start:false)})
            .MinBy(e=>p.Distance(e.Start?e.Stroke.Points[0]:e.Stroke.Points[^1]));
        if(p.Distance(nearest.Start?nearest.Stroke.Points[0]:nearest.Stroke.Points[^1])>Reach*2)return;
        if(ends.Contains(nearest))ends.Remove(nearest);
        else {if(ends.Count==2)ends.Clear();ends.Add(nearest);}
    }
    private void PointDown(InkPoint p,InkStroke? hit)
    {
        if(activeLine!=null && knot>=0 && knot<handles.Length)
        {
            var k=handles[knot];
            if(double.Hypot(k.InX,k.InY)>0 && p.Distance(k.P with{X=k.P.X+k.InX,Y=k.P.Y+k.InY})<Reach){operation="in";return;}
            if(double.Hypot(k.OutX,k.OutY)>0 && p.Distance(k.P with{X=k.P.X+k.OutX,Y=k.P.Y+k.OutY})<Reach){operation="out";return;}
        }
        if(hit==null)return;
        bool first=activeLine!=hit;activeLine=hit;
        handles=hit.Anchors??PathEdit.Fit(hit.Points,.5);
        knot=Enumerable.Range(0,handles.Length).MinBy(i=>p.Distance(handles[i].P));
        var a=handles[knot];
        if(p.Distance(a.P)>Reach)
        {
            if(first || pointAction!=0 || handles.Length<2)return;
            var nearest=PathEdit.Nearest(hit,p);
            var q=hit.Points[nearest.Index].Lerp(hit.Points[Math.Min(nearest.Index+1,hit.Points.Length-1)],nearest.T);
            knot=Enumerable.Range(1,handles.Length-1).MinBy(i=>InkGeometry.Distance(q,handles[i-1].P,handles[i].P));
            var next=handles.ToList();next.Insert(knot,new(q));
            CommitPoint(next.ToArray(),true);return;
        }
        if(pointAction==1 && handles.Length>2)
        {
            var next=handles.Where((_,i)=>i!=knot).ToArray();CommitPoint(next);knot=Math.Min(knot,next.Length-1);return;
        }
        if(pointAction==2)
        {
            var prior=handles[Math.Max(0,knot-1)].P;var after=handles[Math.Min(handles.Length-1,knot+1)].P;
            double x=(after.X-prior.X)/5,y=(after.Y-prior.Y)/5;
            var next=handles.ToArray();next[knot]=a.Corner?new(a.P,-x,-y,x,y,false):new(a.P);
            CommitPoint(next);return;
        }
        operation=pointAction==3?"width":"anchor";
    }
    private Knot[] DragPoint(InkPoint p)
    {
        var next=handles.ToArray();var k=next[knot];double dx=p.X-gesture[0].X,dy=p.Y-gesture[0].Y;
        next[knot]=operation switch{
            "in"=>k with{InX=k.InX+dx,InY=k.InY+dy,OutX=k.Corner?k.OutX:-k.InX-dx,OutY=k.Corner?k.OutY:-k.InY-dy},
            "out"=>k with{OutX=k.OutX+dx,OutY=k.OutY+dy,InX=k.Corner?k.InX:-k.OutX-dx,InY=k.Corner?k.InY:-k.OutY-dy},
            "width"=>k with{P=k.P with{Size=Math.Clamp(k.P.Size-dy,1,1024)}},
            _=>k with{P=k.P with{X=k.P.X+dx,Y=k.P.Y+dy}}
        };
        return next;
    }
    private void CommitPoint(Knot[] next,bool exact=false)
    {
        if(activeLine==null)return;
        int index=knot;
        var replacement=exact?activeLine with{Anchors=next}:PathEdit.EditKnot(activeLine,handles,next,knot);
        Edit(()=>Doc.ReplaceLines(Lines.Select(s=>s==activeLine?replacement:s).ToArray()));
        activeLine=replacement;handles=next;knot=index;
    }

    private void RenderObjects(DrawingContext dc,Func<double,double,Point> project)
    {
        if(!ObjectTool)return;
        var pen=new Avalonia.Media.Pen(Brushes.DodgerBlue,1.5);
        Point Pt(InkPoint p)=>project(p.X,p.Y);
        void PathOf(IEnumerable<InkPoint> data)
        {
            Point? prev=null;
            foreach(var p in data){var q=Pt(p);if(prev is {} a)dc.DrawLine(pen,a,q);prev=q;}
        }
        void Dot(InkPoint p)=>dc.DrawEllipse(Brushes.White,pen,Pt(p),4,4);
        if(operation=="marquee" && gesture.Count>1)PathOf(Marquee());
        else if(regionTool=="shapeTool" || regionTool=="connect")PathOf(gesture);
        if(Selected.Length>0)
        {
            var frame=Frame();Dot(frame.Corner);Dot(frame.Rotation);
            var opposite=frame.Corner with{X=2*frame.Center.X-frame.Corner.X,Y=2*frame.Center.Y-frame.Corner.Y};
            PathOf(PathEdit.Shape(ShapeKind.Rectangle,opposite,frame.Corner,false,false));
            bool moving=gesture.Count>1 && operation is "move" or "rotate" or "scale";
            var m=moving?ObjectMatrix(gesture[^1]):default;
            foreach(var line in Selected)PathOf(moving?line.Map(m,false).Points:line.Points);
        }
        if(activeLine!=null)
        {
            var knots=gesture.Count>1 && operation is "anchor" or "width" or "in" or "out"?DragPoint(gesture[^1]):handles;
            PathOf(knots==handles?activeLine.Points:PathEdit.EditKnot(activeLine,handles,knots,knot).Points);
            foreach(var k in knots)
            {
                var v=Pt(k.P);
                dc.DrawRectangle(Brushes.White,pen,new Rect(v.X-3,v.Y-3,6,6));
                if(!k.Corner)
                {
                    var left=k.P with{X=k.P.X+k.InX,Y=k.P.Y+k.InY};var right=k.P with{X=k.P.X+k.OutX,Y=k.P.Y+k.OutY};
                    dc.DrawLine(pen,Pt(left),Pt(right));Dot(left);Dot(right);
                }
            }
        }
        foreach(var e in ends)Dot(e.Start?e.Stroke.Points[0]:e.Stroke.Points[^1]);
    }
}

internal sealed partial class Board
{
    public Action<DrawingContext,Func<double,double,Point>>? DrawObjects;
    private void DrawObjectOverlay(DrawingContext dc)=>DrawObjects?.Invoke(dc,Project);
}
