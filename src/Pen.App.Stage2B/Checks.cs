using Avalonia.VisualTree;
using Avalonia;
using Avalonia.Controls;
using WinPenKit;
using WinPenKit.Diagnostics;
using System.Text.Json;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    private async Task CheckWheel(SelfTest test)
    {
        var original = (palette.Hue, palette.Saturation, palette.Value);
        int edits = Doc.Count;
        System.Drawing.Color Sample(double x, double y)
        {
            var point = wheel.PointToScreen(new Point(x, y));
            using var pixel = new System.Drawing.Bitmap(1, 1);
            using (var graphics = System.Drawing.Graphics.FromImage(pixel))
                graphics.CopyFromScreen(point.X, point.Y, 0, 0, pixel.Size);
            return pixel.GetPixel(0, 0);
        }
        try
        {
            palette.RGB = 0x0000ff;
            RefreshColors();
            await Task.Delay(180);
            var red = Sample(141, 91);
            palette.RGB = 0x00ff00;
            RefreshColors();
            await Task.Delay(180);
            var green = Sample(141, 91);
            var top = Sample(91, 9);
            var bottom = Sample(91, 173);
            test.Check("Color.Wheel", red.R > 200 && red.G < 50 && red.B < 50 &&
                green.G > 200 && green.R < 50 && green.B < 50 &&
                top.R > 230 && top.G > 230 && top.B < 25 &&
                bottom.B > 230 && bottom.R < 25 && bottom.G < 25 && edits == Doc.Count,
                $"triangle {red} to {green}, ring {top} / {bottom}");
        }
        finally
        {
            (palette.Hue, palette.Saturation, palette.Value) = original;
            RefreshColors();
        }
    }

    internal async Task<int> Check(string[] args)
    {
        var test=new SelfTest { AppName=typeof(PainterWindow).Namespace! };
        Activate();
        await Task.Delay(650);
        if(!IsActive) return 2;
        var handle=TryGetPlatformHandle()!.Handle;
        test.CheckDpiAwareness();
        test.CheckWindowPlacement(handle);
        test.CheckGestureQuery(handle);
        test.ReportScale(RenderScaling);
        int replay=Array.IndexOf(args,"--replay");
        if(replay>=0)
        {
            await Playback(test,args.ElementAtOrDefault(replay+1));
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"replay.json"),JsonSerializer.Serialize(new {results=test.Format()}));
            test.Emit();
            return test.AllPassed?0:1;
        }
        // Keep screen probes clear of overlapping windows until the last capture.
        Topmost=true;
        var bounds=board.Bounds;
        var message=status.Text;
        var angle=viewControls.GetVisualDescendants().OfType<TextBox>().Single();
        var viewButtons=viewControls.GetVisualDescendants().OfType<Pen.Controls.ToolButton>().ToDictionary(b=>b.Id);
        test.Check("View.Layout",viewButtons.Count==9 && viewControls.Bounds.Height<=28 &&
            viewControls.Bounds.Width>0 && viewControls.TranslatePoint(new Point(viewControls.Bounds.Width,0),root) is { } endOfBar
            && endOfBar.X<=root.Bounds.Width, $"view controls {viewControls.Bounds}");
        var anglePosition=angle.TranslatePoint(default,root);
        status.Text=new string('W',300);
        UpdateLayout();
        test.Check("Status.Layout",board.Bounds==bounds && anglePosition!=null && angle.TranslatePoint(default,root)==anglePosition
            && Math.Abs(status.Bounds.Height-34)*RenderScaling<=1.001 && status.Bounds.Top>=bounds.Bottom-.5,
            $"footer {status.Bounds}, angle {anglePosition}");
        status.Text=message;
        UpdateLayout();
        foreach(string theme in new[]{"Light","Dark","System"})
        {
            ApplyTheme(theme,false);
            foreach(var section in sections)
            {
                section.Toggle();UpdateLayout();
                if(board.Bounds!=bounds) test.Check("Shell",false,"fold moved canvas");
                section.Toggle();
            }
            UpdateLayout();
            var last=favorites.TranslatePoint(new Point(favorites.Bounds.Width,favorites.Bounds.Height),root);
            var actions=layerActions.TranslatePoint(default,root);
            test.Check("Dock."+theme,last is { } corner && corner.Y<=bounds.Bottom && corner.X<=bounds.Left
                && actions is { } top && Math.Abs(top.Y-bounds.Top)<15 && top.X>=bounds.Right
                && layerList.Rows.Values.All(r=>r.Bounds.Height is >32 and <46)
                && favorites.Children.Count==8 && favorites.Children.All(b=>b.Bounds.Width>=23 && b.Bounds.Height>=24)
                && rgb.All(n=>n.Bounds.Width>=46 && !n.ShowButtonSpinner),
                $"favorites end {last}, layer actions {actions}, canvas {bounds}");
            test.Check("Shell."+theme,board.Bounds==bounds && bounds.Width>0,bounds.ToString());
        }
        await CheckWheel(test);
        var origin=board.PointToScreen(default);
        var view=board.View;
        view.Set(0,0,1,0);
        view.Pan(20-view.X,20-view.Y);
        var patch=new int[300*200];
        for(int i=0;i<patch.Length;i++) patch[i]=unchecked((int)0xff000000) | ((i*314159)&0xffffff);
        // Use the same partial uploads as the painter at both display resolutions.
        var block = new int[64*64];
        for(int y=0;y<200;y+=64)
        for(int x=0;x<300;x+=64)
        {
            int w=Math.Min(64,300-x), h=Math.Min(64,200-y);
            for(int j=0;j<h;j++) Array.Copy(patch,(y+j)*300+x,block,j*w,w);
            board.UpdateRegion(x,y,w,h,block,true);
        }
        board.FinishUpdates();
        board.Refresh();
        await Task.Delay(250);
        using var bitmap=new System.Drawing.Bitmap(300,200);
        using(var g=System.Drawing.Graphics.FromImage(bitmap)) g.CopyFromScreen(origin.X+20,origin.Y+20,0,0,bitmap.Size);
        int bad=0;
        for(int i=0;i<patch.Length;i++)
            if(bitmap.GetPixel(i%300,i/300).ToArgb()!=patch[i]) bad++;
        test.Check("V9",bad==0,$"{bad} incorrect pixels");
        board.Dispose();
        int[] checker = Enumerable.Range(0,4096).Select(i=>((i/64+i)%2==0 ? -1 : unchecked((int)0xff000000))).ToArray();
        board.UpdateRegion(0,0,64,64,checker,true);
        board.FinishUpdates();
        foreach(int zoom in new[]{25,50,400,100})
        {
            view.Set(0,0,zoom/100d,zoom==100?90:0);
            view.Pan((zoom==100?84:20)-view.X,20-view.Y);
            board.Refresh();
            await Task.Delay(180);
            int size=64*zoom/100;
            using var sample=new System.Drawing.Bitmap(size,size);
            using(var g=System.Drawing.Graphics.FromImage(sample)) g.CopyFromScreen(origin.X+20,origin.Y+20,0,0,sample.Size);
            int mismatch=0;
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                int shade=sample.GetPixel(x,y).R;
                if(zoom<=50 ? Math.Abs(shade-128)>5 : shade!=(checker[zoom==100 ? (63-x)*64+y : y/4*64+x/4]&255))
                    mismatch++;
            }
            test.Check(zoom==100?"V4":"V5."+zoom,mismatch==0,$"{mismatch} incorrect pixels, first {sample.GetPixel(0,0).R}");
        }
        board.Dispose();
        // A solid patch straddling four display tiles must stay solid at fractional zoom.
        int[] black=Enumerable.Repeat(unchecked((int)0xff000000),64*64).ToArray();
        for(int y=768;y<1280;y+=64)
        for(int x=768;x<1280;x+=64) board.UpdateRegion(x,y,64,64,black,true);
        board.FinishUpdates();
        foreach(var (zoom,rotation) in new[]{(.25,0),(1d/3,0),(.42,0),(2d/3,0),(.5,30),(2d,0)})
        {
            view.Set(0,0,zoom,rotation);
            var seam=view.Map(1024,1024);
            view.Pan(150.35-seam.X,150.65-seam.Y);
            board.Refresh();
            await Task.Delay(200);
            using var sample=new System.Drawing.Bitmap(80,80);
            using(var g=System.Drawing.Graphics.FromImage(sample)) g.CopyFromScreen(origin.X+110,origin.Y+110,0,0,sample.Size);
            int light=0;
            for(int y=0;y<80;y++)
            for(int x=0;x<80;x++)
                if(sample.GetPixel(x,y).R>0) light++;
            test.Check($"TileSeam.{zoom:F2}.{rotation}",light==0,$"{light} nonblack pixels");
        }
        board.Dispose();

        // Change the partial bottom-right region at full zoom, then verify that
        // the cached copy shows both the change and subsequent clear.
        foreach (bool ink in new[] { true, false })
        {
            view.Set(0,0,2,0);
            Array.Fill(block,ink ? unchecked((int)0xff1265af) : -1);
            board.UpdateRegion(3968,2944,32,56,block,ink);
            board.FinishUpdates();
            view.Set(0,0,.5,0);
            var centre=view.Map(3984,2972);
            view.Pan(120-centre.X,120-centre.Y);
            board.Refresh();
            await Task.Delay(180);
            using var corner=new System.Drawing.Bitmap(8,8);
            using(var g=System.Drawing.Graphics.FromImage(corner))
                g.CopyFromScreen(origin.X+116,origin.Y+116,0,0,corner.Size);
            int wrong=0;
            for(int y=0;y<8;y++)
            for(int x=0;x<8;x++) if(corner.GetPixel(x,y).ToArgb()!=block[0]) wrong++;
            test.Check(ink ? "Fit.Partial" : "Fit.Clear", wrong==0,$"{wrong} incorrect pixels");
        }
        board.Dispose();
        foreach(var key in new[]{"fit","actual","out","in","left","right","reset","h","v"})
        {
            viewButtons[key].RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            double targetX=board.W/2+30,targetY=board.H/2-32;
            var doc=view.Inverse(targetX,targetY);
            var point=new PenPoint { DesktopX=origin.X+targetX,DesktopY=origin.Y+targetY,Pressure=512,Source=session.Api };
            Receive(point,1024);
            Receive(point with { Pressure=0 },1024);
            Flush();
            await Task.Delay(100);
            using var mark=new System.Drawing.Bitmap(13,13);
            using(var g=System.Drawing.Graphics.FromImage(mark)) g.CopyFromScreen(origin.X+(int)targetX-6,origin.Y+(int)targetY-6,0,0,mark.Size);
            bool hit=Enumerable.Range(0,169).Any(i=>mark.GetPixel(i%13,i/13).R<230);
            var centre=view.Map(doc.X,doc.Y);
            test.Check("View."+key,hit && double.Hypot(centre.X-targetX,centre.Y-targetY)<1e-6,$"{view.Zoom:P0}, {view.Angle}°");
        }
        Topmost=false;
        ToolKey(new Avalonia.Input.KeyEventArgs { Key=Avalonia.Input.Key.E });
        ReleaseKey(Avalonia.Input.Key.E);
        bool tapped=painter.Tool==Pen.Interaction.Tool.Eraser && brushTypes.SelectedId=="eraser" && !modes.IsVisible;
        ToolKey(new Avalonia.Input.KeyEventArgs { Key=Avalonia.Input.Key.B });
        ToolKey(new Avalonia.Input.KeyEventArgs { Key=Avalonia.Input.Key.E });
        bool held=painter.Effective==Pen.Interaction.Tool.Eraser;
        Feed(new Pen.Core.Sample { X=2000,Y=1500,Pressure=1,Phase=Pen.Core.Phase.Down },true);
        Feed(new Pen.Core.Sample { Phase=Pen.Core.Phase.Up },true);
        ReleaseKey(Avalonia.Input.Key.E);
        test.Check("Keys.E",tapped && held && brushTypes.SelectedId=="round" && modes.IsVisible && painter.Tool==Pen.Interaction.Tool.Round,"tap, B, temporary erasing stroke");
        var timer=System.Diagnostics.Stopwatch.StartNew();
        byte[]? first=null;
        uint picked=Doc.Composite(2000,1500);
        foreach(var theme in new[]{"Light","Dark","System"})
        {
            ApplyTheme(theme,false);
            using var png=new MemoryStream();
            Pen.Core.Png.Write(Doc,png,false);
            first??=png.ToArray();
            painter.Pick(2000,1500);
            test.Check("Export."+theme,first.SequenceEqual(png.ToArray()) && painter.Color==(picked&0xffffff),$"{png.Length} bytes, {timer.ElapsedMilliseconds} ms");
            timer.Restart();
        }
        painter.Color=palette.RGB;
        await Workflow(test);
