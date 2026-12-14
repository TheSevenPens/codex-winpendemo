using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Pen.Core;
using Pen.Interaction;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    private readonly Painter painter=new(new Document());
    private Document Doc=>painter.Document;
    private readonly int[] buffer=new int[Document.Tile*Document.Tile];
    private bool mouseDown;
    private readonly Queue<Sample> mouseQueue=[];
    private long lastPen;
    private string Info()=>$"{(picker||alt?"Pick":painter.Effective==Tool.Eraser||painter.Current.Erase?"Erase":"Paint")} {palette.Hex} · {painter.Effective} {painter.Options[painter.Effective].Size:0} px · {Doc.Current.Name} · undo {Doc.Bytes/1048576d:F1} MB";

    private void BuildTools(MenuItem edit)
    {
        LoadPromotions();
        RegisterTools(edit);
        BuildColors();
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
        var commands=Row();
        commands.Children.Add(ButtonFor("+","New layer",()=>Edit(()=>Doc.Add())));
        commands.Children.Add(ButtonFor("🗑","Delete layer",()=>Edit(Doc.Delete)));
        layers.Children.Add(commands);
        foreach(var layer in Doc.Layers.Reverse())
        {
            var row=Row();
            var eye=new CheckBox { IsChecked=layer.Visible,Content="◉" };
            ToolTip.SetTip(eye,"Visible");
            eye.Click+=(_,_)=>Edit(()=>Doc.Visibility(layer));
            row.Children.Add(eye);
            var select=ButtonFor($"{layer.Name}   {layer.Opacity:P0}","Select layer",()=>Edit(()=>Doc.Select(layer)));
            select.FontWeight=layer==Doc.Current ? Avalonia.Media.FontWeight.Bold : Avalonia.Media.FontWeight.Normal;
            row.Children.Add(select); layers.Children.Add(row);
        }
        var selected=Doc.Current;
        var slider=new Slider { Minimum=0,Maximum=100,Value=selected.Opacity*100 };
        layers.Children.Add(new TextBlock { Text="Layer opacity" });
        layers.Children.Add(slider);
        void Commit()=>Edit(()=>Doc.SetOpacity(selected,slider.Value/100));
        slider.AddHandler(PointerReleasedEvent,(_,_)=>Commit(),handledEventsToo:true);
        slider.KeyUp+=(_,_)=>Commit();
        UpdateStatus();
    }

    private void Choose(Tool tool)
    {
        picker=false;
        if(tool!=Tool.Eraser) prior=tool;
        painter.Tool=tool;
        board.Radius=painter.Current.Size/2;
        options.Children.Clear();
        var list=Row();
        foreach(var (glyph,id) in new[]{("●","round"),("◌","air"),("✎","pencil"),("⌫","eraser")})
            list.Children.Add(Icon(glyph,id));
        options.Children.Add(list);
        if(tool!=Tool.Eraser)
        {
            var toggle=Row();
            toggle.Children.Add(Icon("✐","paint"));toggle.Children.Add(Icon("⌫","erase"));
            options.Children.Add(toggle);
        }
        DrawSettings(options,false);
        UpdateStatus();
    }

    private void Field(StackPanel panel,string name,double min,double max,double initial,Action<double> set)
    {
        var row=Row();
        var input=new NumericUpDown { Minimum=(decimal)min,Maximum=(decimal)max,Value=(decimal)initial,Width=82,Increment=1 };
        var slider=new Slider { Minimum=min,Maximum=max,Value=initial };
        row.Children.Add(new TextBlock { Text=name,Width=100,VerticalAlignment=Avalonia.Layout.VerticalAlignment.Center });
        row.Children.Add(input);
        input.ValueChanged+=(_,_)=>{
            if(input.Value is not decimal d) return;
            var n=Math.Clamp((double)d,min,max);
            slider.Value=n;
            set(n);
        };
        slider.ValueChanged+=(_,_)=>input.Value=(decimal)Math.Round(slider.Value);
        panel.Children.Add(row);panel.Children.Add(slider);
    }

    private long? eraserStart;
    private bool used;
    private void ReleaseKey(Key key)
    {
        if(key is Key.LeftAlt or Key.RightAlt) {alt=false;UpdateStatus();}
        if(key!=Key.E || eraserStart==null) return;
        painter.HoldEraser("E",false);
        if(!used && Environment.TickCount64-eraserStart.Value<250)
            Choose(painter.Tool==Tool.Eraser?prior:Tool.Eraser);
        eraserStart=null;
        UpdateStatus();
    }
    private void ToolKey(KeyEventArgs e)
    {
        if(e.Key is Key.LeftAlt or Key.RightAlt) {alt=true;UpdateStatus();return;}
        if(e.Key==Key.E && e.KeyModifiers==KeyModifiers.None)
        {
            if(eraserStart==null)
            {
                eraserStart=Environment.TickCount64;
                used=Doc.Active;
                painter.HoldEraser("E",true);
                UpdateStatus();
            }
            e.Handled=true;
            return;
        }
        string chord=(e.KeyModifiers.HasFlag(KeyModifiers.Control)?"Ctrl+":"")+
            (e.KeyModifiers.HasFlag(KeyModifiers.Shift)?"Shift+":"")+e.Key;
        e.Handled=registry.Execute(chord);
    }

    private void Cancel()
    {
        painter.HoldEraser("E",false);eraserStart=null;
        alt=picking=false;
        mouseQueue.Clear();mouseDown=false;
        Doc.Cancel();
        Wake();
    }

    private void Flush()
    {
        while(mouseQueue.TryDequeue(out var p)) Process(p);
        Spray();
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
        Process(p);
        notice.Text=painter.Message;
        lastPen=Environment.TickCount64;
        if(p.Phase==Phase.Down && !testing) _=TimeoutStroke();
    }

    private async Task TimeoutStroke()
    {
        while(!closed && Doc.Active && !mouseDown)
        {
            await Task.Delay(510);
            if(!closed && !mouseDown && Doc.Active && !painter.Spraying && Environment.TickCount64-lastPen>500) Cancel();
        }
    }

    private void Notes() => new Window { Title="Notes",Width=450,Height=220,
        Content=new TextBlock { Text="Round and Eraser only. 8-bit normal layers. No saving, import, export, locks, renaming, reordering, groups, selections, transforms, fill, smudge or touch. Closing discards the document.",
        Margin=new(20),TextWrapping=Avalonia.Media.TextWrapping.Wrap } }.ShowDialog(this);
}
