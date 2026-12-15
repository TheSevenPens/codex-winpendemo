using Pen.Core;
using System.Diagnostics;

public class RegionTests
{
    private const uint Red=0xff0000ff,Blue=0xffff0000,Black=0xff000000;
    private static byte[] Rect(Document d,double x,double y,double w,double h)=>
        d.ShapeMask(SelectionShape.Rectangle,[(x,y),(x+w,y+h)]);

    [Fact]
    public void SE1_SE2()
    {
        var d=new Document(32,32);
        var box=Rect(d,1.5,2,10,6);
        Assert.Equal(128,box[2*32+1]);Assert.Equal(255,box[2*32+2]);
        Assert.InRange(box.Sum(i=>i)/255d,59.9,60.1);
        var ellipse=d.ShapeMask(SelectionShape.Ellipse,[(2,2),(26,22)]);
        Assert.InRange(ellipse.Sum(i=>i)/255d,375,379);
        Assert.Contains(ellipse,b=>b>0 && b<255);
        (double,double)[] corners=[(2,3),(12,3),(12,15),(2,15)];
        Assert.Equal(Rect(d,2,3,10,12),d.ShapeMask(SelectionShape.Lasso,[..corners,..corners]));
        var star=Enumerable.Range(0,5).Select(i=>(16+12*Math.Cos(i*Math.PI*.8),16+12*Math.Sin(i*Math.PI*.8))).ToArray();
        Assert.Equal(255,d.ShapeMask(SelectionShape.Polygon,star)[16*32+16]);
    }

    [Fact]
    public void SE3()
    {
        var d=new Document(64,64);
        var a=Rect(d,12,12,24,24);var b=Rect(d,24,12,24,24);
        foreach(var (mode,area) in new[]{(SelectionMode.Add,864),(SelectionMode.Intersect,288),(SelectionMode.Subtract,288)})
        {
            d.ReplaceSelection(a);d.ReplaceSelection(b,mode);
            Assert.Equal(area,d.Selection!.Count(p=>p==255));
        }
        d.InvertSelection();Assert.Equal(4096-288,d.Selection!.Count(p=>p==255));
        d.ReplaceSelection(a);d.SelectNone();d.Reselect();Assert.Equal(a,d.Selection);
        d.GrowSelection(2);Assert.Equal(255,d.Selection![12*64+10]);
        d.GrowSelection(-2);Assert.Equal(0,d.Selection[12*64+10]);
        d.ReplaceSelection(a);d.FeatherSelection(4);
        Assert.InRange(d.Selection.Sum(x=>x)/255d,574,578);
        Assert.Equal(255,d.Selection[24*64+24]);
    }

    [Fact]
    public void SE4_MaskClearAndClipboard()
    {
        var d=new Document(3,1);
        d.ReplaceSelection([0,128,255]);
        d.Begin(Red,1,false);d.Dab(1.5,.5,10);d.Commit();
        Assert.Equal(new uint[]{0,0x80000080,Red},d.Current.Pixels);
        d.Clear();Assert.Equal(0x40000040u,d.Current.Pixels[1]);d.Undo();
        d.AddMask();d.Begin(0,1,false);d.Dab(1.5,.5,10);d.Commit();
        Assert.Equal(new byte[]{255,127,0},d.Current.Mask);
        d.Clear();Assert.Equal(new byte[]{255,191,255},d.Current.Mask);
        d.Undo();d.RemoveMask();
        var l=d.Current;
        Assert.True(d.CopySelection(true));Assert.Equal(0u,l.Pixels[2]);
        Assert.True(d.Paste());Assert.Equal(Red,d.Current.Pixels[2]);Assert.Equal(0u,d.Current.Pixels[0]);
        d.Undo();d.Undo();Assert.Equal(Red,l.Pixels[2]);
    }

    [Fact]
    public void SE5()
    {
        var d=new Document(6,1);d.Current.Pixels[0]=d.Current.Pixels[3]=Red;d.Current.Pixels[5]=0xff0000ee;
        Assert.Equal(1,d.Flood(0,0).Count(b=>b>0));
        Assert.Equal(2,d.Flood(0,0,0,false).Count(b=>b>0));
        Assert.Equal(3,d.Flood(0,0,17,false).Count(b=>b>0));
    }

