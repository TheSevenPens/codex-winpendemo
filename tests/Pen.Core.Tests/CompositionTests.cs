using Pen.Core;
using System.Numerics;

public class CompositionTests
{
    private const uint Black=0xff000000, Red=0xff0000ff, Green=0xff00ff00, White=0xffffffff;
    private static void Near(Vector3 expected,Vector3 actual)=>Assert.True(Vector3.Distance(expected,actual)<.001f,$"{expected} vs {actual}");
    private static void Dab(Document d,uint color=Black,double opacity=1,bool erase=false)
    {
        Assert.True(d.Begin(color,opacity,erase));
        d.Dab(.5,.5,2);
    }
    private static void Paint(Document d,uint color,double opacity=1)
    {
        Dab(d,color,opacity);
        d.Commit();
    }
    private static void Same(uint a,uint b,int tolerance=1)
    {
        for(int shift=0;shift<32;shift+=8)
            Assert.InRange(Math.Abs((int)((a>>shift)&255)-(int)((b>>shift)&255)),0,tolerance);
    }
    private static uint Screen(Document d)
    {
        var buffer=new int[4096];
        d.RenderTile(0,buffer);
        uint b=(uint)buffer[0];
        return (b&0xff00ff00)|((b&255)<<16)|((b>>16)&255);
    }

    [Fact]
    public void PreviewIsTransientAndExportUsesCommittedPixels()
    {
        var d=new Document(1,1);
        d.Layers[0].Pixels[0]=Red;
        d.Current.Pixels[0]=Green;
        d.Wrap();
        var group=d.Current;
        d.AddMask();
        d.AddAdjustment(LayerKind.HueSaturation);
        int revision=d.Revision;
        d.PreviewAdjustment(new(Hue:120));
        Assert.NotEqual(Green,Screen(d));
        d.Select(group);
        Assert.Equal(Green,Screen(d));
        d.PreviewBlend(BlendMode.Multiply);
        Assert.Equal(Black,Screen(d));
        using var stream=new MemoryStream();
        Png.Write(d,stream,true);
        stream.Position=41; // PNG signature, IHDR and first IDAT header
        using var reader=new System.IO.Compression.ZLibStream(stream,System.IO.Compression.CompressionMode.Decompress);
        var row=new byte[5];
        reader.ReadExactly(row);
        Assert.Equal(new byte[]{0,0,255,0,255},row);
        d.Cancel();
        Assert.Equal(Green,Screen(d));
        Assert.Equal(revision,d.Revision);
    }

    [Fact]
    public void TreeMovesPreventCyclesAndRestoreOrder()
    {
        var d=new Document(1,1);
        var child=d.Current;
        var other=d.Layers[0];
        d.Wrap();
        var group=d.Current;
        var original=d.Layers.ToArray();
        d.MoveTree(group,child,true);
        Assert.Equal(original,d.Layers);
        d.MoveTree(other,group,true);
        Assert.Same(group,other.Parent);
        d.UngroupLayer();
        Assert.Null(other.Parent);
        d.Undo();d.Undo();
        Assert.Equal(original,d.Layers);
        Assert.Null(other.Parent);
        d.Redo();Assert.Same(group,other.Parent);
    }

    [Fact]
    public void BM1()
    {
        float[] a=[.3f,.18f,.3f,0,.72f,.6f,.857143f,.9f,.44f,.504f,.36f,.3f,.54f];
        float[] b=[.8f,.48f,.6f,.5f,.92f,.8f,1,1,.84f,.704758f,.84f,.2f,.44f];
        for(int i=0;i<a.Length;i++)
        {
            Near(new(a[i]),Blending.Blend((BlendMode)i,new(.6f),new(.3f)));
            Near(new(b[i]),Blending.Blend((BlendMode)i,new(.6f),new(.8f)));
        }
    }

    [Fact]
    public void BM2()
    {
        foreach(var mode in Enum.GetValues<BlendMode>())
        {
            var d=new Document(1,1);
            d.Current.Pixels[0]=0xff4d4d4d;
            d.SetBlend(mode);
            Assert.Equal(0xff4d4d4d,d.Composite(0,0,false));
            d.Layers[0].Pixels[0]=0x804d4d4d;
            if(mode==BlendMode.Multiply)Same(0xff3d3d3d,d.Composite(0,0,false));
            d.SetOpacity(d.Current,0);
            Assert.Equal(0x804d4d4du,d.Composite(0,0,false));
        }
    }

