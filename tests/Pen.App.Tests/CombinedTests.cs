using Pen.Core;
using Pen.Interaction;

public class CombinedTests
{
    [Fact]
    public void OpacityAndEraseThroughView()
    {
        var d=new Document(300,300);
        var painter=new Painter(d);
        var v=new View();
        v.Set(150,150,1,30,true);
        void Feed(int x,Phase phase,bool eraser=false)
        {
            var pos=v.Map(x,150);
            painter.Feed(v.Transform(new Sample { X=pos.X,Y=pos.Y,Pressure=1,Phase=phase,Eraser=eraser }));
        }
        var upper=d.Current;
        d.Select(d.Layers[0]);
        painter.Color=0xff0000;
        Feed(150,Phase.Down);Feed(150,Phase.Up);
        d.Select(upper);
        d.SetOpacity(upper,.5);
        painter.Current.Opacity=.2;
        painter.Color=255;
        foreach(int a in new[]{51,92})
        {
            Feed(120,Phase.Down);Feed(180,Phase.Move);Feed(120,Phase.Move);Feed(120,Phase.Up);
            Assert.Equal((uint)a,upper.Pixels[150*300+150]>>24);
            Assert.InRange((int)(d.Composite(150,150)&255),a/2,a/2+1);
        }
        Feed(150,Phase.Down,true);Feed(150,Phase.Up,true);
        Assert.Equal(0xffff0000u,d.Composite(150,150));
        Assert.Equal(Tool.Round,painter.Tool);
    }

    [Fact]
    public void AcrossEdits()
    {
        var d=new Document(200,200);
        var old=d.Current;
        string State()=>string.Join("|",d.Layers.Select(l=>$"{l.Name}/{l.Visible}/{l.Opacity}/{l==d.Current}/"+
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Runtime.InteropServices.MemoryMarshal.AsBytes(l.Pixels.AsSpan())))));
        void Paint() { d.Begin(123,1,false);d.Dab(40,50,30);d.Commit(); }
        var states=new List<string>{State()};
        foreach(var action in new Action[]{Paint,()=>d.Add(),Paint,()=>d.SetOpacity(d.Current,.6),()=>d.Visibility(old),d.Delete})
        {
            action();states.Add(State());
        }
        for(int i=5;i>=0;i--) {d.Undo();Assert.Equal(states[i],State());}
        for(int i=1;i<=6;i++) {d.Redo();Assert.Equal(states[i],State());}
    }
}
