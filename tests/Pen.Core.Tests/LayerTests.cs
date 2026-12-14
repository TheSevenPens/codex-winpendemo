using Pen.Core;

public class LayerTests
{
    [Fact]
    public void PF6_PF7()
    {
        var d=new Document(512,512);
        d.Begin(255,1,false);d.Dab(20,20,10);
        Assert.Single(d.Dirty);
        d.Dirty.Clear();
        d.Commit();
        Assert.Empty(d.Dirty);
    }

    private static void Dot(Document d,uint color,int x=25,bool erase=false)
    {
        Assert.True(d.Begin(color,1,erase));
        d.Dab(x,25,12);
        d.Commit();
    }

    [Fact]
    public void L1_L2_L3()
    {
        var d=new Document(200,150);
        var middle=d.Current;
        Dot(d,255);
        d.SetOpacity(middle,.5);
        Assert.Equal(0xff8080ffu,d.Composite(25,25));
        d.SetOpacity(middle,1);
        d.Select(d.Layers[0]);
        Dot(d,0xff0000);
        d.Select(middle);
        d.Begin(0,1,true);d.Dab(25,25,12);
        Assert.Equal(0xffff0000u,d.Composite(25,25));
        d.Commit();
        Assert.Equal(0u,middle.Pixels[5025]);
        Assert.Equal(0xffff0000u,d.Composite(25,25));
        d.SetOpacity(middle,.7);
        d.Begin(255,.6,false);
        for(int i=0;i<20;i++) d.Dab(40+i,25,15,.2,true);
        var before=Enumerable.Range(0,200*150).Select(i=>d.Composite(i%200,i/200)).ToArray();
        d.Commit();
        for(int i=0;i<before.Length;i++) Assert.Equal(before[i],d.Composite(i%200,i/200));
    }

    [Fact]
    public void L4_L5_L6()
    {
        var d=new Document(2048,2048);
        var middle=d.Current;
        d.Begin(255,1,false);
        for(int i=0;i<=60;i++) d.Dab(15+i,15,10);
        d.Commit();
        Assert.InRange(d.Bytes,1,4*64*64*4);
        var result=middle.Pixels.ToArray();
        d.SetOpacity(middle,.4);d.Add();
        d.Undo();Assert.Same(middle,d.Current);
        d.Undo();Assert.Equal(1,middle.Opacity);
        d.Undo();Assert.True(middle.Pixels.AsSpan().IndexOfAnyExcept(0u)<0);
        d.Redo();Assert.True(result.AsSpan().SequenceEqual(middle.Pixels));
        d.Redo();d.Redo();Assert.Equal(.4,middle.Opacity);Assert.Equal(4,d.Layers.Count);
    }

    [Fact]
    public void L7()
    {
        var d=new Document(512,128,300*1024);
        var states=new List<uint[]>{d.Current.Pixels.ToArray()};
        for(int i=0;i<40;i++)
        {
            Dot(d,(uint)i*37,20+10*i);
            states.Add(d.Current.Pixels.ToArray());
        }
        Assert.True(d.Dropped>0 && d.Bytes<=d.Budget);
        int kept=d.Count;
        for(int i=0;i<kept;i++) d.Undo();
        Assert.True(states[40-kept].AsSpan().SequenceEqual(d.Current.Pixels));
        for(int i=0;i<kept;i++) d.Redo();
        Assert.True(states[^1].AsSpan().SequenceEqual(d.Current.Pixels));
        var empty=new Document(512,128,300*1024);
        empty.Delete();
        Assert.True(empty.Bytes>=512*128*4);
        d.Delete();
        Assert.InRange(d.Bytes,512*128*4,d.Budget);
    }
}
