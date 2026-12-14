using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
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
    private string Info()=>$"{painter.Tool} {painter.Current.Size:0} px · {Doc.Current.Name} · undo {Doc.Bytes/1048576d:F1} MB";

    private void BuildTools(MenuItem edit)
    {
        edit.Items.Add(Item("Undo",()=>Edit(Doc.Undo),"Ctrl+Z"));
        edit.Items.Add(Item("Redo",()=>Edit(Doc.Redo),"Ctrl+Shift+Z"));
        tools.Children.Add(ButtonFor("✎","Round brush (B)",()=>Choose(Tool.Round)));
        tools.Children.Add(ButtonFor("⌫","Eraser (E)",()=>Choose(Tool.Eraser)));
        var color=new TextBox { Text="#102030",PlaceholderText="#RRGGBB" };
        color.TextChanged+=(_,_)=>{
            if(Avalonia.Media.Color.TryParse(color.Text,out var c)) painter.Color=(uint)(c.R|c.G<<8|c.B<<16);
        };
        colors.Children.Add(color);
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
        painter.Tool=tool;
        board.Radius=painter.Current.Size/2;
        options.Children.Clear();
        UpdateStatus();
    }

    private void ReleaseKey(Key key) { }
    private void ToolKey(KeyEventArgs e)
    {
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
            bool blank=true;
            for(int j=0;j<h;j++)
            for(int i=0;i<w;i++)
            {
                uint pixel=Doc.Composite(x+i,y+j);
                if(pixel!=uint.MaxValue) blank=false;
                buffer[j*w+i]=(int)((pixel&0xff00ff00)|((pixel&255)<<16)|((pixel>>16)&255));
            }
            if(blank) board.Remove(x,y);
            else board.Upload(x,y,w,h,buffer);
        }
        Doc.Dirty.Clear();
        board.InvalidateVisual();
        UpdateStatus();
    }

    private void MousePaint(Point point,bool down,bool start)
    {
        if(Doc.Active && !mouseDown || !mouseDown && !start) return;
        var phase=down ? (mouseDown?Phase.Move:Phase.Down) : Phase.Up;
        mouseDown=down;
        mouseQueue.Enqueue(board.View.Transform(new Sample { X=point.X*board.Scale,Y=point.Y*board.Scale,
            Pressure=down?1:0,Phase=phase,Microseconds=Environment.TickCount64*1000 }));
        Wake();
    }

    private void Feed(Sample p,bool inside)
    {
        if(p.Phase==Phase.Down && (!inside || mouseDown)) return;
        if(mouseDown) return;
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