    [Fact]
    public void EveryModeInBothGroupKinds()
    {
        foreach(var mode in Enum.GetValues<BlendMode>())
        {
            var d=new Document(1,1);
            var paint=d.Current;
            d.Layers[0].Pixels[0]=0xff996633;
            paint.Pixels[0]=0xff1919e6;
            d.SetBlend(mode);
            var expected=Blending.Blend(mode,new(.2f,.4f,.6f),new Vector3(230,25,25)/255);
            uint Byte(float v)=>(uint)Math.Clamp(Math.Round(v*255),0,255);
            uint blended=0xff000000 | Byte(expected.X) | Byte(expected.Y)<<8 | Byte(expected.Z)<<16;
            Same(blended,d.Composite(0,0));
            d.Wrap();
            Same(paint.Pixels[0],Screen(d));
            d.SetPassThrough(true);
            Same(blended,Screen(d));
        }
    }

    [Fact]
    public void BM3()
    {
        Vector3 b=new(.2f,.4f,.6f),s=new(.9f,.1f,.1f);
        Near(new(.922f,.122f,.122f),Blending.Blend(BlendMode.Color,b,s));
        Near(new(.178f,.378f,.578f),Blending.Blend(BlendMode.Luminosity,b,s));
        Near(new(.642f,.242f,.242f),Blending.Blend(BlendMode.Hue,b,s));
        Near(new(.038f,.438f,.838f),Blending.Blend(BlendMode.Saturation,b,s));
    }

    [Fact]
    public void BM4()
    {
        var d=new Document(1,1);
        d.Layers[0].Pixels[0]=Green;
        d.Current.Pixels[0]=Red;
        d.SetOpacity(d.Current,.5);
        d.AddMask();
        Assert.Equal(0xff008080u,d.Composite(0,0));
    }

    [Fact]
    public void BM5()
    {
        for(int a=0;a<256;a++)
        for(int b=0;b<256;b++)Assert.Equal((int)Math.Round(a*b/255d),Blending.MultiplyByte(a,b));
    }

    [Fact]
    public void GM1()
    {
        var d=new Document(1,1);
        var l=d.Current;
        l.Pixels[0]=Black;
        d.Wrap();
        var group=d.Current;
        d.Select(l);
        d.Add();
        d.Current.Pixels[0]=Black;
        d.SetOpacity(group,.5);
        Assert.Equal(0xff808080u,d.Composite(0,0));
        d.Select(group);d.SetPassThrough(true);
        Assert.Equal(0xff404040u,d.Composite(0,0));
        d.Duplicate();
        Assert.Equal(8,d.Layers.Count);
        Assert.Equal(2,d.Layers.Count(x=>x.Parent==d.Current));
        d.Delete();d.Undo();d.Undo();d.Undo();
        Assert.Equal(0xff808080u,d.Composite(0,0));
    }

    [Fact]
    public void GM2()
    {
        var d=new Document(2,1);
        var l=d.Layers[0];
        l.Pixels[0]=0x80808080;
        var top=d.Current;
        d.SetBlend(BlendMode.Multiply);
        top.Pixels[0]=top.Pixels[1]=Black;
        d.ToggleClip();
        Assert.Equal(0xff7f7f7fu,d.Composite(0,0));
        Assert.Equal(White,d.Composite(1,0));
        d.Visibility(l);Assert.Equal(White,d.Composite(0,0));d.Visibility(l);
        d.Select(l);d.Wrap();
        Assert.Equal(0xff7f7f7fu,d.Composite(0,0));
        d.SetPassThrough(true);
        Assert.Equal(White,d.Composite(0,0));
    }

