using Pen.Core;
using Pen.Interaction;
using Pen.Replay;

public class HistoryTests(Xunit.ITestOutputHelper log)
{
    private sealed record State(uint[][] Pixels,string Properties);
    private static State Snapshot(Document d) => new(d.Layers.Select(l=>l.Pixels.ToArray()).ToArray(),
        string.Join("|",d.Layers.Select(l=>$"{l.Name},{l.Visible},{l.Opacity},{l.Locked},{l.AlphaLock},{l==d.Current}")));

    private static void Verify(Document d,State expected)
    {
        var actual=Snapshot(d);
        Assert.Equal(expected.Properties,actual.Properties);
        Assert.All(expected.Pixels.Zip(actual.Pixels),pair=>Assert.True(pair.First.AsSpan().SequenceEqual(pair.Second)));
    }

    [Theory]
    [InlineData(512)]
    [InlineData(24)]
    public void LongSession(int mb)
    {
        var d=new Document(budget:mb*1048576L);
        var painter=new Painter(d);
        var strokes=new List<List<Sample>>();
        foreach(string file in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory,"history")).Order())
        {
            var trace=Recording.Load(file);
            var stream=new PenStream();
            foreach(var p in trace.Points)
            {
                var s=stream.Convert(p,trace.Maximum,p.DesktopX,p.DesktopY);
                if(s.Phase==Phase.Down) strokes.Add([]);
                if(s.Phase!=Phase.Hover) strokes[^1].Add(s);
            }
        }
        Assert.Equal(50,strokes.Count);
        long peak=0;
        State? checkpoint=null;
        for(int round=0;round<4;round++)
        {
            if(round!=0) d.SetOpacity(d.Current,1-round*.1);
            if(round==3) checkpoint=Snapshot(d);
            for(int i=0;i<50;i++)
            {
                var points=strokes[i];
                double x=points.Min(p=>p.X),y=points.Min(p=>p.Y);
                double factor=260/Math.Max(1,Math.Max(points.Max(p=>p.X)-x,points.Max(p=>p.Y)-y));
                painter.Color=(uint)(0x3311+round*271+i*159);
                for(int k=0;k<points.Count;k++)
                {
                    var p=points[k];
                    double u=(p.X-x)*factor,v=(p.Y-y)*factor;
                    double f=(double)k/(points.Count-1);
                    if(i%15==0) { u+=3400*f;v+=2500*f; }
                    else { u+=(i*349+round*257)%3500;v+=(i*997+round*331)%2600; }
                    painter.Feed(p with { X=50+u,Y=50+v });
                }
                peak=Math.Max(peak,d.Bytes);
            }
        }
        log.WriteLine($"budget {mb} MiB, peak {peak} bytes, kept {d.Count}, dropped {d.Dropped}");
        Assert.True(peak<=d.Budget && d.Count>=50 && (mb==512 || d.Dropped>0));
        var final=Snapshot(d);
        for(int i=0;i<50;i++) d.Undo();
        Verify(d,checkpoint!);
        for(int i=0;i<50;i++) d.Redo();
        Verify(d,final);
    }
}
