using Pen.Core;
using Pen.Replay;
using WinPenKit;

public class ContactTests
{
    [Fact]
    public void I8_I9_I10_I13()
    {
        var stream = new PenStream();
        var ink = new Ink(new Surface(256,100));
        var s = ink.Display;
        void Packet(int x,uint pressure,bool eraser=false)
        {
            var point = new PenPoint { Source=InputApi.AvaloniaPointer, Pressure=pressure, Buttons=1,
                Cursor=eraser ? PenCursorType.Eraser : PenCursorType.PenTip };
            ink.Feed(stream.Convert(point,1024,x,50));
            Assert.True(stream.Buttons.IsBarrelDown(1));
        }
        Packet(70,0); Packet(115,900); Packet(160,0); Packet(205,900,true); Packet(220,0);
        Assert.Equal(0,s[70,50].W+s[160,50].W);
        Assert.True(s[115,50].W>.9 && s[115,50].X<.3 && s[205,50].W>.9 && s[205,50].X>.8);
        ink.Clear();
        Packet(20,1000); Packet(40,1000); Packet(100,0);
        Assert.True(s[30,50].W>.9 && s[60,50].W+s[80,50].W==0);
        Packet(45,512);
        ink.Clear();
        Packet(80,512); Packet(90,0);
        Assert.DoesNotContain(s.Pixels,p=>p.W>0);
    }

    [Fact]
    public void FiveBrushes()
    {
        var p = new Sample { Pressure=.5,TiltY=60,Twist=30 };
        Assert.Equal(13.2,new Brush().Shape(p).Major,8);
        Assert.Equal(24,new Brush(BrushKind.Opacity).Shape(p).Major);
        Assert.Equal(Math.PI/2,new Brush(BrushKind.TiltDirection).Shape(p).Angle,8);
        var tilt = new Brush(BrushKind.TiltAmount);
        Assert.True(tilt.Shape(p).Major>tilt.Shape(p with {TiltY=5}).Major);
        Assert.Equal(Math.PI/6,new Brush(BrushKind.Rotation).Shape(p).Angle,8);
    }
}