    [Fact]
    public void GM3()
    {
        var d=new Document(1,1); Paint(d,Red);d.AddMask();
        Paint(d,0x808080);Assert.Equal(0xff7f7fffu,d.Composite(0,0));
        Dab(d,Red,1,true);d.Commit();Assert.Equal(White,d.Composite(0,0));
        d.ToggleMask();Assert.Equal(Red,d.Composite(0,0));d.Undo();
        Assert.True(d.Clear());Assert.Equal(Red,d.Composite(0,0));d.Undo();
        d.RemoveMask();Assert.Equal(Red,d.Composite(0,0));
        Assert.Equal(Red,d.Current.Pixels[0]);
        d.Undo();d.RemoveMask(true);Assert.Equal(0u,d.Current.Pixels[0]);
        d.Undo();Assert.Equal(Red,d.Current.Pixels[0]);
    }

    [Fact]
    public void GM4()
    {
        for(int scenario=0;scenario<10;scenario++)
        {
            var d=new Document(1,1);
            d.Layers[0].Pixels[0]=0xff9988aa;
            var l=d.Current;
            l.Pixels[0]=0x80403020;
            switch(scenario)
            {
                case 0: d.Add();d.ToggleClip();d.Current.Pixels[0]=Green;d.Select(l);break;
                case 1: case 2: d.SetBlend(BlendMode.Multiply);d.ToggleClip();break;
                case 3: d.Wrap();d.SetPassThrough(true);d.Select(l);break;
                case 4: d.Wrap();d.AddMask();break;
                case 5: d.AddMask();break;
                case 6: d.Lock(l,true);break;
                case 7: d.AddAdjustment(LayerKind.Invert);d.Select(l);break;
                case 8: d.Select(d.Layers[^1]);break;
                case 9: d.Wrap();d.Select(l);break;
            }
            uint before=Screen(d);
            Dab(d,Black,.7,scenario==2);
            var live=Screen(d);
            Assert.NotEqual(before,live);
            Same(d.Composite(0,0),live);
            d.Commit();
            Same(live,Screen(d),2);
            d.Undo();Same(before,Screen(d));
            d.Redo();Same(live,Screen(d));
        }
    }

    [Fact]
    public void SparseTileKeepsPriorPaintAcrossCommitAndPreview()
    {
        var d=new Document(8,1);
        for(int i=0;i<5;i++)d.Add();
        d.SetBlend(BlendMode.Multiply);
        Assert.Equal(White,Screen(d));
        d.PreviewBlend(BlendMode.Screen);
        Screen(d);
        d.Cancel();
        Paint(d,Red);
        DabAway();
        Assert.Equal(Red,Screen(d));
        d.Cancel();
        Assert.Equal(Red,Screen(d));
        d.AddMask();
        Screen(d);
        Paint(d,Black);
        DabAway();
        Assert.Equal(White,Screen(d));
        d.Cancel();
        d.Undo();
        Assert.Equal(Red,Screen(d));

        void DabAway()
        {
            Assert.True(d.Begin(Green,1,false));
            d.Dab(6.5,.5,2);
        }
    }

    [Fact]
    public void ConsecutiveStrokesRetainOnlyFlushedTiles()
    {
        var d=new Document(16,1);
        for(int i=0;i<6;i++)d.Add();
        d.SetBlend(BlendMode.Multiply);
        Assert.Equal(White,Screen(d));d.Dirty.Clear();
        Dab(d,Red);
        Assert.Equal(Red,Screen(d));d.Dirty.Clear();d.Commit();
        Assert.True(d.Begin(BlueInk,1,false));
        d.Dab(10,.5,2);
        Assert.Equal(Red,Screen(d));d.Dirty.Clear();
        d.Dab(.5,.5,2); // New ink after the last displayed frame.
        d.Commit();
        Assert.True(d.Begin(Green,1,false));d.Dab(10,.5,2);
        Assert.Equal(BlueInk,Screen(d));d.Cancel();
        Assert.Equal(BlueInk,Screen(d));
    }

    private const uint BlueInk=0xffff0000;

    [Fact]
    public void GM5_GM6()
    {
        var d=new Document(65,65);
        for(int i=0;i<9;i++) d.Add();
        d.SetBlend(BlendMode.Screen);
        d.ToggleClip();
        d.Layers[9].Pixels[0]=0x80403020;
        Dab(d,Green,.6);
        Assert.Equal(10,d.CachedLayerCount);
        Same(d.Composite(0,0),Screen(d),0);
        d.Dab(.5,.5,2,.9,true);
        Same(d.Composite(0,0),Screen(d),0);
        Assert.Equal(1,d.CachedTileCount);
        d.Commit();Assert.Equal(0,d.CachedTileCount);
    }

