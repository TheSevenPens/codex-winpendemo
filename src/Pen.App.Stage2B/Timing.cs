using Avalonia;
using System.Diagnostics;
using WinPenKit.Diagnostics;
using Pen.Core;
using Pen.Interaction;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    private Task NextFrame()
    {
        var t=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        RequestAnimationFrame(_=>t.SetResult());
        return t.Task;
    }

    private async Task Sustain(SelfTest test)
    {
        Navigate("fit");
        painter.Tool = Tool.Round;
        painter.Options[Tool.Round] = new Settings { Size = 16 };
        board.Radius = 8;
        int before = Doc.Count;
        await NextFrame();
        var history = new Pen.Replay.StrokeHistory(before);
        void Send(Sample sample)
        {
            var pos = board.View.Map(sample.X * Doc.Width, sample.Y * Doc.Height);
            board.CursorPoint = new Point(pos.X / board.Scale, pos.Y / board.Scale);
            Feed(board.View.Transform(sample with { X = pos.X, Y = pos.Y }), true);
            board.InvalidateVisual();
            if (sample.Phase is Phase.Down or Phase.Up)
                history.AfterFeed(sample.Phase, Doc.Active, Doc.Count);
        }
        Deactivated += history.OnDeactivated;
        try
        {
            await Pen.Replay.SustainedInput.Run(test, RequestAnimationFrame, Send, Flush,
                renderEnd: () => board.LastRenderEnd);
        }
        finally { Deactivated -= history.OnDeactivated; }
        test.Check("Sustain.Ink", history.Passed && !Doc.Active && Doc.Count == before + 3,
            $"history {before} to {Doc.Count}, active {Doc.Active}, {history.Details()}");
    }

    private async Task CheckSprayFrames(SelfTest test)
    {
        // Hold the deposit clock still to reproduce a callback between two dabs.
        painter.Tool = Tool.Airbrush;
        painter.Options[Tool.Airbrush] = new Settings { Spray = true, Rate = 0 };
        Process(new Sample { X = 2000, Y = 1500, Pressure = 1, Phase = Phase.Down });
        Flush();
        await NextFrame();
        await NextFrame();
        var pixel = Doc.Composite(2000,1500,false);
        long before = board.LastRenderEnd;
        Flush();
        await NextFrame();
        await NextFrame();
        test.Check("Spray.BetweenDabs", painter.Spraying && board.LastRenderEnd > before &&
            Doc.Composite(2000,1500,false) == pixel && Doc.Dirty.Count == 0,
            "canvas redraw between deposits without changing ink");
        Process(new Sample { Phase = Phase.Up });
        Flush();
        await NextFrame();
        await NextFrame();
        before = board.LastRenderEnd;
        Flush();
        await NextFrame();
        await NextFrame();
        test.Check("Spray.Stopped", !painter.Spraying && board.LastRenderEnd == before,
            "no spray redraw after lift");
    }

    private async Task Measure(SelfTest test)
    {
        var small=new Document(2048,2048);
        small.Begin(0xff,1,false);
        for(int i=0;i<2048;i+=3) small.Dab(i,i,32);
        long clock=Stopwatch.GetTimestamp();
        small.Commit();
        double commit=Stopwatch.GetElapsedTime(clock).TotalMilliseconds;
        clock=Stopwatch.GetTimestamp();
        long sum=0;
        for(int y=0;y<4;y++)
        for(int x=0;x<4;x++) if(small.RenderTile(y*small.Columns+x,buffer)) sum++;
        test.Check("PF6",sum>0,$"compose {Stopwatch.GetElapsedTime(clock).TotalMilliseconds:F3} ms, commit {commit:F3} ms");
        Flush();
        Doc.Begin(0,1,false);
        Doc.Dab(30,30,8);
        Doc.Commit();
        int dirty=Doc.Dirty.Count;
        clock=Stopwatch.GetTimestamp();
        Flush();
        double change=Stopwatch.GetElapsedTime(clock).TotalMilliseconds;
        clock=Stopwatch.GetTimestamp();
        Navigate("fit");
        test.Check("PF7",dirty==1 && Doc.Dirty.Count==0,$"one tile {change:F3} ms, view invalidation {Stopwatch.GetElapsedTime(clock).TotalMilliseconds:F3} ms");
        string[] modes=Environment.GetCommandLineArgs().Contains("--stress-only")?["Stress"]:["Stress","Thumb","Off","Import"];
#if STAGE3A
        if(Environment.GetCommandLineArgs().Contains("--depth-only")) modes=["Depth"];
        else if(modes.Length>1) modes=[..modes,"Depth"];
#endif
#if STAGE3B
        string[] extra=["Moving","Textured","Radial24","Radial64"];
        if(Environment.GetCommandLineArgs().Contains("--brush-only"))modes=extra;
        else if(modes.Length>1)modes=[..extra,..modes];
#endif
        foreach(string mode in modes)
        {
        showThumbs=mode!="Off";
#if STAGE3A
        if(mode=="Depth")
        {
            PrepareDepth();
            RebuildLayers();
            Flush();
            await NextFrame();
        }
#endif
#if STAGE3B
        if(mode=="Moving")
        {
            Doc.Add();
            for(int y=0;y<Doc.Height;y++)
            for(int x=0;x<Doc.Width;x++)
                Doc.Current.Pixels[y*Doc.Width+x]=(x/64+y/64)%2==0?0xff5030e0u:0xffdf8040u;
            RebuildLayers();Flush();await NextFrame();
        }
#endif
        if(mode=="Import")
        {
            var file=Path.Combine(AppContext.BaseDirectory,"large.png");
            SaveImage(file,true);
            var old=Doc.Current;
            var background=Decode(file,Doc.Width,Doc.Height);
            File.Delete(file);
            Doc.Add(background);Doc.Move(background,0);Doc.Select(old);
            RebuildLayers();Flush();await NextFrame();
        }
        Tool[] brushes=mode switch {
            "Moving"=>[Tool.Smudge,Tool.Blender],
            "Textured" or "Radial24" or "Radial64"=>[Tool.Round],
            _=>[Tool.Round,Tool.Eraser,Tool.Airbrush,Tool.Pencil]};
        bool radial=mode.StartsWith("Radial");
        bool extraMode=radial || mode is "Moving" or "Textured";
        foreach(var tool in brushes)
        {
            painter.Tool=tool;
            foreach(int percent in extraMode?new[]{300}:mode!="Stress"?new[]{0,200}:tool==Tool.Pencil?new[]{300,301}:tool==Tool.Airbrush?new[]{300,302}:new[]{300})
            {
                Navigate("fit");
                bool stress=percent>=300,still=percent==302;
                if(percent==200) board.View.Set(board.W/2,board.H/2,2);
                board.Refresh();
                var s=painter.Current;
                s.Size=stress ? 300 : new Painter(small).Options[tool].Size;
                s.Position=stress ? .85 : 0;
                s.EndTaper=stress && !still;s.Spray=still;
                s.Taper=stress && !still?450:0;
                if(extraMode)
                {
                    if(mode=="Textured"){s.Tip=Tip.TexturedRound;s.Texture=.45;}
                    if(radial)
                    {
                        painter.Symmetry=Symmetry.Radial;painter.Copies=12;
                        s.Size=mode=="Radial24"?24:64;
                        s.EndTaper=false;s.Taper=0;
                    }
                }
                int peakDirty=0;
                int frames=stress?240:100;
                var work=new double[frames];
                var trace=Pen.Replay.CallbackTrace.Create();
                long previous=0;
                var intervals = new Pen.Replay.FrameIntervals();
                TimeSpan priorTick=default;
                int priorGC=GC.CollectionCount(0);
                var finished=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                int i=0,sample=0,revision=Doc.Revision;
                bool continuous=true;
                var elapsed=new double[frames];
                long first=0;
                void Frame(TimeSpan time)
                {
                    long start=Stopwatch.GetTimestamp();
                    trace?.Mark(start);
                    int collections=GC.CollectionCount(0);
                    if(previous!=0)
                    {
                        double gap=Stopwatch.GetElapsedTime(previous,start).TotalMilliseconds;
                        intervals.Record(gap, work[i-1], collections-priorGC, (time-priorTick).TotalMilliseconds,
                            board.LastRenderEnd >= previous ? Stopwatch.GetElapsedTime(previous, board.LastRenderEnd).TotalMilliseconds : null);
                    }
                    priorTick=time;
                    priorGC=collections;
                    previous=start;
                    if(first==0) first=start;
                    elapsed[i]=Stopwatch.GetElapsedTime(first,start).TotalSeconds;
                    int due=stress ? Math.Min(frames,Math.Max(sample/3+1,(int)(elapsed[i]*60)+1))*3 : sample+3;
                    while(sample<due)
                    {
                        double t=sample/(frames*3d-1);
                        double x=stress?2000+1600*Math.Sin(4*Math.PI*t):400+3200*t;
                        double y=stress?1500+1100*Math.Sin(8*Math.PI*t):350+2300*t+200*Math.Sin(10*t);
                        if(radial){x=2000+1350*Math.Cos(2*Math.PI*t);y=1500+1350*Math.Sin(2*Math.PI*t);}
                        var pt=board.View.Map(x,y);
                        if(still && sample!=0) {sample++;continue;}
                        Feed(board.View.Transform(new Sample { X=pt.X,Y=pt.Y,Pressure=1,TiltX=percent==301?0:65,
                            Phase=sample==0?Phase.Down:Phase.Move,Microseconds=sample++*5556L }),true);
                    }
                    continuous&=Doc.Active;
                    peakDirty=Math.Max(peakDirty,Doc.Dirty.Count);
                    Flush();
                    work[i]=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                    i++;
                    if(sample<frames*3) RequestAnimationFrame(Frame);
                    else finished.SetResult();
                }
                RequestAnimationFrame(Frame);
                await finished.Task;
                await NextFrame();
#if STAGE3A
                if(mode=="Depth")test.Check($"Depth.Cache.{percent}.{tool}",Doc.CachedLayerCount>=8 && Doc.CachedTileCount>0,
                    $"{Doc.CachedLayerCount} preceding nodes cached on {Doc.CachedTileCount} tiles");
#endif
                clock=Stopwatch.GetTimestamp();
                Feed(new Sample { Phase=Phase.Up },true);
                Flush();
                double lift=Stopwatch.GetElapsedTime(clock).TotalMilliseconds;
                double[] averages=Enumerable.Range(0,i).GroupBy(k=>Math.Min(3,(int)elapsed[k])).Select(g=>g.Average(k=>work[k])).ToArray();
                Array.Sort(work,0,i);
                double p95=work[(int)Math.Ceiling(i*.95)-1];
                string id=stress?(still?"PF8.Held":percent==301?"PF8.Upright":"PF8"):mode+(percent==200?"200":"Fit");
                if(extraMode)
                {
                    id=radial?"PF9."+mode:"PF8."+mode;
                    painter.Symmetry=Symmetry.Off;
                    painter.Options[tool]=new Painter(small).Options[tool];
                }
                if(radial)test.Check(id+".Tiles",peakDirty>0 && peakDirty<400,$"peak {peakDirty} dirty tiles of 2961");
                trace?.Save(id+"."+tool);
                // A canceled stroke otherwise looks like exceptionally cheap painting.
                bool committed=continuous && !Doc.Active && Doc.Revision==revision+1 && Doc.TouchedTiles>0;
                test.Check(id+"."+tool,committed && (stress ? averages.All(x=>x<16.7) && lift<150 && (still || radial || Doc.RedrawnTiles<Doc.TouchedTiles) : p95<5),
                    $"{i} frames in {elapsed[i-1]:F2}s, avg {string.Join("/",averages.Select(x=>x.ToString("F2")))}, p95 {p95:F2}, up {lift:F2}, drops {intervals.Drops}, max gap {intervals.MaximumMs:F2} ms, redraw {Doc.RedrawnTiles}/{Doc.TouchedTiles}, committed {committed}, gaps [{intervals.Details()}]");
            }
        }
        }
    }
}
