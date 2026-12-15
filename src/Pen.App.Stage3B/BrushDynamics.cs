using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Pen.Core;
using Pen.Controls;
using Pen.Interaction;
using Property=Pen.Interaction.Property;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    // The pressure recording has no barrel sweep. Add one for preview only.
    private static readonly Lazy<Sample[]> dynamicRamp=new(()=>ramp!.Value.Select((p,i)=>{
        double t=(double)i/(ramp!.Value.Length-1);
        return p with { Twist=360*t,TiltX=60*t,TiltY=40*Math.Sin(t*6),Microseconds=(long)(300000*t*t+50000*t) };
    }).ToArray());

    private void BrushDynamics(StackPanel panel,Settings settings)
    {
        void Update()
        {
            board.InvalidateVisual();
            Preview();
        }
        void ChoiceOf<T>(StackPanel parent,string label,T value,Action<T> change) where T:struct,Enum
        {
            var choices=Enum.GetValues<T>().Where(choice=>!choice.Equals(Property.Strength) ||
                painter.Tool is Tool.Smudge or Tool.Blender);
            var selector=new CompactSelector<T>(label,choices,value,labelWidth:72);
            selector.Changed+=v=>{change(v);Update();};
            parent.Children.Add(selector);
        }
        void Number(string label,int min,int max,double value,Action<double> change)
        {
            var field=new NumericSetting(label,min,max,value,labelWidth:88);
            void Apply(double n){change(n);Update();}
            field.Preview+=Apply;field.Canceled+=Apply;
            panel.Children.Add(field);
        }
        ChoiceOf(panel,"Tip",settings.Tip,v=>settings.Tip=v);
        ChoiceOf(panel,"Angle",settings.Orientation,v=>settings.Orientation=v);
        Number("Offset °",-180,180,settings.Angle,v=>settings.Angle=v);
        Number("Max px/s",100,8000,settings.TopSpeed,v=>settings.TopSpeed=v);
        var rows=new StackPanel { Spacing=5 };
        void Rebuild()
        {
            rows.Children.Clear();
            foreach(var pair in settings.Dynamics)
            {
                var group=new StackPanel {Spacing=3};
                ChoiceOf(group,"Input",pair.Input,v=>pair.Input=v);
                ChoiceOf(group,"Drives",pair.Output,v=>pair.Output=v);
                var editor=new PressureCurveEditor(pair.Response);
                editor.Changed+=Update;
                group.Children.Add(editor);
                var bend=new NumericSetting("Bend",-100,100,pair.Response.Bend*100);
                void Bend(double v){pair.Response.Bend=v/100;editor.InvalidateVisual();Update();}
                bend.Preview+=Bend;bend.Canceled+=Bend;
                group.Children.Add(bend);
                group.Children.Add(ButtonFor("Remove","Remove pairing",()=>{
                    settings.Dynamics.Remove(pair);Rebuild();Update();
                }));
                rows.Children.Add(group);
            }
        }
        var add=ButtonFor("+ Dynamic","Add a curve for this brush",()=>{
            settings.Dynamics.Add(new(Driver.Pressure,Property.Opacity));Rebuild();Update();
        });
        panel.Children.Add(new TextBlock {Text=painter.Tool is Tool.Smudge or Tool.Blender?
            "Default · pressure → strength":"Default · pressure → size",FontSize=11});
        panel.Children.Add(add);
        panel.Children.Add(rows);
        Rebuild();
        panel.Children.Add(new TextBlock {Text="SHARED STROKE SETTINGS",FontWeight=FontWeight.SemiBold});
        Number("String px",0,250,painter.StringLength,v=>painter.StringLength=v);
        var catchUp=new CheckBox {Content="Catch up on lift",IsChecked=painter.CatchUp};
        catchUp.Click+=(_,_)=>painter.CatchUp=catchUp.IsChecked==true;
        panel.Children.Add(catchUp);
        ChoiceOf(panel,"Symmetry",painter.Symmetry,v=>painter.Symmetry=v);
        Number("Copies",2,12,painter.Copies,v=>painter.Copies=(int)v);
        panel.Children.Add(ButtonFor("Center axes","Reset the draggable handle",()=>{
            painter.CenterX=Doc.Width/2d;painter.CenterY=Doc.Height/2d;Update();
        }));
    }

    private void CheckBrushControls(WinPenKit.Diagnostics.SelfTest test)
    {
        int history=Doc.Count;
        Choose(Tool.Smudge);
        ShowSettings();UpdateLayout();
        test.Check("Brush.Smudge",brushTypes.SelectedId=="smudge" && dockNumbers.ContainsKey("Strength")
            && editorNumbers.ContainsKey("Length") && !editorNumbers.ContainsKey("Tint"),"smudge controls");
        Choose(Tool.Blender);UpdateLayout();
        test.Check("Brush.Blender",brushTypes.SelectedId=="blender" && editorNumbers.ContainsKey("Tint")
            && strip.Source!=null && brushTypes.Bounds.Width<=options.Bounds.Width+1,"six buttons and blender preview");
        settingsPanel.Dismiss();
        Choose(Tool.Round);
        painter.Symmetry=Symmetry.Both;
        var start=board.Handle;
        var end=board.View.Map(1800,1300);
        var point=new Point(end.X/board.Scale,end.Y/board.Scale);
        bool drag=DragGuide(start,Phase.Down) && DragGuide(point,Phase.Move) && DragGuide(point,Phase.Up);
        test.Check("Brush.Axes",drag && painter.CenterX==1800 && painter.CenterY==1300 && Doc.Count==history,"drag handle without drawing");
        painter.CenterX=painter.CenterY=double.NaN;
        painter.Symmetry=Symmetry.Off;
    }

    private bool dragging;
    private bool DragGuide(Point position,Phase phase)
    {
        if(painter.Symmetry==Symmetry.Off)return false;
        if(phase==Phase.Down)dragging=double.Hypot(position.X-board.Handle.X,position.Y-board.Handle.Y)<=12;
        if(!dragging)return false;
        if(phase is Phase.Cancel or Phase.Up)dragging=false;
        else if(phase==Phase.Move)
        {
            var pt=board.View.Inverse(position.X*board.Scale,position.Y*board.Scale);
            painter.CenterX=Math.Round(Math.Clamp(pt.X,0,Doc.Width)*2)/2;
            painter.CenterY=Math.Round(Math.Clamp(pt.Y,0,Doc.Height)*2)/2;
            board.InvalidateVisual();
        }
        return true;
    }
}

