using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Pen.Controls;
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
        tools=new ToolGroup(
            new ToolButton(nameof(Tool.Round),"Round brush (B)","Round",108),
            new ToolButton(nameof(Tool.Eraser),"Eraser (E)","Eraser",108));
        tools.Invoked+=id=>Choose(Enum.Parse<Tool>(id));
        var color=new ColorValueEditor(painter.Color);
        color.Committed+=rgb=>painter.Color=rgb;
        colors.Children.Add(color);
        layerOpacity=LayerOpacity.Create(Doc,Wake,()=>layerList.Refresh(Doc),78);
        layers.Children.Add(layerOpacity);
        layers.Children.Add(layerList);
        layerList.Requested+=(layer,action)=>
        {
            if(action==LayerAction.Visibility) Edit(()=>Doc.Visibility(layer));
            else if(action==LayerAction.Select) Edit(()=>Doc.Select(layer));
        };
        BuildBrushFields();
        Choose(Tool.Round);
        RebuildLayers();
    }

    private void Edit(Action action)
    {
        action();
        RebuildLayers();
        Flush();
    }

    private readonly LayerList layerList=new();
    private NumericSetting layerOpacity=null!;

    private void RebuildLayers()
    {
        layerOpacity.Cancel();
        layerOpacity.Value=Doc.Current.Opacity*100;
        layerList.Refresh(Doc);
        UpdateStatus();
    }

    private readonly List<(NumericSetting Row, Func<Settings,double> Read)> brushFields = [];
    private readonly CheckBox endTaper = new() { Content="End taper" };

    private void BuildBrushFields()
    {
        Field("Size",1,300,s=>s.Size,(s,x)=>{s.Size=x;board.Radius=x/2;board.InvalidateVisual();UpdateStatus();});
        Field("Opacity %",0,100,s=>s.Opacity*100,(s,x)=>s.Opacity=x/100);
        Field("Curve low %",0,99,s=>s.Low*100,(s,x)=>s.Low=x/100,x=>Math.Min(x,painter.Current.High*100-1));
        Field("Curve high %",1,100,s=>s.High*100,(s,x)=>s.High=x/100,x=>Math.Max(x,painter.Current.Low*100+1));
        Field("Bend %",-100,100,s=>s.Bend*100,(s,x)=>s.Bend=x/100);
        Field("Position %",0,99,s=>s.Position*100,(s,x)=>s.Position=x/100);
        Field("Pressure %",0,99,s=>s.Pressure*100,(s,x)=>s.Pressure=x/100);
        Field("Taper px",0,600,s=>s.Taper,(s,x)=>s.Taper=x);
        endTaper.Click+=(_,_)=>painter.Current.EndTaper=endTaper.IsChecked==true;
        options.Children.Add(endTaper);
        Field("Min width",0,300,s=>s.Minimum,(s,x)=>s.Minimum=x);
    }

    private void Choose(Tool tool)
    {
        // A canceled preview must restore the outgoing tool before the bindings switch.
        foreach (var field in brushFields) field.Row.Cancel();
        painter.Tool=tool;
        var settings=painter.Current;
        foreach (var (row,read) in brushFields) row.Value=read(settings);
        endTaper.IsChecked=settings.EndTaper;
        board.Radius=settings.Size/2;
        board.InvalidateVisual();
        UpdateStatus();
    }

    private void Field(string name,double min,double max,Func<Settings,double> read,
        Action<Settings,double> set,Func<double,double>? constrain=null)
    {
        var row=new NumericSetting(name,min,max,read(painter.Current),labelWidth:78,
            unit:name is "Size" or "Min width" ? "px" : "") {Constrain=constrain};
        void Apply(double value) => set(painter.Current,value);
        row.Preview+=Apply;
        row.Canceled+=Apply;
        brushFields.Add((row,read));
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
