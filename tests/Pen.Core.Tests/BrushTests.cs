using Pen.Core;
using System.Numerics;

public class BrushTests
{
    private static Sample P(double x,double pressure=1,long time=0,Phase phase=Phase.Move) =>
        new(x,15,pressure,0,0,0,false,time,phase);

    private static List<(double X,double D)> Trace(Brush brush, IEnumerable<Sample> points)
    {
        var result = new List<(double,double)>();
        var ink = new Ink(new(256,32)) { Brush=brush, Observe=(s,n)=>result.Add((s.X,n.Major)) };
        foreach (var p in points) ink.Feed(p);
        return result;
    }

    [Fact]
    public void B1()
    {
        var one = Trace(new(),[P(10,.5,0,Phase.Down),P(110,.5)]);
        var many = Trace(new(),Enumerable.Range(0,101).Select(i=>P(10+i,.5,i,i==0 ? Phase.Down : Phase.Move)));
        Assert.Equal(one.Count,many.Count);
        Assert.All(one.Zip(many),pair=>Assert.True(Math.Abs(pair.First.X-pair.Second.X)<1e-9));
    }

    [Fact]
    public void B2()
    {
        var dabs = Trace(new(),Enumerable.Range(0,55).Select(i=>P(10+3.7*i,.5,i,i==0 ? Phase.Down : Phase.Move)));
        Assert.True(dabs.Count>50);
        for (int i=1; i<dabs.Count; i++) Assert.Equal(.15*24*.55,dabs[i].X-dabs[i-1].X,9);
    }

    [Fact]
    public void B3()
    {
        var dabs = Trace(new(),[P(10,0,0,Phase.Down),P(210,1)]);
        Assert.True(dabs.Count>50);
        foreach (var dab in dabs) Assert.Equal(24*(.1+.9*(dab.X-10)/200),dab.D,9);
    }

    [Fact]
    public void B7()
    {
        var points = Enumerable.Range(0,105).Select(i=>P(10+Math.Max(0,i-99)*20,1,i,i==0 ? Phase.Down : Phase.Move)).ToArray();
        var all = Trace(new(Placement:Placement.EverySample),points);
        var moved = Trace(new(Placement:Placement.NewPosition),points);
        var spaced = Trace(new(),points);
        Assert.Equal(100,all.Count(d=>d.X==10));
        Assert.Equal(1,moved.Count(d=>d.X==10));
        Assert.Equal(20,moved[1].X-moved[0].X);
        Assert.Equal(1,spaced.Count(d=>d.X==10));
        Assert.All(spaced.Zip(spaced.Skip(1)),p=>Assert.True(p.Second.X-p.First.X<=3.600000001));
    }

    [Theory]
    [InlineData(.5,false)]
    [InlineData(.3,false)]
    [InlineData(.3,true)]
    public void C3_B8(double alpha,bool flow)
    {
        var ink = new Ink(new(60,30)) { Brush=new(Size:10,Spacing:.1,Opacity:alpha,Flow:flow) };
        ink.Feed(P(10,1,0,Phase.Down));
        for (double x=10.5;x<=50;x+=.5) ink.Feed(P(x));
        ink.End(true);
        var actual = ink.Display[30,15].W;
        if (flow) Assert.True(actual>.95);
        else Assert.Equal(alpha,actual,6);
    }

    [Fact]
    public void B9()
    {
        var ink = new Ink(new(60,30)) { Brush=new(BrushKind.Opacity) };
        foreach (double expected in new[]{.2,.36})
        {
            ink.Feed(P(10,.2,0,Phase.Down)); ink.Feed(P(50,.2)); ink.Feed(P(10,.2));
            ink.End(true);
            Assert.Equal(expected,ink.Display[30,15].W,6);
        }
    }

    [Theory]
    [InlineData(100,51)]
    [InlineData(0,1)]
    public void B10(int hz,int expected)
    {
        int count=0;
        var ink = new Ink(new(60,30)) { Brush=new(Opacity:.2,Flow:true,Hertz:hz), Observe=(_,_)=>count++ };
        ink.Feed(P(10,1,0,Phase.Down)); ink.Feed(P(10,1,500000)); ink.End(true);
        Assert.Equal(expected,count);
        if (hz==0) Assert.Equal(.2,ink.Display[10,15].W,6);
        else Assert.True(ink.Display[10,15].W>.99);
    }

    [Fact]
    public void C4()
    {
        var ink = new Ink(new(550,32));
        ink.Feed(P(10,1,0,Phase.Down)); ink.End(true);
        var before = ink.Display.Pixels.ToArray();
        ink.Display.Dirty.Clear();
        ink.Feed(P(511,.75,0,Phase.Down)); ink.Preview();
        var stamp = new Surface(550,32);
        stamp.Dab(511,15,18.6,18.6,0,new(.035f,.075f,.13f,1));
        Assert.Equal(new[]{1,2},ink.Display.Dirty.Order());
        Assert.True(before.Zip(stamp.Pixels,(a,b)=>Surface.Over(b,a)).SequenceEqual(ink.Display.Pixels));
    }
}
