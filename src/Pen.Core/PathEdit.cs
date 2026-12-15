namespace Pen.Core;

public enum ShapeKind {Line,Polyline,Rectangle,Ellipse}
public readonly record struct Knot(InkPoint P,double InX=0,double InY=0,double OutX=0,double OutY=0,bool Corner=true)
{
    public Knot Map(Mapping m,bool scale)=>this with{P=P.Map(m,scale),InX=m.A*InX+m.C*InY,InY=m.B*InX+m.D*InY,OutX=m.A*OutX+m.C*OutY,OutY=m.B*OutX+m.D*OutY};
}

public static class PathEdit
{
    public static InkPoint[] Shape(ShapeKind kind,InkPoint a,InkPoint b,bool constrain,bool center)
    {
        double x=b.X-a.X,y=b.Y-a.Y;
        if(constrain)
        {
            if(kind is ShapeKind.Line or ShapeKind.Polyline)
            {
                double angle=Math.Round(Math.Atan2(y,x)*4/Math.PI)*Math.PI/4,r=double.Hypot(x,y);
                x=r*Math.Cos(angle);y=r*Math.Sin(angle);
            }
            else {double r=Math.Max(Math.Abs(x),Math.Abs(y));x=Math.CopySign(r,x);y=Math.CopySign(r,y);}
        }
        b=a with{X=a.X+x,Y=a.Y+y};
        if(center)a=a with{X=a.X-x,Y=a.Y-y};
        if(kind==ShapeKind.Rectangle)return [a,a with{X=b.X},b,b with{X=a.X},a];
        if(kind!=ShapeKind.Ellipse)return [a,b];
        double rx=(b.X-a.X)/2,ry=(b.Y-a.Y)/2;
        int n=Math.Clamp((int)Math.Ceiling(Math.PI*Math.Sqrt(2*Math.Max(Math.Abs(rx),Math.Abs(ry)))),144,2048);
        return Enumerable.Range(0,n+1).Select(i=>a with{X=a.X+rx*(1+Math.Cos(2*Math.PI*(i%n)/n)),Y=a.Y+ry*(1+Math.Sin(2*Math.PI*(i%n)/n))}).ToArray();
    }

    public static (double Distance,int Index,double T) Nearest(InkStroke s,InkPoint p)
    {
        var pts=s.Points;var best=(p.Distance(pts[0]),0,0d);
        for(int i=0;i<pts.Length-1;i++)
        {
            var t=InkGeometry.Project(p,pts[i],pts[i+1]);
            double d=p.Distance(pts[i].Lerp(pts[i+1],t));
            if(d<best.Item1)best=(d,i,t);
        }
        return best;
    }

    public static Knot[] Fit(InkPoint[] points,double tolerance)
    {
        var keep=new SortedSet<int>{0,points.Length-1};
        var pending=new Stack<(int,int)>();pending.Push((0,points.Length-1));
        while(pending.TryPop(out var range))
        {
            var (start,end)=range;
            double worst=1;int split=-1;
            for(int i=start+1;i<end;i++)
            {
                var a=points[start];var b=points[end];var p=points[i];
                double t=InkGeometry.Project(p,a,b);
                var q=a.Lerp(b,t);
                double err=Math.Max(p.Distance(q)/Math.Max(.001,tolerance),Math.Abs(q.Pressure-p.Pressure)/.05);
                if(err>worst){split=i;worst=err;}
            }
            if(split<0)continue;
            keep.Add(split);pending.Push((start,split));pending.Push((split,end));
        }
        return keep.Select(i=>new Knot(points[i])).ToArray();
    }

    public static InkStroke Curve(InkStroke stroke,Knot[] knots)
    {
        if(knots.Length<1)throw new ArgumentException("No anchors.");
        var points=new List<InkPoint>{knots[0].P};
        for(int i=1;i<knots.Length;i++)
        {
            var a=knots[i-1];var b=knots[i];
            double len=a.P.Distance(b.P)+double.Hypot(a.OutX,a.OutY)+double.Hypot(b.InX,b.InY);
            int n=Math.Clamp((int)Math.Ceiling(len/Math.Clamp(Math.Min(a.P.Size,b.P.Size)*.12,.5,2)),1,65536);
            bool line=a.OutX==0 && a.OutY==0 && b.InX==0 && b.InY==0;
            for(int j=1;j<=n;j++)
            {
                double t=(double)j/n,u=1-t;
                var p=a.P.Lerp(b.P,t);
                if(!line)
                {
                    double F(double x,double y,double outgoing,double incoming)=>u*u*u*x+3*u*u*t*(x+outgoing)+3*u*t*t*(y+incoming)+t*t*t*y;
                    p=p with{X=F(a.P.X,b.P.X,a.OutX,b.InX),Y=F(a.P.Y,b.P.Y,a.OutY,b.InY)};
                }
                points.Add(p);
            }
        }
        return stroke with{Points=points.ToArray(),Anchors=knots};
    }

    // Preserve the actual deposited points outside the two edited spans.
    // Reconstructing an entire path from fitted knots changes spacing and scatter.
    public static InkStroke EditKnot(InkStroke original,Knot[] before,Knot[] after,int index)
    {
        if(before.Length<2 || after.Length==0 || before.Length<after.Length || before.Length-after.Length>1)
            return Curve(original,after);
        bool deleting=before.Length!=after.Length;
        if(!deleting && before[index]==after[index])return original;
        int left=Math.Max(0,index-1),right=Math.Min(before.Length-1,index+1);
        int last=right-(deleting?1:0);
        var pts=original.Points;
        int Find(int which)
        {
            if(which==0)return 0;
            if(which==before.Length-1)return pts.Length-1;
            // At a self-crossing match in stroke order rather than nearest globally.
            int start=0;
            for(int j=1;j<=which;j++)
            {
                int best=start;double min=double.MaxValue;
                for(int i=start;i<pts.Length;i++)
                {
                    double d=pts[i].Distance(before[j].P);
                    if(d<min){min=d;best=i;}
                    if(min<1e-9)break;
                }
                start=best;
            }
            return start;
        }
        int l=Find(left),r=Find(right);
        var patch=Curve(original,after[left..(last+1)]);
        return original with{Anchors=after,Points=[..pts.Take(l),..patch.Points,..pts.Skip(r+1)]};
    }

    public static InkStroke Connect(InkStroke a,bool startA,InkStroke b,bool startB)
    {
        #if FAULTS
        if(Faults.Has("wrong-ends"))startA=!startA;
#endif
        var first=startA?a.Points.Reverse().ToArray():a.Points;
        var last=startB?b.Points:b.Points.Reverse().ToArray();
        bool loop=ReferenceEquals(a,b);
        var end=loop?first[0]:last[0];
        int n=Math.Clamp((int)Math.Ceiling(first[^1].Distance(end)),1,65536);
        var join=Enumerable.Range(1,n-1).Select(i=>first[^1].Lerp(end,(double)i/n));
        return a with{Points=[..first,..join,..(loop?[end]:last)],TrimStart=false,TrimEnd=false,Anchors=null};
    }
}
