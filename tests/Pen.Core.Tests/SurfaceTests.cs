using System.Numerics;
using Pen.Core;

public class SurfaceTests
{
    [Fact]
    public void S1()
    {
        var s = new Surface(64,64);
        s.Rectangle(5,5,10,10,new(1,0,0,1));
        Assert.Equal(100,s.Pixels.Count(p => p.W == 1));
        Assert.Equal(1,s[5,5].X);
        Assert.Equal(1,s[14,14].W);
        Assert.Equal(0,s[4,5].W + s[15,15].W);
    }

    [Fact]
    public void S2()
    {
        var s = new Surface(4,1);
        s.Rectangle(.5,0,1,1,Vector4.One);
        Assert.Equal(.5,s[0,0].W,6);
        Assert.Equal(.5,s[1,0].W,6);
    }

    [Fact]
    public void S3()
    {
        foreach (int degrees in new[] {0,10,30,44,45,46,60,89,90,135,200,315})
        {
            var s = new Surface(260,260);
            var (dy,dx) = Math.SinCos(degrees*Math.PI/180);
            double x = 130.3, y = 129.7;
            s.Segment(x-dx*100,y-dy*100,x+dx*100,y+dy*100,3,Vector4.One);
            bool steep = Math.Abs(dy)>Math.Abs(dx);
            if (steep) { (x,y)=(y,x); (dx,dy)=(dy,dx); }
            for (int i=0; i<260; i++)
            {
                double t = (i+.5-x)/dx;
                if (Math.Abs(t)>95) continue;
                double mass = 0, moment = 0;
                for (int j=0; j<260; j++)
                {
                    double weight = (steep ? s[j,i] : s[i,j]).W;
                    mass += weight;
                    moment += weight*(j+.5);
                }
                Assert.True(Math.Abs(moment/mass-y-t*dy)<.1,$"{degrees} at {i}");
            }
        }
    }

    [Fact]
    public void S4()
    {
        var s = new Surface(32,32);
        s.Dab(16,16,10,10,0,Vector4.One);
        Assert.True(Math.Abs(s.Pixels.Sum(v=>v.W)/(Math.PI*25)-1)<.01);
    }

    [Fact]
    public void C1()
    {
        Assert.Equal(new Vector4(.5f,.5f,.5f,1),Surface.Over(new(0,0,0,.5f),Vector4.One));
    }
}