    [Fact]
    public void AJ1()
    {
        Near(new(.8f,.6f,.4f),Adjustment.Identity.Apply(LayerKind.Invert,new(.2f,.4f,.6f)));
        var levels=new Adjustment(Black:.2f,White:.8f,Gamma:2);
        Near(new(0,.707107f,1),levels.Apply(LayerKind.Levels,new(.2f,.5f,.8f)));
        Near(Vector3.UnitY,new Adjustment(Hue:120).Apply(LayerKind.HueSaturation,Vector3.UnitX));
        Near(new(.5f),new Adjustment(Saturation:-1).Apply(LayerKind.HueSaturation,Vector3.UnitX));
        Near(new(1,.25f,.25f),new Adjustment(Lightness:.5f).Apply(LayerKind.HueSaturation,new(.5f,0,0)));
    }

    [Fact]
    public void AJ2_AJ3()
    {
        var d=new Document(2,1);
        d.Current.Pixels[0]=Red;var l=d.Current;
        d.Wrap();d.Select(l);d.AddAdjustment(LayerKind.Invert);
        Assert.Equal(0xffffff00u,d.Composite(0,0));Assert.Equal(White,d.Composite(1,0));
        d.Visibility(d.Current);Assert.Equal(Red,d.Composite(0,0));d.Undo();
        d.SetOpacity(d.Current,0);Assert.Equal(Red,d.Composite(0,0));d.Undo();
        d.AddMask();Paint(d,0x808080);
        Same(0xff80807fu,d.Composite(0,0));
        d.RemoveMask();Assert.Null(d.MergeDown());Assert.Equal(0xffffff00u,d.Current.Pixels[0]);
    }

    [Fact]
    public void MergeDownAndUndoEveryMode()
    {
        foreach(var mode in Enum.GetValues<BlendMode>())
        {
            var d=new Document(1,1);
            d.Layers[0].Pixels[0]=0xff998866;
            Paint(d,0x2334ff);
            var upper=d.Current;
            d.SetOpacity(upper,.6);d.SetBlend(mode);d.ToggleClip();d.AddMask();Paint(d,0x808080);
            var original=d.Composite(0,0);
            int count=d.Count;
            Assert.Null(d.MergeDown());
            Assert.Equal(original,d.Composite(0,0));Assert.Equal(count+1,d.Count);
            d.Undo();Assert.Same(upper,d.Current);Assert.Equal(original,d.Composite(0,0));
            Assert.Equal(128,upper.Mask![0]);
        }
    }

    [Fact]
    public void MergeRespectsVisibleBackdrop()
    {
        foreach(var mode in Enum.GetValues<BlendMode>())
        {
            var d=new Document(1,1);
            d.Layers[0].Pixels[0]=0xffb07238;
            d.Current.Pixels[0]=0x80402040;
            d.Add();d.Current.Pixels[0]=0xff40b030;
            d.SetOpacity(d.Current,.6);d.ToggleClip();d.SetBlend(mode);
            d.AddMask();d.Current.Mask![0]=129;
            var before=d.Composite(0,0);
            Assert.Null(d.MergeDown());
            Assert.Equal(before,d.Composite(0,0));
            d.Undo();Assert.Equal(before,d.Composite(0,0));
        }
    }

    [Fact]
    public void RefusedMergeHasNoSideEffects()
    {
        var d=new Document(1,1);
        void Refused()
        {
            var l=d.Current;int n=d.Count;
            Assert.NotNull(d.MergeDown());Assert.Same(l,d.Current);Assert.Equal(n,d.Count);
        }
        d.Select(d.Layers[0]);Refused();
        d.Select(d.Layers[1]);d.Lock(d.Current);Refused();d.Undo();
        d.Visibility(d.Current);Refused();d.Undo();
        d.Wrap();Refused();
        d.Add();Refused();
        d.AddAdjustment(LayerKind.Invert);d.Add();Refused();
    }
}
