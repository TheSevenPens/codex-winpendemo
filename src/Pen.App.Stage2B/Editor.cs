using Avalonia;
using Avalonia.Controls;
using Pen.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Pen.Core;
using Pen.Interaction;
using Pen.Replay;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    private readonly Border settingsPanel=new() { Width=264,HorizontalAlignment=HorizontalAlignment.Left,
        Padding=new(10),BorderBrush=Brushes.Teal,BorderThickness=new(1),IsVisible=false };
    private readonly BrushPreview strip=new();
    private PressureCurveEditor? curve;
    private Tool shownTool;
    private bool suppress;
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

    private void Preview()=>strip.Update(painter.Tool,painter.Current,painter.Color,ramp.Value);

    private void ShowSettings()
    {
        curve?.Cancel();
        shownTool=painter.Tool;
        settingsPanel.IsVisible=true;
        settingsPanel.Background=root.Background;
        if(strip.Parent is Panel old) old.Children.Remove(strip);
        var panel=new DockPanel();
        var head=new StackPanel {Spacing=6};
        var title=Row();
        title.Children.Add(new TextBlock {Text=shownTool+" settings",Width=170,VerticalAlignment=VerticalAlignment.Center});
        title.Children.Add(ButtonFor("✕","Close settings",HideSettings));
        head.Children.Add(title);head.Children.Add(strip);
        DockPanel.SetDock(head,Dock.Top);panel.Children.Add(head);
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
        panel.Children.Add(new ScrollViewer {Content=body});
        settingsPanel.Child=panel;
        Preview();
    }
    private void HideSettings() { curve?.Cancel();settingsPanel.IsVisible=false;board.Focus(); }

    private bool GuardPanel(Phase phase,Point position,bool inside)
    {
        if(settingsPanel.IsVisible && phase==Phase.Down)
        {
            suppress=true;
            if(inside && position.X>=settingsPanel.Bounds.Width) HideSettings();
        }
        if(!suppress) return settingsPanel.IsVisible;
        if(phase is Phase.Up or Phase.Cancel) suppress=false;
        return true;
    }
}
