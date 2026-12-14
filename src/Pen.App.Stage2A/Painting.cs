using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Avalonia.Media;
using Pen.Core;
using Pen.Interaction;

namespace Pen.App.Stage2A;

internal sealed partial class PainterWindow
{
    private readonly Painter painter=new(new Document());
    private Document Doc=>painter.Document;
    private readonly int[] buffer=new int[Document.Tile*Document.Tile];
    private bool mouseDown;
    private readonly Queue<Sample> mouseQueue=[];
    private long lastPen;
    private string Info()=>$"{painter.Effective} {painter.Options[painter.Effective].Size:0} px · {Doc.Current.Name} · undo {Doc.Bytes/1048576d:F1} MB";

    private void BuildTools(MenuItem edit)
    {
        edit.Items.Add(Item("Undo",()=>Edit(Doc.Undo),"Ctrl+Z"));
        edit.Items.Add(Item("Redo",()=>Edit(Doc.Redo),"Ctrl+Shift+Z"));
        tools.Spacing=4;
        foreach(var tool in new[]{Tool.Round,Tool.Eraser})
        {
            var button=ButtonFor(tool.ToString(),tool==Tool.Round?"Round brush (B)":"Eraser (E)",()=>Choose(tool));
            button.Width=108;button.Height=29;
            choices.Add(tool,button);
            tools.Children.Add(button);
        }
        var swatch=new Border {Width=28,Height=26,CornerRadius=new(4),BorderBrush=Brushes.SlateGray,
            BorderThickness=new(1),Background=new SolidColorBrush(Color.FromRgb(16,32,48))};
        var color=new TextBox { Text="#102030",PlaceholderText="#RRGGBB",MinHeight=0,Height=26,
            Padding=new(6,1),VerticalContentAlignment=VerticalAlignment.Center,Width=112 };
        color.TextChanged+=(_,_)=>{
            if(Color.TryParse(color.Text,out var c))
            {
                painter.Color=(uint)(c.R|c.G<<8|c.B<<16);
                swatch.Background=new SolidColorBrush(Color.FromRgb(c.R,c.G,c.B));
            }
        };
        var pair=Row();pair.Spacing=6;
        pair.Children.Add(swatch);pair.Children.Add(color);colors.Children.Add(pair);
        Choose(Tool.Round);
        RebuildLayers();
    }

    private void Edit(Action action)
    {
        action();
        RebuildLayers();
        Flush();
    }

    private void RebuildLayers()
    {
        layers.Children.Clear();
        rows.Clear();
        var selected=Doc.Current;
        var slider=new Slider { Minimum=0,Maximum=100,Value=selected.Opacity*100 };
        var number=new NumericUpDown {Minimum=0,Maximum=100,Value=(decimal)slider.Value};
        layers.Children.Add(SettingRow("Opacity %",slider,number));
        void Commit()
        {
            if(number.Value is decimal value && selected==Doc.Current && Math.Abs((double)value-selected.Opacity*100)>.001)
                Edit(()=>Doc.SetOpacity(selected,(double)value/100));
        }
        slider.ValueChanged+=(_,_)=>number.Value=(decimal)Math.Round(slider.Value);
        slider.AddHandler(PointerReleasedEvent,(_,_)=>Commit(),handledEventsToo:true);
        slider.KeyUp+=(_,_)=>Commit();
        number.KeyDown+=(_,e)=>{if(e.Key==Key.Enter) Commit();};
        number.LostFocus+=(_,_)=>{if(number.IsAttachedToVisualTree()) Commit();};
        foreach(var layer in Doc.Layers.Reverse())
        {
            var line=Row();
            var eye=Symbol(ButtonFor("","Toggle visibility",()=>Edit(()=>Doc.Visibility(layer))),
                layer.Visible?"\uE7B3":"\uED1A");
            eye.Opacity=layer.Visible?1:.55;
            eye.Background=eye.BorderBrush=Brushes.Transparent;
            line.Children.Add(eye);
            var select=ButtonFor(layer.Name,"Select "+layer.Name,()=>Edit(()=>Doc.Select(layer)));
            select.Width=124;
            select.HorizontalContentAlignment=HorizontalAlignment.Left;
            select.Background=select.BorderBrush=Brushes.Transparent;
            if(layer==selected) select.FontWeight=FontWeight.SemiBold;
            line.Children.Add(select);
            line.Children.Add(new TextBlock {Text=layer.Opacity.ToString("P0"),Width=45,TextAlignment=TextAlignment.Right,
                VerticalAlignment=VerticalAlignment.Center,Opacity=.8});
            var row=rows[layer]=new Border {Child=line,Padding=new(3,4),Margin=new(0,2),
                BorderThickness=new(1),CornerRadius=new(4)};
            layers.Children.Add(row);
        }
        StyleRows();
        UpdateStatus();
    }