internal sealed partial class Board
{
    public Painter? Guides;
    private Point Project(double x,double y)
    {
        var p=View.Map(x,y);
        return new Point(p.X/Scale,p.Y/Scale);
    }
    private double Cx=>Guides!=null && !double.IsNaN(Guides.CenterX)?Guides.CenterX:PaperWidth/2d;
    private double Cy=>Guides!=null && !double.IsNaN(Guides.CenterY)?Guides.CenterY:PaperHeight/2d;
    public Point Handle=>Project(Cx,Cy);
    private void DrawGuides(DrawingContext dc)
    {
        if(Guides==null || Guides.Symmetry==Symmetry.Off)return;
        var pen=new Avalonia.Media.Pen(Brushes.DodgerBlue,1);
        using var clip=dc.PushClip(new Rect(Bounds.Size));
        if(Guides.Symmetry is Symmetry.LeftRight or Symmetry.Both)
            dc.DrawLine(pen,Project(Cx,0),Project(Cx,PaperHeight));
        if(Guides.Symmetry is Symmetry.TopBottom or Symmetry.Both)
            dc.DrawLine(pen,Project(0,Cy),Project(PaperWidth,Cy));
        if(Guides.Symmetry==Symmetry.Radial)
            for(int i=0;i<Guides.Copies;i++)
            {
                var (s,c)=Math.SinCos(2*Math.PI*i/Guides.Copies);
                dc.DrawLine(pen,Handle,Project(Cx+5000*c,Cy+5000*s));
            }
        dc.DrawEllipse(Brushes.White,pen,Handle,6,6);
    }
}
