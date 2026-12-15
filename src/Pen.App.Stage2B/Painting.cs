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
    private string Info()=>$"{(picker||alt?"Pick":painter.Effective==Tool.Eraser||painter.Current.Erase?"Erase":"Paint")} {palette.Hex} · {painter.Effective} {painter.Options[painter.Effective].Size:0} px · {Doc.Current.Name} · "+MemoryInfo();
    private string MemoryInfo()=>
#if STAGE4A
        $"Memory {Used/1048576} / {Limit/1048576} MB";
#else
        $"undo {Doc.Bytes/1048576d:F1} MB";
#endif

    private void BuildTools(MenuItem edit)
    {
        LoadPromotions();
        RegisterTools(edit);
        RegisterFiles();
        RegisterLayers(edit);
        BuildColors();
        Choose(Tool.Round);
        BuildLayerList();
    }

    private void Edit(Action action)
    {
#if STAGE3C
        if(floating!=null)LeaveRegion();
#endif
        action();
        RebuildLayers();
#if STAGE5B
        if(ObjectTool && operation=="")RefreshObjects();
#endif
#if STAGE3C
        UpdateOutline();
#endif
        Flush();
    }

    private readonly StackPanel brushFields=new() { Spacing=3 };

    private void Choose(Tool tool)
    {
#if STAGE3C
        LeaveRegion();
#endif
        picker=false;
        if(tool!=Tool.Eraser) prior=tool;
        painter.Tool=tool;
        board.Radius=painter.Current.Size/2;
        modes.IsVisible=tool!=Tool.Eraser;
        brushFields.Children.Clear();
        DrawSettings(brushFields,false);
        if(settingsPanel.IsVisible && shownTool!=tool) ShowSettings();
        UpdateStatus();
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
        settingsPanel.CancelContact();
        alt=picking=false;
        mouseQueue.Clear();mouseDown=false;painter.CancelSwipe();
        Doc.Cancel();
        Wake();
    }

    private readonly List<int[]> scratch=[];
    private void Flush()
    {
        #if STAGE4A
        RefreshTabs();
#endif
        while(mouseQueue.TryDequeue(out var p)) Process(p);
        Spray();
        if(Doc.Dirty.Count==0)
        {
            // Keep the compositor active across fractional gaps between spray deposits.
            if(painter.Spraying || painter.MovingPaint) board.InvalidateVisual();
            return;
        }
        if(Doc.Dirty.Count>=24)
        {
            var ids=Doc.Dirty.ToArray();
            var inked=new bool[ids.Length];
            while(scratch.Count<ids.Length) scratch.Add(new int[buffer.Length]);
            Parallel.For(0,ids.Length,i=>inked[i]=Doc.RenderTile(ids[i],scratch[i]));
            for(int i=0;i<ids.Length;i++)
            {
                var (x,y,w,h)=Doc.Bounds(ids[i]);
                board.UpdateRegion(x,y,w,h,scratch[i],inked[i]);
            }
        }
        else foreach(int id in Doc.Dirty)
        {
            var (x,y,w,h)=Doc.Bounds(id);
            bool ink=Doc.RenderTile(id,buffer);
            board.UpdateRegion(x,y,w,h,buffer,ink);
        }
        board.FinishUpdates();
        Doc.Dirty.Clear();
        board.InvalidateVisual();
        UpdateStatus();
        if(!Doc.Active) UpdateThumbs();
    }

    private void MousePaint(Point point,bool down,bool start)
    {
        if((Doc.Active || painter.Swipe.Count!=0) && !mouseDown || !mouseDown && !start) return;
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
        if(p.Phase==Phase.Down && layerList.Rows.TryGetValue(Doc.Current,out var selected))
            selected.BorderBrush=painter.Message.Length>0?Avalonia.Media.Brushes.OrangeRed:Accent;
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
        Content=new TextBlock {
#if STAGE4B
        Text="Ctrl+S saves layers as OpenRaster. History and selections are session-only. PNG exports are flat. Recovery copies are local. 8-bit sRGB. Stroke Corpus by TheSevenPens (CC BY 4.0).",
#elif STAGE3C
        Text="Selections affect paint, masks, clear and fill. Drag the transform handles, then Apply or Cancel. Applying clips pixels outside the canvas. Only one layer transforms at a time. 8-bit sRGB. The mask eraser hides. PNG exports are flat. Closing loses edits. Preview from Stroke Corpus by TheSevenPens (CC BY 4.0).",
#elif STAGE3B
        Text="8-bit sRGB. Smudge samples before depositing. Black and eraser hide on masks. Drag the symmetry handle. String length is in screen pixels and catches up by default. PNG exports are flat. Closing loses edits. Preview from Stroke Corpus by TheSevenPens (CC BY 4.0).",
#elif STAGE3A
        Text="8-bit sRGB compositing. Masks use color lightness. The eraser hides on a mask. Invert, Hue/Saturation and Levels only. PNG exports are flat. Closing loses edits. No selections, fill, smudge or touch. Preview from Stroke Corpus by TheSevenPens (CC BY 4.0).",
#else
        Text="8-bit normal layers. PNG exports are flat. No layered save, blend modes, groups, masks, selections, transforms, fill, smudge or touch. Closing discards the document. Preview from Stroke Corpus by TheSevenPens (CC BY 4.0).",
#endif
        Margin=new(20),TextWrapping=Avalonia.Media.TextWrapping.Wrap } }.ShowDialog(this);
}
