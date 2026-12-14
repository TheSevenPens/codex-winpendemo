using Avalonia;
using Avalonia.Controls;
using Pen.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Pen.Core;
using Pen.Interaction;
using Pen.Replay;
using System.Runtime.InteropServices;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    private readonly Border settingsPanel=new() { Width=264,HorizontalAlignment=HorizontalAlignment.Left,
        Padding=new(10),BorderBrush=Brushes.Teal,BorderThickness=new(1),IsVisible=false };
    private readonly WriteableBitmap preview=new(new(220,80),new(96,96),PixelFormat.Bgra8888,AlphaFormat.Opaque);
    private readonly Image strip=new() {Width=220,Height=80};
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

    private void Preview()
    {
        var d=new Document(220,80);
        var paint=new Painter(d) { Tool=painter.Tool,Color=painter.Color };
        paint.Options[paint.Tool]=painter.Current;
        if(paint.Tool==Tool.Eraser || paint.Current.Erase) Array.Fill(d.Current.Pixels,0xff604020u);
        foreach(var p in ramp.Value) paint.Feed(p);
        paint.Feed(new Sample {Phase=Phase.Up});
        using(var fb=preview.Lock())
        {
            var row=new int[220];
            for(int y=0;y<80;y++)
            {
                for(int x=0;x<220;x++)
                {
                    uint c=d.Composite(x,y);
                    row[x]=(int)((c&0xff00ff00)|((c&255)<<16)|((c>>16)&255));
                }
                Marshal.Copy(row,0,fb.Address+y*fb.RowBytes,220);
            }
        }
        strip.InvalidateVisual();
    }

    private void ShowSettings()
    {
        curve?.Cancel();
        shownTool=painter.Tool;
        settingsPanel.IsVisible=true;
        settingsPanel.Background=root.Background;
        strip.Source=preview;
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
