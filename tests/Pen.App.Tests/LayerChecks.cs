using Pen.Core;
using Pen.App.Stage2B;

public class LayerChecks
{
    [Fact]
    public void T4_SketchToInk()
    {
        var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".png");
        try
        {
            var d=new Document(64,64);
            using(var image=new System.Drawing.Bitmap(64,64))
            {
                for(int x=0;x<64;x++) image.SetPixel(x,4,System.Drawing.Color.FromArgb(x*4,255,0,0));
                image.Save(path,System.Drawing.Imaging.ImageFormat.Png);
            }
            var sketch=PainterWindow.Decode(path,64,64);
            for(int x=0;x<64;x++) Assert.Equal((uint)(x*4)*0x01000001,sketch.Pixels[256+x]);
            d.Add(sketch);d.SetOpacity(sketch,.25);d.Lock(sketch);
            int count=d.Count;
            Assert.False(d.Begin(0,1,false));Assert.False(d.Begin(0,1,true));Assert.False(d.Clear());
            Assert.Equal(count,d.Count);
            d.Add();d.Begin(0xffffff,1,false);d.Dab(20,20,10);d.Commit();
            d.Begin(255,.5,false);d.Dab(40,40,10);d.Commit();d.Visibility(sketch);
            foreach(bool paper in new[]{false,true})
            {
                using(var output=File.Create(path)) Png.Write(d,output,paper);
                using var bitmap=new System.Drawing.Bitmap(path);
                Assert.Equal(64,bitmap.Width);Assert.Equal(64,bitmap.Height);
                Assert.Equal(paper?255:0,(int)bitmap.GetPixel(35,4).A);
                Assert.Equal(-1,bitmap.GetPixel(20,20).ToArgb());
                Assert.Equal(255,(int)bitmap.GetPixel(40,40).R);
                Assert.InRange((int)bitmap.GetPixel(40,40).A,paper?255:127,paper?255:128);
            }
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData(1d)] [InlineData(1.25)] [InlineData(1.5)] [InlineData(2d)] [InlineData(2.25)] [InlineData(3d)]
    public void History(double scale)
    {
        var d=new Document(96,96);
        var a=d.Current;
        d.Begin(255,1,false);d.Dab(32,32,12*scale);d.Commit();
        var original=a.Pixels.ToArray();
        d.Duplicate();var b=d.Current;d.Move(b,1);
        d.Begin(0,1,true);d.Dab(32,32,6);d.Commit();
        Assert.Equal(0u,b.Pixels[32*97]);Assert.Equal(original,a.Pixels);
        d.Undo();Assert.Equal(original,b.Pixels);Assert.Same(b,d.Layers[1]);
        d.Undo();Assert.Same(b,d.Layers[2]);d.Undo();Assert.Same(a,d.Current);
        d.Undo();Assert.DoesNotContain(a.Pixels,p=>p!=0);
        d.Redo();d.Redo();Assert.Same(b,d.Current);d.Redo();Assert.Same(b,d.Layers[1]);d.Redo();
        Assert.Equal(0u,b.Pixels[32*97]);Assert.Equal(original,a.Pixels);
        d.Rename(b,"ink");d.Undo();Assert.NotEqual("ink",b.Name);d.Redo();Assert.Equal("ink",b.Name);
        var alpha=b.Pixels.Select(p=>p>>24).ToArray();
        d.Lock(b,true);Assert.False(d.Begin(0,1,true));d.Begin(0xff00,1,false);d.Dab(32,32,80);d.Commit();
        Assert.Equal(alpha,b.Pixels.Select(p=>p>>24));Assert.Contains(0xff00ff00u,b.Pixels);
        d.Lock(b,true);Assert.True(d.Clear());d.Undo();Assert.Contains(0xff00ff00u,b.Pixels);
    }
}
