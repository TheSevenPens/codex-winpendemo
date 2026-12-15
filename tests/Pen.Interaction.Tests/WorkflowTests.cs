using Pen.Core;
using Pen.Interaction;

public class WorkflowTests
{
    [Theory]
    [InlineData(1d)] [InlineData(1.25)] [InlineData(1.5)] [InlineData(2d)] [InlineData(2.25)] [InlineData(3d)]
    public void CompositeStrokeAtScale(double scale)
    {
        var view=new Viewport(64,64,scale);
        var (x,y)=view.Local(110+42*scale,30+49*scale,110,30,10,17);
        int center=(int)y*view.PixelWidth+(int)x;
        foreach(bool pass in new[]{false,true})
        {
            var d=new Document(view.PixelWidth,view.PixelHeight);
            var baseLayer=d.Current;
            baseLayer.Pixels[center]=0xff708090;
            d.Wrap();d.SetPassThrough(pass);d.AddMask();
            d.AddAdjustment(LayerKind.Invert);
            d.Select(baseLayer);d.Add();d.ToggleClip();d.SetBlend(BlendMode.Multiply);
            var painter=new Painter(d){Color=0x0080ff};
            painter.Current.Size=16;
            var down=new Sample {X=x,Y=y,Pressure=1,Phase=Phase.Down};
            uint before=d.Composite((int)x,(int)y);
            painter.Feed(down);
            uint live=d.Composite((int)x,(int)y);
            Assert.NotEqual(before,live);
            Assert.Equal(0xff000000u,d.Composite((int)x+1,(int)y));
            painter.Feed(down with {Phase=Phase.Up});
            Assert.Equal(live,d.Composite((int)x,(int)y));
            d.Undo();
            Assert.Equal(before,d.Composite((int)x,(int)y));
        }
    }

    [Theory]
    [InlineData(1d)] [InlineData(1.25)] [InlineData(1.5)] [InlineData(2d)] [InlineData(2.25)] [InlineData(3d)]
    public void T5_T6_Workflow(double scale)
    {
        var d=new Document(128,128);
        var bottom=d.Layers[0];Array.Fill(bottom.Pixels,0xffff0000u);
        var p=new Painter(d);
        var round=p.Current;
        round.Size=32;round.Node(false,.1);round.Node(true,.8);
        p.Tool=Tool.Pencil;
        p.Current.Node(true,.7);p.Current.Node(false,.9);
        Assert.Equal(.69,p.Current.Low,5);Assert.Equal(.7,p.Current.High,5);
        Assert.Equal(0,d.Count);
        p.Current.Node(false,0);
        p.Current.Size=32;
        void Dot(int x,int y,double pressure)
        {
            p.Feed(new Sample {X=x*scale/scale,Y=y,Pressure=pressure,Phase=Phase.Down});
            p.Feed(new Sample {Phase=Phase.Up});
            Assert.All(bottom.Pixels,c=>Assert.Equal(0xffff0000u,c));
        }
        Dot(64,110,.05);Assert.NotEqual(0u,d.Current.Pixels[110*128+64]);
        p.Tool=Tool.Round;
        foreach(var (y,n,width) in new[]{(15,.05,0),(40,.45,16),(75,.8,32)})
        {
            Dot(64,y,n);
            Assert.Equal(width,d.Current.Pixels.Skip(y*128).Take(128).Count(c=>c!=0));
        }
        p.Tool=Tool.Pencil;p.Current.Erase=true;
        var center=75*128+64;
        Dot(64,75,1);Assert.True((d.Current.Pixels[center]>>24)<255);
        p.Current.Erase=false;p.Tool=Tool.Eraser;Dot(64,75,1);
        Assert.Equal(0u,d.Current.Pixels[center]);
        p.Tool=Tool.Pencil;Dot(64,75,1);
        Assert.NotEqual(0u,d.Current.Pixels[center]);Assert.Equal(32,p.Current.Size);Assert.Equal(.7,p.Current.High);
    }
}
