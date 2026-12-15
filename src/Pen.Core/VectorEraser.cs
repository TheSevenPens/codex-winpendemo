namespace Pen.Core;

public static class InkGeometry
{
    public static double Project(InkPoint p,InkPoint a,InkPoint b)
    {
        double x=b.X-a.X,y=b.Y-a.Y;
        return Math.Clamp(((p.X-a.X)*x+(p.Y-a.Y)*y)/Math.Max(1e-24,x*x+y*y),0,1);
    }
    public static double Distance(InkPoint p,InkPoint a,InkPoint b)=>p.Distance(a.Lerp(b,Project(p,a,b)));

    public static bool Cross(InkPoint a,InkPoint b,InkPoint c,InkPoint d,out double t)
    {
        double x=b.X-a.X,y=b.Y-a.Y,u=d.X-c.X,v=d.Y-c.Y,den=x*v-y*u;
        t=0;
        if(Math.Abs(den)<1e-12)return false;
        t=((c.X-a.X)*v-(c.Y-a.Y)*u)/den;
        double s=((c.X-a.X)*y-(c.Y-a.Y)*x)/den;
        return t>=0 && t<=1 && s>=0 && s<=1;
    }

    // Intersect a line segment with the swept disk: a rectangle and two round caps.
    public static bool Contact(InkPoint a,InkPoint b,InkPoint c,InkPoint d,double radius,out double start,out double end)
    {
        double lo=2,hi=-1,dx=b.X-a.X,dy=b.Y-a.Y,u=d.X-c.X,v=d.Y-c.Y,len=c.Distance(d);
        void Cap(InkPoint p)
        {
            double k=dx*dx+dy*dy;
            if(k<1e-20){if(p.Distance(a)<=radius){lo=0;hi=1;}return;}
            double t=((p.X-a.X)*dx+(p.Y-a.Y)*dy)/k;
            double h=radius*radius-Math.Pow((p.X-a.X)*dy-(p.Y-a.Y)*dx,2)/k;
            if(h<0)return;
            double r=Math.Sqrt(h/k);
            if(t+r>=0 && t-r<=1){lo=Math.Min(lo,t-r);hi=Math.Max(hi,t+r);}
        }
        Cap(c);
        if(len>0)
        {
            Cap(d);
            double left=0,right=1;
            void Bound(double a0,double slope,double min,double max)
            {
                if(Math.Abs(slope)<1e-15){if(a0<min || a0>max)left=2;return;}
                double p=(min-a0)/slope,q=(max-a0)/slope;
                left=Math.Max(left,Math.Min(p,q));right=Math.Min(right,Math.Max(p,q));
            }
            Bound((a.X-c.X)*u+(a.Y-c.Y)*v,dx*u+dy*v,0,len*len);
            Bound((a.X-c.X)*v-(a.Y-c.Y)*u,dx*v-dy*u,-radius*len,radius*len);
            if(left<=right){lo=Math.Min(lo,left);hi=Math.Max(hi,right);}
        }
        start=Math.Max(0,lo);end=Math.Min(1,hi);return start<=end;
    }
}