    private void Choose(Tool tool)
    {
        painter.Tool=tool;
        board.Radius=painter.Current.Size/2;
        options.Children.Clear();
        var s=painter.Current;
        Field("Size",1,300,s.Size,x=>{s.Size=x;board.Radius=x/2;board.InvalidateVisual();UpdateStatus();});
        Field("Opacity %",0,100,s.Opacity*100,x=>s.Opacity=x/100);
        Field("Curve low %",0,99,s.Low*100,x=>s.Low=Math.Min(x/100,s.High-.01));
        Field("Curve high %",1,100,s.High*100,x=>s.High=Math.Max(x/100,s.Low+.01));
        Field("Bend %",-100,100,s.Bend*100,x=>s.Bend=x/100);
        Field("Position %",0,99,s.Position*100,x=>s.Position=x/100);
        Field("Pressure %",0,99,s.Pressure*100,x=>s.Pressure=x/100);
        Field("Taper px",0,600,s.Taper,x=>s.Taper=x);
        var end=new CheckBox { Content="End taper",IsChecked=s.EndTaper };
        end.Click+=(_,_)=>s.EndTaper=end.IsChecked==true;
        options.Children.Add(end);
        Field("Min width",0,300,s.Minimum,x=>s.Minimum=x);
        UpdateStatus();
    }

    private void Field(string name,double min,double max,double initial,Action<double> set)
    {
        var input=new NumericUpDown { Minimum=(decimal)min,Maximum=(decimal)max,Value=(decimal)initial,Width=82,Increment=1 };
        var slider=new Slider { Minimum=min,Maximum=max,Value=initial };
        var row=SettingRow(name,slider,input);
        input.ValueChanged+=(_,_)=>{
            if(input.Value is not decimal d) return;
            var n=Math.Clamp((double)d,min,max);
            slider.Value=n;
            set(n);
        };
        slider.ValueChanged+=(_,_)=>input.Value=(decimal)Math.Round(slider.Value);
        options.Children.Add(row);
    }

    private long? eraserStart;
    private bool used;
    private void ReleaseKey(Key key)
    {
        if(key!=Key.E || eraserStart==null) return;
        painter.HoldEraser("E",false);
        if(!used && Environment.TickCount64-eraserStart.Value<250)
            Choose(painter.Tool==Tool.Eraser?Tool.Round:Tool.Eraser);
        eraserStart=null;
        UpdateStatus();
    }
    private void ToolKey(KeyEventArgs e)
    {
        if(e.KeyModifiers==KeyModifiers.None)
        {
            switch(e.Key)
            {
                case Key.B: Choose(Tool.Round);break;
                case Key.E:
                    if(eraserStart==null)
                    {
                        eraserStart=Environment.TickCount64;
                        used=Doc.Active;
                        painter.HoldEraser("E",true);
                        UpdateStatus();
                    }
                    break;
                case Key.OemOpenBrackets: case Key.OemCloseBrackets:
                    painter.Current.Resize(e.Key==Key.OemCloseBrackets);
                    Choose(painter.Tool);
                    break;
                default:return;
            }
            e.Handled=true;
        }
        if(e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            if(e.Key==Key.Z && !e.KeyModifiers.HasFlag(KeyModifiers.Shift)) Edit(Doc.Undo);
            else if(e.Key is Key.Y or Key.Z) Edit(Doc.Redo);
            else return;
            e.Handled=true;
        }
    }

    private void Cancel()
    {
        painter.HoldEraser("E",false);eraserStart=null;
        mouseQueue.Clear();mouseDown=false;
        Doc.Cancel();
        Wake();
    }

    private void Flush()
    {
        while(mouseQueue.TryDequeue(out var p)) painter.Feed(p);
        if(Doc.Dirty.Count==0) return;
        foreach(int id in Doc.Dirty)
        {
            var (x,y,w,h)=Doc.Bounds(id);
            bool ink=Doc.RenderTile(id,buffer);
            board.UpdateRegion(x,y,w,h,buffer,ink);
        }
        board.FinishUpdates();
        Doc.Dirty.Clear();
        board.InvalidateVisual();
        UpdateStatus();
    }

    private void MousePaint(Point point,bool down,bool start)
    {
        if(Doc.Active && !mouseDown || !mouseDown && !start) return;
        var phase=down ? (mouseDown?Phase.Move:Phase.Down) : Phase.Up;
        if(down) used=true;
        mouseDown=down;
        mouseQueue.Enqueue(board.View.Transform(new Sample { X=point.X*board.Scale,Y=point.Y*board.Scale,
            Pressure=down?1:0,Phase=phase,Microseconds=Environment.TickCount64*1000 }));
        Wake();
    }

    private void Feed(Sample p,bool inside)
    {
        if(p.Phase==Phase.Down && (!inside || mouseDown)) return;
        if(mouseDown) return;
        if(p.Phase==Phase.Down) used=true;
        painter.Feed(p);
        notice.Text=painter.Message;
        lastPen=Environment.TickCount64;
        if(p.Phase==Phase.Down && !testing) _=TimeoutStroke();
    }

    private async Task TimeoutStroke()
    {
        while(!closed && Doc.Active && !mouseDown)
        {
            await Task.Delay(510);
            if(!closed && !mouseDown && Doc.Active && Environment.TickCount64-lastPen>500) Cancel();
        }
    }

    private void Notes() => new Window { Title="Notes",Width=450,Height=220,
        Content=new TextBlock { Text="Round and Eraser only. 8-bit normal layers. No saving, import, export, locks, renaming, reordering, groups, selections, transforms, fill, smudge or touch. Closing discards the document.",
        Margin=new(20),TextWrapping=Avalonia.Media.TextWrapping.Wrap } }.ShowDialog(this);
}
