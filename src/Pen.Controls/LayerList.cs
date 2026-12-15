using Avalonia;
using Avalonia.Controls;
using Pen.Core;

namespace Pen.Controls;

/// <summary>Displays a bottom-first document stack in top-first visual order.</summary>
public sealed class LayerList(bool advanced = false, Func<Layer, Control>? thumbnail = null) : StackPanel
{
    private readonly Dictionary<Layer, LayerRow> rows = [];
    public IReadOnlyDictionary<Layer, LayerRow> Rows => rows;
    public event Action<Layer, LayerAction>? Requested;
    public event Action<Layer, int>? MoveRequested;
    public event Action<LayerRow>? RowCreated;
    public event Action<Layer,Layer,bool>? TreeDrop;

    public void Refresh(Document document)
    {
        foreach (var removed in rows.Keys.Except(document.Layers).ToArray())
        {
            Children.Remove(rows[removed]);
            rows.Remove(removed);
        }
        int index = 0;
        foreach (var layer in document.Layers.Reverse())
        {
            if (!rows.TryGetValue(layer, out var row))
            {
                row = new LayerRow(layer, advanced, thumbnail?.Invoke(layer));
                rows.Add(layer, row);
                row.Requested += (item, action) => Requested?.Invoke(item, action);
                if (row.Grip != null) EnableDrag(row.Grip, layer);
                RowCreated?.Invoke(row);
                Children.Insert(index, row);
            }
            else if (Children[index] != row)
            {
                Children.Move(Children.IndexOf(row), index);
            }
            row.Refresh(layer == document.Current);
            index++;
        }
    }

    private void EnableDrag(Control grip, Layer layer)
    {
        grip.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(grip).Properties.IsLeftButtonPressed) return;
            Requested?.Invoke(layer, LayerAction.Select);
            e.Pointer.Capture(grip);
            e.Handled = true;
        };
        grip.PointerReleased += (_, e) =>
        {
            if (e.Pointer.Captured != grip) return;
            e.Pointer.Capture(null);
            e.Handled = true;
            for (int i = 0; i < Children.Count; i++)
            {
                var target = (LayerRow)Children[i];
                if (!target.IsVisible || !new Rect(target.Bounds.Size).Contains(e.GetPosition(target))) continue;
                if (target.Layer == layer) return;
                if (TreeDrop != null)
                    TreeDrop(layer,target.Layer,e.GetPosition(target).X >= target.Bounds.Width/3);
                else MoveRequested?.Invoke(layer, Children.Count - 1 - i);
                return;
            }
        };
    }
}
