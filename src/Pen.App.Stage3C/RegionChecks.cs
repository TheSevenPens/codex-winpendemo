using Avalonia;
using Pen.Core;
using System.Diagnostics;
using WinPenKit.Diagnostics;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    private async Task<bool> InjectLasso(SelfTest test,nint hwnd,nint device)
    {
        Region("select");shape=SelectionShape.Lasso;
        UpdateLayout();stream.Reset();
        var o=board.PointToScreen(default);
        int cx=o.X+(int)(board.W/2),cy=o.Y+(int)(board.H/2);
        int vx=GetSystemMetrics(76),vy=GetSystemMetrics(77);
        int revision=Doc.Revision;
        try
        {
            for(int i=0;i<=65;i++)
            {
                var (sin,cos)=Math.SinCos(2*Math.PI*Math.Min(i,64)/64);
                int x=cx+(int)Math.Round(100*cos),y=cy+(int)Math.Round(100*sin);
                var packet=new PointerPacket{Type=3,Kind=3,X=x-vx,Y=y-vy,Mask=15,
                    Pressure=i==65?0u:800u,Flags=0x2002u|(i==0?0x10004u:i==65?0x40000u:0x20004u)};
                if(GetForegroundWindow()!=hwnd || !IsActive || board.PointToScreen(default)!=o ||
                    WindowFromPoint(((long)y<<32)|(uint)x)!=hwnd || !InjectSyntheticPointerInput(device,ref packet,1))return false;
                await Task.Delay(17);
            }
            await Task.Delay(300);
            if(GetForegroundWindow()!=hwnd)return false;
            var p=board.View.Inverse(cx-o.X,cy-o.Y);
            int area=Doc.Selection?.Count(v=>v>=128)??0;
            test.Check("Select.Inject",area is >4800 and <5250 && Doc.Revision==revision &&
                Doc.Selection![(int)p.Y*Doc.Width+(int)p.X]==255 && !regionDown,
                $"synthetic pen circle at 250%, rotated 30°, mirrored, {area} pixels");
            return true;
        }
        finally{Doc.SelectNone();LeaveRegion();}
    }

    private async Task CheckRegions(SelfTest test,bool speed)
    {
        Navigate("fit");Navigate("right");Navigate("h");
        var bounds=board.Bounds;
        var original=Doc.Current;
        Doc.Add();
        var layer=Doc.Current;
        layer.Pixels[0]=0xff000000;
        Array.Fill(layer.Pixels,0xff0000ffu,1500*4000+1650,700);
        RebuildLayers();Flush();
        Region("select");UpdateLayout();
        Point Map(double x,double y)
        {
            var q=board.View.Map(x,y);return new Point(q.X/board.Scale,q.Y/board.Scale);
        }
        shape=SelectionShape.Lasso;
        RegionInput(Map(1600,1200),Phase.Down);
        RegionInput(Map(2400,1200),Phase.Move);RegionInput(Map(2400,1800),Phase.Move);
        RegionInput(Map(1600,1800),Phase.Move);RegionInput(Map(1600,1200),Phase.Up);
        test.Check("Select.Lasso",Doc.Selection!.Count(p=>p>0)==480000 && overlay.HasOutline &&
            board.Bounds==bounds && tools.SelectedId=="select","800 × 600 through a rotated and mirrored view");
        var prior=Doc.Selection;
        bool running=ants.IsEnabled;
        registry["hideOutline"].Run();
        bool hidden=!ants.IsEnabled;
        registry["hideOutline"].Run();
        registry["none"].Run();
        bool idle=!ants.IsEnabled;
        registry["reselect"].Run();
        test.Check("Select.Animation",running && hidden && idle && ants.IsEnabled,
            "animate only a visible selection");
        test.Check("Select.Reselect",Doc.Selection==prior && overlay.HasOutline,"restore last lasso");
        Navigate("fit");
        Region("transform");UpdateLayout();
        test.Check("Transform.Box",floating!=null && !ants.IsEnabled && overlay.Handles().Length==9 && board.Bounds==bounds,
            "corners, edges and rotation handle");
        var revision=Doc.Revision;
        RegionInput(Map(2000,1500),Phase.Down);
        if(speed)
        {
            const int frames=60;
            var timer=Stopwatch.StartNew();
            for(int i=0;i<frames;i++)
            {
                RegionInput(Map(2000+200*Math.Sin(i*.15),1500+i),Phase.Move);
                await NextFrame();
            }
            double ms=timer.Elapsed.TotalMilliseconds/frames;
            test.Check("Transform.Drag",ms<33.34 && Doc.Revision==revision && Doc.Dirty.Count==0,
                $"800 × 600, {frames} frames, {ms:F2} ms per callback including presentation wait");
        }
        RegionInput(Map(3950,1500),Phase.Move);
        bool warned=warning.Text!.Contains("clip");
        RegionInput(Map(2000,1500),Phase.Up);
        LeaveRegion();
        test.Check("Transform.Float",warned && Doc.Revision==revision && Doc.Selection==prior &&
            layer.Pixels[1500*4000+1650]==0xff0000ffu,"outside warning and lossless cancel");
        Region("transform");
        Exact(new(X:20,Angle:90));ApplyTransform();
        test.Check("Transform.Apply",Doc.Revision==revision+1 && Doc.Selection!=prior &&
            layer.Pixels[1200*4000+2019]==0xff0000ffu,"quarter turn and move in one edit");
        Edit(Doc.Undo);
        test.Check("Transform.Undo",Doc.Selection==prior && layer.Pixels[1500*4000+1650]==0xff0000ffu,
            "paint and outline restored");
        if(speed)
        {
            int count=Doc.Dirty.Count;
            var time=Stopwatch.StartNew();
            for(int i=0;i<12;i++)
            {
                overlay.Offset=i%8;overlay.InvalidateVisual();
                await NextFrame();
            }
            test.Check("Select.Overlay",Doc.Dirty.Count==count && overlay.HasOutline,"dash animation dirties no paint tiles");
            var work=new double[80];
            int peak=0;
            int before=Doc.Revision;
            Doc.Begin(0xff00,1,false);
            for(int i=0;i<work.Length;i++)
            {
                await NextFrame();
                time.Restart();
                Doc.Dab(1700+i*7,1450,16);
                peak=Math.Max(peak,Doc.Dirty.Count);
                Flush();
                work[i]=time.Elapsed.TotalMilliseconds;
            }
            Doc.Commit();Flush();
            Array.Sort(work);
            test.Check("Select.Ink",peak<=4 && peak>0 && Doc.Revision==before+1 &&
                layer.Pixels[1450*4000+1700]==0xff00ff00 && work[75]<5,
                $"80 frames with marching ants, p95 {work[75]:F2} ms, peak {peak} dirty tiles");
            Doc.Undo();Flush();
            Doc.SelectNone();UpdateOutline();
            time.Restart();
            var region=Doc.Flood(200,200);
            double wand=time.Elapsed.TotalMilliseconds;
            time.Restart();
            bool filled=Doc.Fill(200,200,0x30a040);
            double fill=time.Elapsed.TotalMilliseconds;
            test.Check("Select.Wand",region[0]==0 && region[^1]==255 && wand<1000,$"4000 × 3000 in {wand:F1} ms");
            test.Check("Fill.Full",filled && layer.Pixels[0]==0xff000000 && layer.Pixels[^1]==0xff30a040 &&
                fill<1000,$"4000 × 3000 with gap closing in {fill:F1} ms");
            Doc.Undo();
        }
        Doc.SelectNone();Doc.Undo();Doc.Select(original);
        RebuildLayers();Flush();UpdateOutline();
    }
}