public sealed partial class Document
{
    public bool EraseLines(IReadOnlyList<InkPoint> path,EraseMode mode,EraseScope scope)
    {
        if(Current.Strokes is not {} lines || path.Count==0 || !Editable(Current) || PaintingMask)return false;
        var result=new List<InkStroke>();
        var damage=new List<InkStroke>();
        var refs=layers.Where(l=>l.Vector && l.IsVisible && (l==Current || scope==EraseScope.All || scope==EraseScope.References && l.Reference))
            .SelectMany(l=>l.Strokes!).ToArray();
        bool changed=false;
        double lft=path.Min(p=>p.X-p.Size/2),rgt=path.Max(p=>p.X+p.Size/2),top=path.Min(p=>p.Y-p.Size/2),bot=path.Max(p=>p.Y+p.Size/2);
        foreach(var s in lines)
        {
            var pts=s.Points;
            int n=pts.Length-1;
            var hits=new List<(double A,double B)>();
            for(int i=0;i<Math.Max(1,n);i++)
            {
                var a=pts[i];var b=pts[Math.Min(n,i+1)];
                if(Math.Max(a.X,b.X)<lft || Math.Min(a.X,b.X)>rgt || Math.Max(a.Y,b.Y)<top || Math.Min(a.Y,b.Y)>bot)continue;
                for(int j=0;j<Math.Max(1,path.Count-1);j++)
                {
                    var c=path[j];var d=path[Math.Min(path.Count-1,j+1)];
                    if(!InkGeometry.Contact(a,b,c,d,(c.Size+d.Size)/4,out double x,out double y))continue;
                    hits.Add((i+x,i+y));
                    if(mode==EraseMode.WholeLine)break;
                }
                if(mode==EraseMode.WholeLine && hits.Count>0)break;
            }
            if(hits.Count==0){result.Add(s);continue;}
            changed=true;
            #if FAULTS
            if(Faults.Has("whole-vector"))continue;
#endif
            if(mode==EraseMode.WholeLine || n==0){damage.Add(s);continue;}
            var closed=pts[0].Distance(pts[n])<1e-7;
            if(mode==EraseMode.Intersection)
            {
                var stops=new SortedSet<double>{0,n};
                foreach(var other in refs)
                for(int i=0;i<n;i++)for(int j=0;j+1<other.Points.Length;j++)
                {
                    if(ReferenceEquals(s,other) && (Math.Abs(i-j)<=1 || closed && Math.Abs(i-j)==n-1))continue;
                    var c=other.Points[j];var d=other.Points[j+1];
                    if(InkGeometry.Cross(pts[i],pts[i+1],c,d,out var t))stops.Add(i+t);
                }
                var cuts=stops.ToArray();
                var spans=cuts.Zip(cuts.Skip(1),(a,b)=>(A:a,B:b)).Where(span=>hits.Any(h=>h.B>=span.A && h.A<=span.B)).ToList();
                if(closed && spans.Any(h=>h.A==0 || h.B==n))
                {spans.Add((0,cuts[1]));spans.Add((cuts[^2],n));}
                hits=spans;
            }
            var keep=new List<(double A,double B)>();
            double cursor=0;
            foreach(var hit in hits.OrderBy(h=>h.A))
            {
                if(hit.A>cursor+1e-8)keep.Add((cursor,hit.A));
                cursor=Math.Max(cursor,hit.B);
            }
            if(cursor<n-1e-8)keep.Add((cursor,n));
            InkPoint At(double t)=>t>=n?pts[n]:pts[(int)t].Lerp(pts[(int)t+1],t-(int)t);
            InkPoint[] Slice(double a,double b)=>[At(a),..pts.Skip((int)a+1).Take((int)Math.Ceiling(b)-(int)a-1),At(b)];
            // Cover the removed dabs and both new caps. A retained section can
            // extend across a large canvas and must not be repainted in full.
            double from=0;
            foreach(var (a,b) in keep)
            {
                if(a>from)damage.Add(s with{Points=Slice(from,a)});
                from=b;
            }
            if(from<n)damage.Add(s with{Points=Slice(from,n)});
            if(closed && keep.Count>=2 && keep[0].A==0 && keep[^1].B==n)
            {
                result.Add(s with{Anchors=null,Points=[..Slice(keep[^1].A,n),..Slice(0,keep[0].B).Skip(1)],TrimStart=true,TrimEnd=true});
                keep.RemoveAt(keep.Count-1);keep.RemoveAt(0);
            }
            foreach(var (a,b) in keep)result.Add(s with{Anchors=null,Points=Slice(a,b),TrimStart=a>0 || s.TrimStart,TrimEnd=b<n || s.TrimEnd});
        }
        if(changed)ReplaceLines(result.ToArray(),null,LineTiles(damage));
        return changed;
    }
}
