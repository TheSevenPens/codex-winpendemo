using Avalonia;
using Avalonia.Controls;
using Pen.Controls;
using Avalonia.Layout;
using Pen.Core;
using Pen.Interaction;
using Pen.Replay;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    private readonly SettingsPanel settingsPanel=new() { Width=264,HorizontalAlignment=HorizontalAlignment.Left };
    private readonly BrushPreview strip=new();
    private PressureCurveEditor? curve;
    private Tool shownTool;
    private static readonly Lazy<Sample[]> ramp=new(()=>
    {
        var r=Recording.Load(Path.Combine(AppContext.BaseDirectory,"preview.json"));
        uint max=r.Points.Max(q=>q.Pressure);
        int peak=Array.FindIndex(r.Points,p=>p.Pressure==max);
        int start=peak;
        while(start>0 && r.Points[start-1].Pressure>0) start--;
        var run=r.Points[start..(peak+1)];
        return run.Select((p,i)=>new Sample { X=10+200d*i/Math.Max(1,run.Length-1),Y=40+10*Math.Sin(6d*i/run.Length),
            TiltX=p.TiltX,TiltY=p.TiltY,Pressure=(double)p.Pressure/r.Points[peak].Pressure,
            Phase=i==0?Phase.Down:Phase.Move,Microseconds=p.TimestampMicroseconds }).ToArray();
    });

    private void Preview()=>strip.Update(painter.Tool,painter.Current,painter.Color,
#if STAGE3B
        dynamicRamp.Value);
#else
        ramp.Value);
#endif

    private void ShowSettings()
    {
        curve?.Cancel();
        shownTool=painter.Tool;
        var body=new StackPanel {Spacing=4};
        var settings=painter.Current;
        curve=new PressureCurveEditor(settings);
        var endpoints=new TextBlock {VerticalAlignment=VerticalAlignment.Center};
        void Label()=>endpoints.Text=$"Pressure {settings.Low:P0} – {settings.High:P0}";
        Label();
        curve.Changed+=()=>
        {
            if(settings!=painter.Current) return;
            Label();
            if(editorNumbers.TryGetValue("Bend",out var field)) field.Value=settings.Bend*100;
            if(dockNumbers.TryGetValue("Bend",out var peer)) peer.Value=settings.Bend*100;
            Preview();
        };
        var reset=ButtonFor("Reset","Reset pressure curve",curve.Reset);
        DockPanel.SetDock(reset,Dock.Right);
        body.Children.Add(new DockPanel { Children={reset,endpoints} });
        body.Children.Add(curve);
        DrawSettings(body,true);
        settingsPanel.Open(shownTool+" settings",strip,body);
        Preview();
    }

    private bool GuardPanel(Phase phase,Point position,bool inside) =>
        settingsPanel.Consume(phase,inside && position.X>=settingsPanel.Bounds.Width);
}
