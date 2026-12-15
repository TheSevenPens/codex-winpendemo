using Pen.Core;

namespace Pen.Interaction;

public sealed partial class Painter
{
    public EraseMode Mode {get;set;}
    public EraseScope Scope {get;set;}
    private readonly List<InkPoint> swipe=[];
    public IReadOnlyList<InkPoint> Swipe=>swipe;
    public void CancelSwipe()=>swipe.Clear();
    private bool VectorInput(Sample p)
    {
        if(p.Phase==Phase.Down)
        {
            swipe.Clear();
            var tool=p.Eraser?Tool.Eraser:Effective;
            if(tool is Tool.Blender or Tool.Smudge){Message="Wet brushes need a pixel layer.";return true;}
            if(document.Current.AlphaLock || document.Selection!=null)
            {Message="Remove alpha lock and deselect before vector drawing.";return true;}
            if(tool!=Tool.Eraser && !Options[tool].Erase)return false;
            if(!document.CanEditPixels){Message="Unlock and show the layer first.";return true;}
            Message="";strokeTool=tool;
            swipe.Add(new(p.X,p.Y,Options[tool].Size));return true;
        }
        if(swipe.Count==0)return false;
        if(p.Phase==Phase.Move)swipe.Add(new(p.X,p.Y,Options[strokeTool].Size));
        if(p.Phase==Phase.Up){document.EraseLines(swipe,Mode,Scope);swipe.Clear();}
        return true;
    }
}
