using Pen.Core;
using Pen.Interaction;

public class SelectionWorkflowTests
{
    [Theory]
    [InlineData(1)] [InlineData(1.25)] [InlineData(1.5)] [InlineData(2)] [InlineData(2.25)] [InlineData(3)]
    public void RotatedLassoAndAllBrushes(double scale)
    {
        var view=new View();view.Set(64,64,scale,37,true,true);
        var d=new Document(128,128);
        (double X,double Y) FromScreen(double x,double y)
        {
            var screen=view.Map(x,y);
            var point=view.Transform(new Sample{X=screen.X,Y=screen.Y,Pressure=.8});
            return(point.X,point.Y);
        }
        var polygon=d.ShapeMask(SelectionShape.Lasso,[FromScreen(22.5,20),FromScreen(105.5,20),
            FromScreen(105.5,90),FromScreen(22.5,90)]);
        Assert.Equal(128,polygon[128*50+22]);Assert.Equal(0,polygon[128*50+21]);
        foreach(bool mask in new[]{false,true})
        foreach(var tool in Enum.GetValues<Tool>())
        {
            d=new Document(128,128);d.ReplaceSelection(polygon);
            if(mask)d.AddMask();
            for(int i=0;i<128*128;i++)
            {
                d.Current.Pixels[i]=i%128<64?0xff0000ff:0xffff0000;
                if(mask)d.Current.Mask![i]=(byte)(i%128<64?255:64);
            }
            uint[] Read()=>mask?Array.ConvertAll(d.Current.Mask!,v=>(uint)v):d.Current.Pixels.ToArray();
            var original=Read();
            var painter=new Painter(d){Tool=tool,Color=0x404040,Zoom=scale};
            painter.Current.Size=28;painter.Current.Flow=.8;
            for(int x=4;x<124;x+=2)painter.Feed(new Sample{X=x,Y=50,Pressure=1,Microseconds=x*1000,
                Phase=x==4?Phase.Down:Phase.Move});
            var live=d.Composite(66,50);
            painter.Feed(new Sample{Phase=Phase.Up});
            Assert.Equal(live,d.Composite(66,50));
            var result=Read();
            Assert.NotEqual(original,result);
            for(int i=0;i<result.Length;i++)if(polygon[i]==0)Assert.Equal(original[i],result[i]);
            d.Undo();Assert.Equal(original,Read());
        }
    }

    [Fact]
    public void CutMoveAndScaleUndo()
    {
        var d=new Document(80,80);
        for(int y=20;y<60;y++)
        for(int x=20;x<60;x++)d.Current.Pixels[y*80+x]=0xff000000u+(uint)(x*3);
        var before=d.Current.Pixels.ToArray();
        d.Lift()!.Apply(new(ScaleX:.5,ScaleY:.5,Filter:Sampling.Bilinear));
        d.Lift()!.Apply(new(ScaleX:2,ScaleY:2,Filter:Sampling.Bilinear));
        for(int x=22;x<58;x++)Assert.InRange(Math.Abs((int)(d.Current.Pixels[40*80+x]&255)-x*3),0,2);
        d.Undo();d.Undo();Assert.Equal(before,d.Current.Pixels);
    }
}
