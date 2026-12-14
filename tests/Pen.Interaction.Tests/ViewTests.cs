using Pen.Interaction;
using Pen.Core;

public class ViewTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(2)]
    [InlineData(2.25)]
    [InlineData(3)]
    public void V1_to_V8_and_V10_to_V13(double scale)
    {
        var v=new View();
        double cx=301*scale,cy=249*scale;
        v.Fit(cx*2,cy*2);
        while(v.Zoom<1) v.Step(1,cx,cy);
        Assert.Equal(1,v.Zoom);
        for(int i=0;i<24;i++)
        {
            v.Set(cx,cy,angle:v.Angle+15);
            Assert.InRange(v.Angle,-180,180);
        }
        Assert.Equal(0,v.Angle);
        foreach (int angle in new[]{0,90})
        {
            v.Set(cx,cy,angle:angle);
            v.Pan(.3,.4);
            Assert.True(v.Sharp);
            for(int x=0;x<64;x++)
            for(int y=0;y<64;y++)
            {
                var p=v.Map(x+.5,y+.5);
                Assert.Equal(.5,p.X-Math.Floor(p.X),8);
                Assert.Equal(.5,p.Y-Math.Floor(p.Y),8);
                Assert.Equal((x+.5,y+.5),v.Inverse(p.X,p.Y));
            }
        }
        v.Set(cx,cy,4,0);
        Assert.True(v.Sharp);
        v.Set(cx,cy,.25);
        Assert.False(v.Sharp);
        var anchor=v.Inverse(cx,cy);
        foreach(int angle in new[]{15,90,-42,0})
        {
            v.Set(cx,cy,2.5,angle,true,angle==0);
            var p=v.Map(anchor.X,anchor.Y);
            Assert.Equal(cx,p.X,6); Assert.Equal(cy,p.Y,6);
            var mark=v.Map(333.25,112.375);
            var sample=v.Transform(new Sample { X=mark.X,Y=mark.Y,TiltX=45 });
            Assert.Equal(333.25,sample.X,6); Assert.Equal(112.375,sample.Y,6);
            if(angle==90)
            {
                Assert.Equal(-45,sample.TiltY,6);
                var nib=new Brush(BrushKind.TiltDirection).Shape(sample);
                Assert.Equal(1,Math.Abs(Math.Sin(nib.Angle)),6);
            }
        }
        Assert.True(v.Map(0,10).Y<v.Map(0,0).Y);
        Assert.Equal(-30,v.Transform(new Sample {TiltY=30}).TiltY,6);
        v.Pan(100,50);
        Assert.Equal(anchor.X,v.Inverse(cx+100,cy+50).X,6);
    }
}
