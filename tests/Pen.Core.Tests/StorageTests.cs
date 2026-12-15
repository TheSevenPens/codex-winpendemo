using Pen.Core;
using System.IO.Compression;

public sealed class StorageTests:IDisposable
{
    private readonly string root=Directory.CreateTempSubdirectory().FullName;
    public void Dispose()=>Directory.Delete(root,true);
    public static byte[] Write(Document d)
    {
        using var stream=new MemoryStream();d.WriteOra(stream);return stream.ToArray();
    }

    [Fact]
    public void OR1ExactAndDeterministic()
    {
        var d=new Document(19,13,paper:0xff1199aa);
        var ink=d.Current;ink.Pixels[3]=0x80442211;d.SetBlend(BlendMode.Multiply);d.AddMask();ink.Mask![3]=78;
        d.Wrap();d.AddAdjustment(LayerKind.Invert);
        var snapshot=d.Snapshot();var expected=d.Composite(3,0);
        ink.Pixels[3]=0;ink.Mask[3]=0;
        var file=Write(snapshot);
        Assert.Equal("image/openraster"u8.ToArray(),file[38..54]);
        var copy=Document.ReadOra(new MemoryStream(file),1048576,[]);
        Assert.Equal(expected,copy.Composite(3,0));Assert.Equal(78,copy.Layers[1].Mask![3]);
        Assert.Equal(copy.Layers[2],copy.Layers[1].Parent);
        Assert.Equal(file,Write(copy));
        Assert.Throws<IOException>(()=>Document.ReadOra(new MemoryStream(file),1000,[]));
        Assert.Throws<InvalidDataException>(()=>Document.ReadOra(new MemoryStream(file[..^30]),1048576,[]));
    }

    [Fact]
    public void OR10EveryPremultipliedPair()
    {
        var list=new List<uint>();
        for(uint a=0;a<=255;a++)for(uint c=0;c<=a;c++)list.Add(a<<24|c*0x10101);
        using var bytes=new MemoryStream();Png.WritePixels(256,129,bytes,(x,y)=>list.ElementAtOrDefault(y*256+x));
        Assert.Equal(list,Png.Read(bytes.ToArray(),33024).Pixels.Take(list.Count));
    }

    [Fact]
    public void WF1InterruptedAndConflictingSaves()
    {
        var path=Path.Combine(root,"test.ora");File.WriteAllText(path,"old");
        var stamp=AtomicFile.Version(path);
        Assert.Throws<IOException>(()=>AtomicFile.Write(path,stamp,s=>{s.WriteByte(2);throw new IOException();}));
        Assert.Equal("old",File.ReadAllText(path));Assert.Single(Directory.GetFiles(root));
        File.WriteAllText(path,"new version");
        Assert.Throws<IOException>(()=>AtomicFile.Write(path,stamp,s=>s.WriteByte(1)));
        Assert.Equal("new version",File.ReadAllText(path));
        using var guard=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.None);
        Assert.ThrowsAny<IOException>(()=>AtomicFile.Write(path,AtomicFile.Version(path),s=>s.WriteByte(2)));
    }

    [Fact]
    public void WF4LiveInstancesDoNotOfferEachOthersWork()
    {
        using var reader=new RecoveryStore(root);
        string path;
        using(var writer=new RecoveryStore(root))
        {
            path=writer.Allocate("work");AtomicFile.Write(path,null,s=>s.WriteByte(7));
            Assert.Empty(reader.Candidates());
        }
        Assert.Equal(path,Assert.Single(reader.Candidates()));
    }
}
