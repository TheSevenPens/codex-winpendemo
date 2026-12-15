using Pen.Core;
using Pen.Interaction;
using Property=Pen.Interaction.Property;

public class BrushDepthTests
{
    private const uint Red=0xff0000ff,Blue=0xffff0000;
    private static Sample Down(double x,double y=12,double pressure=1)=>new(){X=x,Y=y,Pressure=pressure,Phase=Phase.Down};
    private static Document Split(uint right=Blue)
    {
        var d=new Document(128,24);
        for(int i=0;i<128*24;i++)d.Current.Pixels[i]=i%128<64?Red:right;
        return d;
    }
    private static void Drag(Document d,double keep,double strength=1,bool visible=false,double tint=0)
    {
        Assert.True(d.Begin(0xff00,1,false));
        for(int x=34;x<100;x++)d.Smear(0,x+.5,12.5,6,strength,keep,tint,visible);
    }

    [Fact]
    public void CanceledStrokeCannotReusePreviousCommitCounters()
    {
        var d=Split();
        Drag(d,.8);d.Commit();
        Assert.True(d.TouchedTiles>0);
        var revision=d.Revision;
        Drag(d,.7);d.Cancel();d.Commit();
        Assert.Equal(0,d.TouchedTiles);
        Assert.Equal(revision,d.Revision);
        Assert.False(d.Active);
    }

    [Fact]
    public void SM1_SM2()
    {
        var d=Split();var old=d.Current.Pixels.ToArray();
        Drag(d,.8,0);d.Commit();
        Assert.Equal(old,d.Current.Pixels);Assert.Equal(0,d.Count);
        Drag(d,0);d.Commit();
        Assert.Equal(Blue,d.Current.Pixels[12*128+74]);
        Assert.NotEqual(Blue,d.Current.Pixels[12*128+65]);
        d.Undo();Assert.Equal(old,d.Current.Pixels);
        Drag(d,.93,.5);
        var live=d.Current.Pixels.ToArray();
        Assert.NotEqual(Blue,live[12*128+74]);
        Assert.All(live,c=>{
            Assert.Equal(0xff000000u,c&0xff00ff00);
            Assert.InRange((int)((c&255)+((c>>16)&255)),254,256);
        });
        d.Commit();Assert.Equal(live,d.Current.Pixels);
        d.Undo();Assert.Equal(old,d.Current.Pixels);
        d.Redo();Assert.Equal(live,d.Current.Pixels);
        Drag(d,.99);d.Cancel();Assert.Equal(live,d.Current.Pixels);
    }

    [Fact]
    public void SM3_SM5()
    {
        var d=Split(0);Drag(d,.45,.5);d.Commit();
        var edge=d.Current.Pixels[12*128+72];
        Assert.InRange(edge>>24,1u,254u);
        Assert.Equal(edge>>24,edge&255);
        d=Split();Drag(d,.85,tint:.2);d.Commit();
        Assert.True(((d.Current.Pixels[12*128+90]>>8)&255)>0);
    }

    [Fact]
    public void SM4()
    {
        var d=Split();var baseLayer=d.Current;var old=baseLayer.Pixels.ToArray();
        d.Add();Drag(d,.9);d.Commit();
        Assert.All(d.Current.Pixels,c=>Assert.Equal(0u,c));
        Drag(d,.9,visible:true);d.Commit();
        Assert.NotEqual(0u,d.Current.Pixels[12*128+66]);
        Assert.Equal(old,baseLayer.Pixels);
    }

    [Fact]
    public void SmearClippedMaskAndTaper()
    {
        var d=Split();d.Add();d.ToggleClip();d.AddMask();
        var mask=d.Current.Mask!;
        for(int i=0;i<mask.Length;i++)mask[i]=(byte)(i%128<64?0:255);
        var old=mask.ToArray();Drag(d,.95);d.Commit();
        Assert.True(mask[12*128+70]<255);
        d.Undo();Assert.Equal(old,mask);
        var p=new Painter(d){Tool=Tool.Smudge};
        p.Current.EndTaper=true;p.Current.Taper=16;p.Current.Size=12;
        p.Feed(Down(10));p.Feed(Down(115) with {Phase=Phase.Move});p.Feed(new(){Phase=Phase.Up});
        Assert.NotEqual(old,mask);d.Undo();Assert.Equal(old,mask);
    }

    [Fact]
    public void DY1()
    {
        var settings=new Settings();
        var size=new Pairing(Driver.Pressure,Property.Size);
        size.Response.Low=.1;size.Response.High=.8;
        settings.Dynamics.Add(size);
        settings.Dynamics.Add(new(Driver.TiltAmount,Property.Opacity));
        foreach(var (pressure,tilt,t) in new[]{(.05,0d,0d),(.45,45d,.5),(.9,90d,1d)})
        {
            var p=Down(0,0,pressure) with {TiltX=tilt};
            Assert.Equal(32*t,32*settings.Factor(Property.Size,p,0,0),6);
            Assert.Equal(.5*t,.5*settings.Factor(Property.Opacity,p,0,0),6);
            Assert.Equal(1,settings.Factor(Property.Strength,p,0,0));
        }
        Assert.Equal(.25,new Pairing(Driver.Twist,Property.Angle).Evaluate(Down(0) with {Twist=90},0,0));
        Assert.Equal(.25,new Pairing(Driver.TiltDirection,Property.Angle).Evaluate(Down(0) with {TiltY=60},0,0),5);
        Assert.Equal(.6,new Pairing(Driver.Random,Property.Flow).Evaluate(Down(0),0,.6));
    }

