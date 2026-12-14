using Pen.Core;
using Pen.Interaction;

public class ToolTests
{
    [Fact]
    public void K1_K2_K3_K7_K9()
    {
        var p=new Palette();
        for(uint x=0;x<5832;x++)
        {
            uint rgb=x%18*15 | (x/18%18*15)<<8 | (x/324*15)<<16;
            p.RGB=rgb;Assert.Equal(rgb,p.RGB);
        }
        Assert.True(p.Parse("#0f0"));p.RGB=0x808080;
        Assert.Equal(120,p.Hue);
        Assert.True(p.Parse("#123456"));Assert.False(p.Parse("#12345"));
        Assert.Equal("#123456",p.Hex);
        p.Swap();p.Swap();Assert.Equal("#123456",p.Hex);
        p.Parse("#ff0");Assert.Equal(.968,p.Lightness(),3);
        p.Parse("#00f");Assert.Equal(.452,p.Lightness(),3);
    }

    [Fact]
    public void K4_K5_K6_K8_T3()
    {
        var p=new Palette();
        p.Wheel(0,-1,true);Assert.Equal(60,p.Hue);
        p.Wheel(0,1,true);Assert.Equal(240,p.Hue);
        p.Wheel(1,0,false);Assert.Equal("#0000FF",p.Hex);
        p.Favorite(0);p.Wheel(-.5,-1,false);Assert.Equal("#FFFFFF",p.Hex);
        p.Wheel(-.5,1,false);Assert.Equal("#000000",p.Hex);
        p.Exchange(0,1);p.Restore(p.Save());p.Favorite(1);
        var painter=new Painter(new(100,100)) {Color=p.RGB};
        painter.Feed(new Sample { X=50,Y=50,Pressure=1,Phase=Phase.Down });
        painter.Feed(new Sample { Phase=Phase.Up });
        painter.Color=0;painter.Pick(50,50);
        Assert.Equal(0xff0000u,painter.Color);Assert.Equal(1,painter.Document.Count);
        p.Restore("invalid");Assert.All(p.Slots,v=>Assert.Null(v));
    }

    [Fact]
    public void T1()
    {
        foreach(bool enabled in new[]{false,true})
        {
            var p=new Painter(new(100,100)) { Tool=Tool.Airbrush };
            p.Current.Spray=enabled;
            p.Feed(new Sample {X=50,Y=50,Pressure=1,Phase=Phase.Down});
            for(int i=0;i<6;i++) p.Tick(.016);
            var a=p.Document.Composite(50,50,false)>>24;
            for(int i=6;i<38;i++) p.Tick(.016);
            var b=p.Document.Composite(50,50,false)>>24;
            Assert.True(enabled ? b>2*a : b==a);
        }
    }

    [Fact]
    public void T2_V8()
    {
        foreach(int angle in new[]{0,90})
        {
            var p=new Painter(new(200,200)) { Tool=Tool.Pencil };
            p.Current.Size=24;
            var v=new View();v.Set(100,100,angle:angle);
            p.Feed(v.Transform(new Sample { X=100,Y=100,Pressure=1,TiltX=65,Phase=Phase.Down }));
            p.Feed(new Sample {Phase=Phase.Up});
            var a=Enumerable.Range(0,200).Count(i=>p.Document.Composite(i,100,false)>0);
            var b=Enumerable.Range(0,200).Count(i=>p.Document.Composite(100,i,false)>0);
            Assert.True(angle==0 ? a>b*1.6 : b>a*1.6);
        }
    }

    [Fact]
    public void RegistryClash()
    {
        var r=new Registry();
        r.Add(new("a","first","E",()=>{}));
        Assert.Throws<InvalidOperationException>(()=>r.Add(new("b","second","E",()=>{})));
    }
}
