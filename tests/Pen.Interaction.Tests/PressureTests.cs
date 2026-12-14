using Pen.Interaction;
using Pen.Core;

public class PressureTests
{
    [Fact]
    public void Q1()
    {
        var s=new Settings { Low=.1,High=.8 };
        Assert.Equal(.5,s.Curve(.45),8);
        foreach(int b in new[]{-1,0,1})
        {
            s.Bend=b;
            Assert.Equal(0,s.Curve(.05)); Assert.Equal(1,s.Curve(.85));
            for(int i=1;i<=100;i++) Assert.True(s.Curve(i/100d)>=s.Curve((i-1)/100d));
            if(b!=0) Assert.Equal(b,Math.Sign(s.Curve(.45)-.5));
        }
    }

    [Fact]
    public void Q2_Q3()
    {
        var s=new Settings();
        var last=new Sample();
        var wobble=0d;
        var pressure=0d;
        for(int i=0;i<100;i++)
        {
            var p=new Sample { Pressure=i%2*.05,Y=i%2 };
            Assert.Equal(p,new Settings().Smooth(last,p));
            s.Pressure=s.Position=.85;
            var filtered=s.Smooth(last,p);
            pressure+=Math.Abs(last.Pressure-filtered.Pressure);
            wobble+=Math.Abs(last.Y-filtered.Y)+Math.Abs(last.Pressure-filtered.Pressure);
            last=filtered;
        }
        Assert.True(wobble<50 && pressure<2.5);
    }

    private static Sample P(int x,int y,Phase phase=Phase.Move,double pressure=1) =>
        new(x,y,pressure,0,0,0,false,0,phase);

    [Fact]
    public void Q4_Q5()
    {
        var thin=new Painter(new(200,100));
        thin.Current.Minimum=6;
        thin.Feed(P(50,50,Phase.Down,.01));thin.Feed(P(50,50,Phase.Up));
        Assert.True(thin.Document.Composite(50,52,false)>0);
        foreach(int size in new[]{32,200,300})
        {
            var painter=new Painter(new(1300,500));
            var s=painter.Current;
            s.Size=size; s.Taper=150; s.EndTaper=true; s.Position=.85; s.Minimum=2;
            painter.Feed(P(50,200,Phase.Down));painter.Feed(P(1200,200));
            painter.Feed(P(1290,200,Phase.Up));
            var d=painter.Document;
            Assert.True(d.RedrawnTiles>0 && d.RedrawnTiles<d.TouchedTiles);
            for(int x=50;x<=1200;x++) Assert.True(d.Composite(x,200,false)>>24>0,$"gap at {x}, size {size}");
            Assert.True(d.Composite(600,210,false)>0);
            int Width(int x)=>Enumerable.Range(0,500).Count(y=>d.Composite(x,y,false)>>24>0);
            Assert.True(Width(50)<Width(600) && Width(1200)<Width(600));
        }
        uint[] Render(bool full)
        {
            var p=new Painter(new(1000,400)) { FullRedraw=full };
            p.Current.Size=85;p.Current.Taper=120;p.Current.EndTaper=true;
            p.Feed(P(10,80,Phase.Down));p.Feed(P(950,250));p.Feed(P(800,300));p.Feed(P(880,170));p.Feed(P(890,150,Phase.Up));
            return p.Document.Current.Pixels;
        }
        Assert.True(Render(false).AsSpan().SequenceEqual(Render(true)));
    }

    [Fact]
    public void Q6_T5()
    {
        var p=new Painter(new(300,100));
        p.Current.Size=32;p.Current.Low=.1;p.Current.High=.8;p.Current.Minimum=0;
        p.Tool=Tool.Eraser;p.Current.Bend=.8;p.Tool=Tool.Round;
        foreach(var (x,pressure,width) in new[]{(50,.05,0),(150,.45,16),(250,.8,32)})
        {
            p.Feed(P(x,50,Phase.Down,pressure));p.Feed(P(x,50,Phase.Up));
            Assert.Equal(width,Enumerable.Range(0,100).Count(y=>p.Document.Composite(x,y,false)>>24>=128));
        }
        p.HoldEraser("E",true);p.HoldEraser("pen",true);p.HoldEraser("E",false);
        Assert.Equal(Tool.Eraser,p.Effective);
        p.HoldEraser("pen",false);Assert.Equal(Tool.Round,p.Effective);
        p.Feed(P(150,50,Phase.Down) with {Eraser=true}); p.Feed(P(150,50,Phase.Up));
        Assert.Equal(Tool.Round,p.Tool);
        p.Current.Size=3;
        for(int i=0;i<10;i++) p.Current.Resize(true);
        Assert.True(p.Current.Size>=13);
        p.Current.Size=300;p.Current.Resize(true);Assert.Equal(300,p.Current.Size);
    }
}
