using Pen.Controls;
using Avalonia.Controls;
using Avalonia.Input;
using Pen.Interaction;
using Pen.Core;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    private readonly Registry registry=new();
    private bool picker,alt,picking;
    private Tool prior=Tool.Round;
    private void Register(string id,string label,string keys,Action action)=>registry.Add(new(id,label,keys,action));
    private new Button Icon(string glyph,string id)
    {
        var cmd=registry[id];
        return ButtonFor(glyph,(cmd.Label+" "+cmd.Gesture).Trim(),cmd.Run);
    }
    private MenuItem CommandItem(string id)
    {
        var c=registry[id];
        return Item(c.Label,c.Run,string.IsNullOrEmpty(c.Gesture)?null:c.Gesture.Split('|')[0]);
    }

    private void RegisterTools(MenuItem edit)
    {
        Register("undo","Undo","Ctrl+Z",()=>Edit(Doc.Undo));
        Register("redo","Redo","Ctrl+Shift+Z|Ctrl+Y",()=>Edit(Doc.Redo));
        Register("brush","Brush","B",()=>Choose(prior));
        Register("eraser","Eraser","E",()=>Choose(Tool.Eraser));
        Register("pick","Eyedropper","I",()=>{
#if STAGE3C
            LeaveRegion();
#endif
            picker=true;UpdateStatus();});
        Register("swap","Swap colors","X",Swap);
        Register("round","Round","",()=>Choose(Tool.Round));
        Register("air","Airbrush","",()=>Choose(Tool.Airbrush));
        Register("pencil","Pencil","",()=>Choose(Tool.Pencil));
        Register("paint","Paint","",()=>{painter.Current.Erase=false;UpdateStatus();});
        Register("erase","Erase with brush","",()=>{painter.Current.Erase=true;UpdateStatus();});
        Register("smaller","Smaller brush","OemOpenBrackets",()=>ResizeBrush(false));
        Register("larger","Larger brush","OemCloseBrackets",()=>ResizeBrush(true));
        edit.Items.Add(CommandItem("undo"));edit.Items.Add(CommandItem("redo"));
#if STAGE3C
        RegisterSelections(edit);
        tools=new ToolGroup(Choice("brush","\uE790",41),Choice("pick","\uEF3C",41),
            Choice("select","⬚",41),Choice("bucket","\uE771",41),Choice("transform","\uE7C2",41));
#else
        tools=new ToolGroup(Choice("brush","\uE790",52),Choice("pick","\uEF3C",52));
#endif
#if STAGE3B
        Register("smudge","Smudge","",()=>Choose(Tool.Smudge));
        Register("blender","Blender","",()=>Choose(Tool.Blender));
        brushTypes=new ToolGroup(Choice("round","●",34),Choice("air","⁙",34),
            Choice("pencil","\uE70F",34),Choice("eraser","\uE75C",34),
            Choice("smudge","\uE815",34),Choice("blender","◐",34));
#else
        brushTypes=new ToolGroup(Choice("round","●",52),Choice("air","⁙",52),
            Choice("pencil","\uE70F",52),Choice("eraser","\uE75C",52));
#endif
        modes=new ToolGroup(Choice("paint","Paint",108),Choice("erase","Erase",108));
        foreach(var group in new[]{tools,brushTypes,modes})
            group.Invoked+=id=>registry[id].Run();
        options.Spacing=3;
        options.Children.Add(brushTypes);
        options.Children.Add(modes);
        options.Children.Add(brushFields);
    }

    private void ResizeBrush(bool up)
    {
        painter.Current.Resize(up);
        double size=painter.Current.Size;
        if(dockNumbers.TryGetValue("Size",out var dockSize)) dockSize.Value=size;
        if(settingsPanel.IsVisible)
        {
            editorNumbers["Size"].Value=size;
            Preview();
        }
        board.Radius=size/2;
        board.InvalidateVisual();
        UpdateStatus();
    }

    private void Process(Sample p)
    {
        if(p.Phase==Phase.Down) picking=(picker||alt) && !p.Eraser;
        if(picking)
        {
            if(p.Phase is Phase.Down or Phase.Move)
            {
                painter.Pick((int)Math.Floor(p.X),(int)Math.Floor(p.Y));
                palette.RGB=painter.Color;
                RefreshColors();
            }
            else if(p.Phase is Phase.Up or Phase.Cancel) picking=false;
            return;
        }
        painter.Zoom=board.View.Zoom;
        painter.Feed(p);
        if(p.Phase==Phase.Down && painter.Spraying) lastSpray=System.Diagnostics.Stopwatch.GetTimestamp();
    }

    private long lastSpray;
    private void Spray()
    {
        if(!painter.Spraying) return;
        long now=System.Diagnostics.Stopwatch.GetTimestamp();
        painter.Tick(System.Diagnostics.Stopwatch.GetElapsedTime(lastSpray,now).TotalSeconds);
        lastSpray=now;
        if(!testing) Wake();
    }
}