    [Theory]
    [InlineData(70)][InlineData(71)]
    public void TR1_TR5(int size)
    {
        var d=new Document(96,96);
        for(int y=10;y<10+size;y++)
        for(int x=10;x<10+size;x++)d.Current.Pixels[96*y+x]=Black+(uint)(x+y*256);
        var original=d.Current.Pixels.ToArray();
        d.ReplaceSelection(Rect(d,10,10,size,size));
        foreach(var filter in new[]{Sampling.Nearest,Sampling.Bilinear})
        {
            for(int i=0;i<4;i++)Assert.True(d.Lift()!.Apply(new(Angle:90,Filter:filter)));
            Assert.Equal(original,d.Current.Pixels);
            Assert.True(d.Lift()!.Apply(new(X:3,Y:-2,Filter:filter)));
            Assert.Equal(original[10*96+10],d.Current.Pixels[8*96+13]);d.Undo();
        }
        foreach(bool horizontal in new[]{true,false})
        {
            d.Lift()!.Apply(new(FlipX:horizontal,FlipY:!horizontal));
            for(int y=10;y<10+size;y++)
            for(int x=10;x<10+size;x++)
                Assert.Equal(original[96*(horizontal?y:19+size-y)+(horizontal?19+size-x:x)],d.Current.Pixels[y*96+x]);
            d.Undo();
        }
    }

    [Fact]
    public void TR2_TR3_TR4()
    {
        var d=new Document(32,32);
        var selected=Rect(d,8,8,16,16);d.ReplaceSelection(selected);
        for(int i=0;i<1024;i++)if(selected[i]>0)d.Current.Pixels[i]=Red;
        var old=d.Current.Pixels.ToArray();
        var lift=d.Lift()!;
        var half=new PixelTransform(X:16);
        Assert.Equal(.5,lift.ClippedFraction(half));
        Assert.True(lift.Outside(half));Assert.False(lift.Outside(PixelTransform.Identity));
        Assert.Equal(128,lift.Render(half).Pixels.Count(c=>c==Red));
        Assert.Equal(64,lift.Render(new(ScaleX:.5,ScaleY:.5)).Pixels.Count(c=>c==Red));
        Assert.Equal(old,lift.Render(PixelTransform.Identity).Pixels);
        foreach(var filter in new[]{Sampling.Bilinear,Sampling.Bicubic})
        {
            var turned=lift.Render(new(Angle:30,Filter:filter)).Pixels;
            Assert.Contains(turned,c=>c>0 && c<Red);
            Assert.All(turned,c=>Assert.Equal(c>>24,c&255));
        }
        lift.Cancel();Assert.Equal(old,d.Current.Pixels);
        Assert.True(lift.Apply(half));Assert.Equal(128,d.Selection!.Count(b=>b!=0));
        Assert.Equal(128,d.Current.Pixels.Count(c=>c==Red));
        d.Undo();Assert.Equal(old,d.Current.Pixels);Assert.Equal(selected,d.Selection);
        d.Redo();Assert.Equal(128,d.Current.Pixels.Count(c=>c==Red));
    }

    [Fact]
    public void FL1_FL2_FL3_FL5()
    {
        byte[]? original=null;
        foreach(int offset in new[]{0,63,64,127})
        {
            var d=new Document(170,170);
            int P(int x,int y)=>(y+offset)*170+x+offset;
            for(int i=4;i<=32;i++)
                d.Current.Pixels[P(i,4)]=d.Current.Pixels[P(i,32)]=d.Current.Pixels[P(4,i)]=d.Current.Pixels[P(32,i)]=Black;
            byte[] Bucket(int gap,int expand=0)=>d.Flood(16+offset,16+offset,gaps:gap,expand:expand);
            Assert.Equal(729,Bucket(0).Count(x=>x>0));
            for(int i=12;i<=14;i++)d.Current.Pixels[P(i,4)]=0;
            Assert.Equal(255,Bucket(0)[P(0,0)]);
            var closed=Bucket(4);
            Assert.Equal(0,closed[P(0,0)]);Assert.Equal(255,closed[P(10,10)]);
            d.Current.Pixels[P(10,5)]=0x80000000;
            Assert.Equal(0,Bucket(4)[P(10,5)]);
            var expanded=Bucket(4,1);
            Assert.Equal(255,expanded[P(10,5)]);
            var patch=Enumerable.Range(0,36*36).Select(i=>expanded[P(i%36,i/36)]).ToArray();
            original??=patch;Assert.Equal(original,patch);
            d.Select(d.Layers[0]);
            d.ReplaceSelection(Rect(d,offset+8,offset+8,16,16));
            d.Fill(16+offset,16+offset,Blue,visible:true);
            Assert.Equal(Blue,d.Current.Pixels[P(9,9)]);Assert.Equal(0u,d.Current.Pixels[P(7,9)]);
            d.Undo();Assert.Equal(0u,d.Current.Pixels[P(9,9)]);
        }
    }

    [Fact]
    public void FL4()
    {
        var d=new Document();
        d.Current.Pixels[0]=Black;
        Assert.True(d.Fill(2000,1500,Red));
        Assert.Equal(Black,d.Current.Pixels[0]);Assert.Equal(Red,d.Current.Pixels[^1]);
    }
}
