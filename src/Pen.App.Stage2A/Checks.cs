using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Pen.Controls;
using Pen.Interaction;
using WinPenKit;
using WinPenKit.Diagnostics;
using System.Text.Json;

namespace Pen.App.Stage2A;

internal sealed partial class PainterWindow
{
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
            var end=colors.TranslatePoint(new Point(colors.Bounds.Width,colors.Bounds.Height),root);
            var actions=layerActions.TranslatePoint(default,root);
            test.Check("Dock."+theme,end is { } corner && corner.Y<=bounds.Bottom && corner.X<=bounds.Left
                && actions is { } top && Math.Abs(top.Y-bounds.Top)<15 && top.X>=bounds.Right
                && layerList.Rows.Count==3 && layerList.Rows.Values.All(r=>r.Bounds.Height is >32 and <46)
                && options.Children.OfType<NumericSetting>().Count(g=>g.Bounds.Height<32)==9,
                $"color ends {end}, layer actions {actions}, canvas {bounds}");
            test.Check("Shell."+theme,board.Bounds==bounds && bounds.Width>0,bounds.ToString());
        }
        var origin=board.PointToScreen(default);
        var view=board.View;
        view.Set(0,0,1,0);
        view.Pan(20-view.X,20-view.Y);
        var patch=new int[300*200];
        for(int i=0;i<patch.Length;i++) patch[i]=unchecked((int)0xff000000) | ((i*314159)&0xffffff);
        board.Upload(0,0,300,200,patch);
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
        board.Upload(0,0,64,64,checker);
        foreach(int zoom in new[]{25,400,100})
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
                if(zoom==25 ? Math.Abs(shade-128)>5 : shade!=(checker[zoom==100 ? (63-x)*64+y : y/4*64+x/4]&255))
                    mismatch++;
            }
            test.Check(zoom==100?"V4":"V5."+zoom,mismatch==0,$"{mismatch} incorrect pixels, first {sample.GetPixel(0,0).R}");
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
        int edits=Doc.Count;
        var color=colors.Children.OfType<ColorValueEditor>().Single();
        var hex=color.GetVisualDescendants().OfType<TextBox>().Single();
        uint initial=painter.Color;
        hex.Text="#f80";
        bool previewOnly=painter.Color==initial;
        color.Commit();
        test.Check("Color.Hex",previewOnly && painter.Color==0x0088ff && hex.Text=="#FF8800" && Doc.Count==edits,
            "local preview and foreground commit without history");
        hex.Text=Pen.Core.ColorHex.Format(initial);
        color.Commit();
        var controls=options.Children.OfType<NumericSetting>().ToArray();
        var low=controls[2].GetVisualDescendants().OfType<Slider>().Single();
        var high=controls[3].GetVisualDescendants().OfType<Slider>().Single();
        high.Value=70;
        low.Value=90;
        test.Check("Numeric.Curve",controls[2].Value==69 && low.Value==69 && painter.Current.Low==.69
            && Doc.Count==edits,"lower bound stops one percent before upper bound without history");
        low.Value=0;
        high.Value=100;
        ToolKey(new Avalonia.Input.KeyEventArgs { Key=Avalonia.Input.Key.E });
        ReleaseKey(Avalonia.Input.Key.E);
        bool tapped=painter.Tool==Pen.Interaction.Tool.Eraser && tools.SelectedId=="Eraser";
        ToolKey(new Avalonia.Input.KeyEventArgs { Key=Avalonia.Input.Key.B });
        ToolKey(new Avalonia.Input.KeyEventArgs { Key=Avalonia.Input.Key.E });
        bool held=painter.Effective==Pen.Interaction.Tool.Eraser && tools.SelectedId=="Eraser";
        Feed(new Pen.Core.Sample { X=2000,Y=1500,Pressure=1,Phase=Pen.Core.Phase.Down },true);
        Feed(new Pen.Core.Sample { Phase=Pen.Core.Phase.Up },true);
        ReleaseKey(Avalonia.Input.Key.E);
        test.Check("Keys.E",tapped && held && tools.SelectedId=="Round" && painter.Tool==Pen.Interaction.Tool.Round,"tap, B, temporary erasing stroke");
        test.Check("Tools.Reuse",controls.SequenceEqual(options.Children.OfType<NumericSetting>()),
            "switching tools retains the numeric controls");
        if(args.Contains("--inject") && !await Inject(test,handle))
        {
            test.Skip("inject","foreground or injection target unavailable");
            test.Emit();
            return 2;
        }
        if(args.Contains("--speed") || args.Contains("--sustain"))
            Pen.Replay.SustainedInput.EnvironmentInfo(test,RenderScaling);
        if(args.Contains("--speed")) await Measure(test);
        if(args.Contains("--sustain")) await Sustain(test);
        CheckBrushFields(test,controls);
        int code=test.AllPassed?0:1;
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"selftest.json"),JsonSerializer.Serialize(new { code,results=test.Format() }));
        test.Emit();
        return code;
    }

    private void CheckBrushFields(SelfTest test,NumericSetting[] controls)
    {
        // Run after timing so these extra edits cannot warm up the first measured stroke.
        var round=painter.Options[Tool.Round]=new Settings { Size=16, High=.8 };
        var eraser=painter.Options[Tool.Eraser]=new Settings { Size=40, High=.4, EndTaper=true };
        Choose(Tool.Round);
        var editor=controls[0].GetVisualDescendants().OfType<TextBox>().Single();
        editor.Text="27";
        bool preview=round.Size==27 && controls[0].IsEditing;
        Choose(Tool.Eraser);
        test.Check("Tools.CancelPreview", preview && round.Size==16 && eraser.Size==40 &&
            !controls[0].IsEditing && controls[0].Value==40 && endTaper.IsChecked==true,
            "switch cancels the old preview and displays eraser settings");

        var low=controls[2].GetVisualDescendants().OfType<Slider>().Single();
        low.Value=90;
        ToolKey(new Avalonia.Input.KeyEventArgs { Key=Avalonia.Input.Key.OemCloseBrackets });
        bool resized=eraser.Size>40 && controls[0].Value==eraser.Size && board.Radius==eraser.Size/2;
        Choose(Tool.Round);
        test.Check("Tools.Independent", resized && eraser.Low==.39 && round.Low==0 &&
            controls[0].Value==16 && low.Value==0 && endTaper.IsChecked==false &&
            controls.SequenceEqual(options.Children.OfType<NumericSetting>()),
            "bracket resize and constrained edits affect only the selected tool");
    }
}
