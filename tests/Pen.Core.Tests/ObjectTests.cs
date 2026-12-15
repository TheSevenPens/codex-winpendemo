using Pen.Core;

public class ObjectTests
{
    [Theory]
    [InlineData(true,true)]
    [InlineData(true,false)]
    [InlineData(false,true)]
    [InlineData(false,false)]
    public void ConnectDirections(bool a,bool b)
    {
        var l=new InkStroke(0,1,[new(3,4,1),new(8,4,1)]);
        var r=new InkStroke(0,1,[new(23,6,1),new(38,6,1)]);
        var result=PathEdit.Connect(l,a,r,b);
        Assert.Equal(a?8:3,result.Points[0].X);
        Assert.Equal(b?38:23,result.Points[^1].X);
        Assert.Contains(l.Points[a?0:1],result.Points);Assert.Contains(r.Points[b?0:1],result.Points);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PathBoundary(bool include)
    {
        var d=new Document(33,33);d.AddVector();d.ToggleReference();
        d.ReplaceLines([new(0,1,[new(16,0,8),new(16,33,8)])]);d.Add();
        Assert.True(d.ReferenceFill(3,12,0xff,0,false,true,true,include,0,0,false));
        Assert.Equal(0xff0000ffu,d.Current.Pixels[12*33+15]);
        Assert.Equal(include?0xff0000ffu:0u,d.Current.Pixels[12*33+16]);
        Assert.Equal(0u,d.Current.Pixels[12*33+17]);
        d.Undo();Assert.All(d.Current.Pixels,v=>Assert.Equal(0u,v));
    }

    [Fact]
    public void ConstrainedCenteredFigures()
    {
        var p=new InkPoint(15,15,5);var b=new InkPoint(25,20,5);
        var rect=PathEdit.Shape(ShapeKind.Rectangle,p,b,true,true);
        Assert.Equal(rect[0],rect[^1]);Assert.Equal(5,rect[0].X);Assert.Equal(25,rect[2].Y);
        var circle=PathEdit.Shape(ShapeKind.Ellipse,p,b,true,true);
        Assert.All(circle,q=>Assert.Equal(10,p.Distance(q),7));
        var line=PathEdit.Shape(ShapeKind.Line,p,b,true,false);
        Assert.Equal(line[1].X,line[1].Y,7);
    }

    [Fact]
    public void CubicHandlesWidthAndStorage()
    {
        var a=new InkPoint(2,2,3);var b=new InkPoint(30,2,5);
        var line=PathEdit.Curve(new(0,1,[a,b]),[new(a,OutY:20),new(b,InY:20)]);
        Assert.InRange(line.Points.Max(p=>p.Y),16.9,17.1);
        Assert.True(PathEdit.Fit(line.Points,.5).Length<line.Points.Length);
        var d=new Document(32,32);d.AddVector();d.ReplaceLines([line]);
        var scaled=line.Map(new Mapping(2,0,0,2,0,0),true);
        Assert.Equal(10,scaled.Points[^1].Size);Assert.Equal(40,scaled.Anchors![0].OutY);
        var copy=Document.ReadOra(new MemoryStream(StorageTests.Write(d)),1000000,[]);
        Assert.Equal(line.Anchors,copy.Current.Strokes![0].Anchors);
        Assert.Equal(d.Current.Pixels,copy.Current.Pixels);
    }
}
