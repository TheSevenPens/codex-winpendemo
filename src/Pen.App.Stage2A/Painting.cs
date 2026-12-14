using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Pen.Core;

namespace Pen.App.Stage2A;

internal sealed partial class PainterWindow
{
    private string Info()=>"View test";
    private void BuildTools(MenuItem edit) { }
    private void ReleaseKey(Key key) { }
    private void ToolKey(KeyEventArgs e) { }
    private void Cancel() { }
    private void Flush() { }
    private void MousePaint(Point point,bool down,bool start)
    {
        if(down) Feed(board.View.Transform(new Sample { X=point.X*board.Scale,Y=point.Y*board.Scale,Phase=Phase.Down }),true);
    }

    private void Feed(Sample p,bool inside)
    {
        if(inside && p.Phase==Phase.Down) board.Upload((int)p.X,(int)p.Y,3,3,Enumerable.Repeat(unchecked((int)0xff201820),9).ToArray());
    }

    private void Notes() => new Window { Title="Notes",Width=450,Height=220,
        Content=new TextBlock { Text="Round and Eraser only. 8-bit normal layers. No saving, import, export, locks, renaming, reordering, groups, selections, transforms, fill, smudge or touch. Closing discards the document.",
        Margin=new(20),TextWrapping=Avalonia.Media.TextWrapping.Wrap } }.ShowDialog(this);
}
