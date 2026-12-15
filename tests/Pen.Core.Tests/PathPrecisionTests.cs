using Pen.Core;

public class PathPrecisionTests
{
    [Fact]
    public void ED1EllipseChordsAndClosedSelfJoin()
    {
        var a=new InkPoint(500,500,3);
        var shape=PathEdit.Shape(ShapeKind.Ellipse,a,new(600,600,3),true,true);
        for(int i=1;i<shape.Length;i++)
            Assert.InRange(shape[i-1].Lerp(shape[i],.5).Distance(a),99.97,100.001);
        var s=new InkStroke(0,1,[a,new(505,505,4)]);
        var loop=PathEdit.Connect(s,false,s,true);
        Assert.Equal(loop.Points[0],loop.Points[^1]);
    }

    [Fact]
    public void ED3PressureAndSimplification()
    {
        var pts=Enumerable.Range(0,401).Select(i=>new InkPoint(i,40+20*Math.Sin(i*.03),4,Pressure:.5+.4*Math.Sin(i*.04))).ToArray();
        var fit=PathEdit.Fit(pts,.6);
        var line=PathEdit.Curve(new(0,.7,pts),fit);
        Assert.True(fit.Length<pts.Length/2);
        foreach(var p in pts)
        {
            var (distance,i,t)=PathEdit.Nearest(line,p);
            Assert.True(distance<=.61);
            var sample=line.Points[i].Lerp(line.Points[i+1],t);
            Assert.InRange(Math.Abs(sample.Pressure-p.Pressure),0,.05);
        }
        var original=new InkStroke(0,.7,pts);
        Assert.All(line.Points,p=>Assert.InRange(PathEdit.Nearest(original,p).Distance,0,.61));
    }

    [Fact]
    public void ED5LocalEditKeepsDabsOutsideNeighbors()
    {
        var pts=Enumerable.Range(0,101).Select(i=>new InkPoint(i,20,3,Dx:.2*Math.Sin(i),Pressure:i/100d)).ToArray();
        var anchors=Enumerable.Range(0,6).Select(i=>new Knot(pts[i*20])).ToArray();
        var s=new InkStroke(0,1,pts,Anchors:anchors);
        var next=anchors.ToArray();next[2]=new(pts[40] with{Y=30});
        var moved=PathEdit.EditKnot(s,anchors,next,2);
        Assert.Equal(pts[..21],moved.Points[..21]);
        Assert.Equal(pts[60..],moved.Points[^41..]);
        Assert.Equal(20,pts[40].Y);
        Assert.Contains(next[2].P,moved.Points);
        var joined=PathEdit.Connect(s,true,new(0,1,[new(0,30,3,Pressure:1),new(10,31,3)]),true);
        for(int j=0;j<=10;j++)Assert.Equal(j/10d,joined.Points[100+j].Pressure,6);
    }
}
