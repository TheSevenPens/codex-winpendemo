using Avalonia.Headless.XUnit;
using Pen.App.Stage1;
using Pen.Core;

public class CanvasTests
{
    [AvaloniaFact]
    public void I4_I5_I6_I7()
    {
        using var c = new TileCanvas();
        c.Resize(new(200,100,1));
        Assert.False(c.PointerAllowed(true,false,true));
        Assert.False(c.PointerAllowed(false,false,false));
        var down = new Sample { Phase=Phase.Down, X=20,Y=20,Pressure=1 };
        c.Ink.Feed(down);
        c.Ink.Preview();
        Assert.True(c.Paper[20,20].W>0);
        Assert.False(c.PointerAllowed(false,false,true));
        Assert.False(c.PointerAllowed(true,false,true));
        c.Ink.Feed(down with { Phase=Phase.Cancel });
        Assert.Equal(0,c.Paper[20,20].W);
        c.Ink.Feed(down);
        c.Ink.Preview();
        c.LoseCapture();
        Assert.False(c.Ink.Active);
        Assert.Equal(0,c.Paper[20,20].W);
        c.Ink.Feed(down);
        c.Ink.End(true);
        c.LoseCapture();
        Assert.Equal(1,c.Paper[20,20].W);
    }

    [AvaloniaFact]
    public void D5_C2_I11()
    {
        using var c = new TileCanvas();
        c.Resize(new(200,100,1));
        c.Resize(new(400,100,1));
        var p = new Sample { Phase=Phase.Down, X=310,Y=20,Pressure=1 };
        c.Ink.Feed(p);
        c.Ink.End(true);
        Assert.True(c.Paper[310,20].W>.9);
        var snapshot = c.Paper.Pixels.ToArray();
        c.Outline = (p,new(12,5,.5));
        Assert.NotNull(c.Outline);
        c.Leave();
        Assert.Null(c.Outline);
        Assert.True(snapshot.AsSpan().SequenceEqual(c.Paper.Pixels));
    }
}