#if STAGE3B
        CheckBrushControls(test);
#if STAGE3C
        await CheckRegions(test,args.Contains("--speed"));
#if STAGE4A
        await CheckPages(test);
#if STAGE4B
        await CheckStorage(test);
#if STAGE5A
        await CheckVectors(test);
#endif
#endif
#endif
#endif
#endif
        if(args.Contains("--inject") && !await Inject(test,handle))
        {
            test.Skip("inject","foreground or injection target unavailable");
            test.Emit();
            return 2;
        }
        if(args.Contains("--speed") || args.Contains("--sustain"))
            Pen.Replay.SustainedInput.EnvironmentInfo(test,RenderScaling);
        if(args.Contains("--speed") && !args.Contains("--regions-only")) await Measure(test);
        if(args.Contains("--sustain")) await Sustain(test);
        await CheckSprayFrames(test);
#if STAGE3A
        await CheckDepth(test);
#if STAGE4A
        if(args.Contains("--speed"))CheckSwitchTime(test);
#if STAGE5A
        if(args.Contains("--speed"))MeasureVectorErase(test);
#if STAGE5B
        if(args.Contains("--speed"))MeasureRestyle(test);
#endif
#endif
#endif
#endif
        int code=test.AllPassed?0:1;
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"selftest.json"),JsonSerializer.Serialize(new { code,results=test.Format() }));
        test.Emit();
        return code;
    }
}