    [Theory]
    [InlineData(1)] [InlineData(1.25)] [InlineData(1.5)] [InlineData(2)] [InlineData(2.25)] [InlineData(3)]
    public void DY2_ST1_ST2(double scale)
    {
        foreach(bool catchUp in new[]{true,false})
        {
            var p=new Painter(new Document(350,100)){StringLength=20,Zoom=scale,CatchUp=catchUp};
            p.Current.Size=2;p.Feed(Down(10,50));
            for(int i=1;i<=20;i++)
                p.Feed(Down(10+i*10/scale,50) with {Phase=Phase.Move,Microseconds=10000*i});
            Assert.Equal(1000,p.Speed,5);
            Assert.Equal(180,(p.BrushPoint.X-10)*scale,5);
            p.Feed(new(){Phase=Phase.Up});
            Assert.Equal(catchUp?200:180,(p.BrushPoint.X-10)*scale,5);
            p.Feed(Down(10,50));
            for(int i=1;i<=180;i++)
            {
                p.Feed(Down(10+i/scale,50+(i%2==0?-3:3)/scale) with {Phase=Phase.Move});
                Assert.InRange(Math.Abs(p.BrushPoint.Y-50)*scale,0,1);
            }
            p.Feed(new(){Phase=Phase.Cancel});
        }
    }

    [Theory]
    [InlineData(1)] [InlineData(1.25)] [InlineData(1.5)] [InlineData(2)] [InlineData(2.25)] [InlineData(3)]
    public void RotatedWorkflowAtScale(double scale)
    {
        var view=new View();view.Set(64,12,scale,90,true);
        var d=Split();
        var original=d.Current.Pixels.ToArray();
        var painter=new Painter(d){Zoom=scale,Tool=Tool.Smudge,Symmetry=Symmetry.TopBottom};
        painter.Current.Size=8;
        painter.Current.Dynamics.Add(new(Driver.Pressure,Property.Strength));
        Sample At(int x,Phase phase)
        {
            var pos=view.Map(x,6);
            return view.Transform(Down(pos.X,pos.Y) with {Phase=phase,TiltY=35,Microseconds=x*1000});
        }
        painter.Feed(At(35,Phase.Down));
        for(int i=36;i<=95;i++)painter.Feed(At(i,Phase.Move));
        uint live=d.Composite(66,6);
        Assert.NotEqual(Blue,live);
        Assert.Equal(live,d.Composite(66,17));
        painter.Feed(At(95,Phase.Up));Assert.Equal(live,d.Composite(66,6));
        d.Undo();Assert.Equal(original,d.Current.Pixels);
    }

    [Fact]
    public void DY3_SY2()
    {
        var v=new View();v.Set(50,50,1,90,true);
        var sample=v.Transform(Down(50,50) with {TiltX=50,Twist=90});
        var p=new Painter(new Document(100,100));
        p.Current.Size=32;p.Current.Tip=Tip.Chisel;p.Current.Orientation=Orientation.Tilt;
        p.Feed(sample);p.Feed(new(){Phase=Phase.Up});
        Assert.NotEqual(0u,p.Document.Current.Pixels[60*100+50]);
        Assert.Equal(0u,p.Document.Current.Pixels[50*100+60]);
        var mirror=Painter.Copy(Symmetry.LeftRight,1,2,4,5,.2,10,10);
        Assert.Equal(Math.PI-.2,mirror.Angle,6);
        Assert.True(mirror.Mirror);
        Assert.Equal(-.2,Painter.Copy(Symmetry.TopBottom,1,2,4,5,.2,10,10).Angle,6);
    }

    [Fact]
    public void SY1_DY4()
    {
        var p=new Painter(new Document(100,100)){Symmetry=Symmetry.LeftRight};
        p.Current.Size=31;p.Current.Tip=Tip.Bristle;p.Current.Angle=19;
        p.Current.Scatter=.15;p.Current.Dynamics.Add(new(Driver.Random,Property.Scatter));
        void Mark(){p.Feed(Down(23,50));p.Feed(new(){Phase=Phase.Up});}
        Mark();
        var pixels=p.Document.Current.Pixels.ToArray();
        Assert.Contains(pixels,c=>c!=0);
        for(int i=0;i<10000;i++)Assert.Equal(pixels[i],pixels[i/100*100+99-i%100]);
        p.Document.Undo();Mark();Assert.Equal(pixels,p.Document.Current.Pixels);
        p.Document.Undo();p.Symmetry=Symmetry.Radial;p.Copies=4;Mark();
        pixels=p.Document.Current.Pixels;
        for(int i=0;i<10000;i++)Assert.Equal(pixels[i],pixels[(i%100)*100+99-i/100]);
    }
}
