using Pen.Core;

public class VectorTests
{
    private static InkStroke Line(int y,int size=4)=>new(0,1,Enumerable.Range(10,101).Select(x=>new InkPoint(x,y,size)).ToArray());
    [Fact]
    public void VE1CenterlineAndUndo()
    {
        var d=new Document(120,90);d.AddVector();d.ReplaceLines([Line(40,20),Line(60)]);
        int before=d.Count;
        Assert.False(d.EraseLines([new(20,47,4)],EraseMode.WholeLine,EraseScope.All));
        Assert.True(d.EraseLines([new(35,25,2),new(35,75,2)],EraseMode.WholeLine,EraseScope.Current));
        Assert.Empty(d.Current.Strokes!);Assert.Equal(before+1,d.Count);d.Undo();
        Assert.Equal(2,d.Current.Strokes!.Length);
    }

    [Fact]
    public void VE2ReferenceCrossingsAndPreciseCuts()
    {
        var d=new Document(120,90);d.AddVector();d.ToggleReference();
        d.ReplaceLines([new(0,1,[new(40,0,2),new(40,80,2)]),new(0,1,[new(75,0,2),new(75,80,2)])]);
        d.AddVector();d.ReplaceLines([Line(44)]);
        d.EraseLines([new(55,44,10)],EraseMode.Intersection,EraseScope.Current);
        Assert.Empty(d.Current.Strokes!);d.Undo();
        d.EraseLines([new(55,44,10)],EraseMode.Intersection,EraseScope.References);
        Assert.Equal(2,d.Current.Strokes!.Length);
        Assert.Equal(40,d.Current.Strokes[0].Points[^1].X);
        Assert.Equal(75,d.Current.Strokes[1].Points[0].X);
        d.Undo();d.EraseLines([new(55,44,11)],EraseMode.Touched,EraseScope.Current);
        Assert.Equal(49.5,d.Current.Strokes![0].Points[^1].X);
        Assert.Equal(60.5,d.Current.Strokes[1].Points[0].X);
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(0.6)]
    public void VE11LocalCutMatchesCompleteRepaint(double opacity)
    {
        var d=new Document(2048,320);d.AddVector();
        var stroke=new InkStroke(0x123456,opacity,Enumerable.Range(0,190).Select(i=>new InkPoint(i*10+60,150,180)).ToArray());
        d.ReplaceLines([stroke]);var before=d.Current.Pixels.ToArray();
        d.Dirty.Clear();
        var timer=System.Diagnostics.Stopwatch.StartNew();
        Assert.True(d.EraseLines(Enumerable.Range(0,120).Select(i=>new InkPoint(940,91+i,20)).ToArray(),EraseMode.Touched,EraseScope.Current));
        double elapsed=timer.Elapsed.TotalMilliseconds;
        Assert.InRange(d.Dirty.Count,1,25);
        var expected=new Document(d.Width,d.Height);expected.AddVector();expected.ReplaceLines(d.Current.Strokes!);
        Assert.True(expected.Current.Pixels.AsSpan().SequenceEqual(d.Current.Pixels),$"Local cut disagrees with complete repaint at {elapsed} ms");
        d.Undo();Assert.True(before.AsSpan().SequenceEqual(d.Current.Pixels));
        d.Redo();Assert.True(expected.Current.Pixels.AsSpan().SequenceEqual(d.Current.Pixels));
    }

    [Fact]
    public void VS1SerializationTransformAndMerge()
    {
        var d=new Document(120,90);d.AddVector();d.ToggleReference();d.ReplaceLines([Line(40)]);
        d.AddVector();d.ReplaceLines([Line(60)]);Assert.Null(d.MergeDown());
        Assert.Equal(2,d.Current.Strokes!.Length);
        var f=d.Lift()!;Assert.True(f.Apply(new PixelTransform(X:3)));
        Assert.Equal(13,d.Current.Strokes[0].Points[0].X);
        var bytes=StorageTests.Write(d);
        var opened=Document.ReadOra(new MemoryStream(bytes),10000000,[]);
        Assert.True(opened.Current.Reference);Assert.Equal(2,opened.Current.Strokes!.Length);
        Assert.Equal(bytes,StorageTests.Write(opened));
        var old=Document.ReadOra(new MemoryStream(bytes),10000000,[],false);
        Assert.True(old.Current.Locked);Assert.False(old.Current.Vector);
        Assert.True(Document.ReadOra(new MemoryStream(StorageTests.Write(old)),10000000,[]).Current.Vector);
    }
}
