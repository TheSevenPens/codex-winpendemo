using Pen.Core;
using Pen.Replay;

public class RecordingTests
{
    [Fact]
    public void R1()
    {
        TraceRow[] rows = [new(1.123456789,-7.6,.0123456789,100.25,-2.45,8.9,316.35,32,"d","pen"),
            new(10,1,.95,100.375,6,-8,12,1,"m","mouse")];
        using var file = new MemoryStream();
        TraceRow.Save(file,rows);
        file.Position=0;
        Assert.Equal(rows,TraceRow.Load(file));
    }

    private static Sample[] Read(string name)
    {
        var recording = Recording.Load(Path.Combine(AppContext.BaseDirectory,"recordings",name+".csv"));
        var stream = new PenStream();
        return recording.Fit(900,600).Select(p=>stream.Convert(p,recording.Maximum,p.DesktopX,p.DesktopY)).ToArray();
    }

    [Fact]
    public void B4()
    {
        var a = new Ink(new(900,600));
        var b = new Ink(new(900,600));
        var samples = Read("slow-second-point");
        Assert.Equal(30000,samples[1].Microseconds);
        for (int i=0; i<samples.Length; i++)
        {
            a.Feed(samples[i]);
            b.Feed(samples[i] with { Microseconds=i*5000 });
        }
        Assert.True(a.Display.Pixels.AsSpan().SequenceEqual(b.Display.Pixels));
    }

    [Fact]
    public void B5()
    {
        var sizes = new List<double>();
        var ink = new Ink(new(900,600)) { Observe=(_,shape)=>sizes.Add(shape.Major) };
        foreach (var p in Read("low-pressure-noise")) ink.Feed(p);
        Assert.True(sizes.Count>10 && sizes.Min()>=2.4-1e-9);
    }

    [Fact]
    public void R2_B6()
    {
        var centres = new List<int>();
        var s = new Surface(900,600);
        var ink = new Ink(s) { Observe=(p,_)=>centres.Add((int)p.Y*900+(int)p.X) };
        var samples = Read("wmpointer-hardware-stroke");
        Assert.True(samples.Length>100);
        Assert.Equal(4/1024d,samples[0].Pressure);
        foreach (var p in samples)
        {
            Assert.InRange(p.Pressure,0,1);
            ink.Feed(p);
        }
        var seen = new bool[s.Pixels.Length];
        var queue = new Queue<int>();
        queue.Enqueue(centres[0]);
        while (queue.TryDequeue(out int i))
        {
            if (i<0 || i>=seen.Length || seen[i] || s.Pixels[i].W<.5) continue;
            seen[i]=true;
            queue.Enqueue(i-1); queue.Enqueue(i+1); queue.Enqueue(i-900); queue.Enqueue(i+900);
        }
        Assert.True(centres.Count>100 && centres.All(i=>seen[i]));
    }
}
