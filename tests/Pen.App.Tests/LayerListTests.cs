using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Pen.Controls;
using Pen.Core;

public class LayerListTests
{
    private sealed class Host : IDisposable
    {
        public readonly Document Doc = new(8, 8);
        public readonly LayerList List;
        public readonly Window Window;
        public readonly List<(Layer, LayerAction)> Requests = [];

        public Host(bool advanced = true)
        {
            List = new LayerList(advanced, advanced ? _ => new Border { Width = 36, Height = 28 } : null);
            List.Requested += (layer, action) =>
            {
                Requests.Add((layer, action));
                switch (action)
                {
                    case LayerAction.Select: Doc.Select(layer); break;
                    case LayerAction.Visibility: Doc.Visibility(layer); break;
                    case LayerAction.Lock: Doc.Lock(layer); break;
                    case LayerAction.AlphaLock: Doc.Lock(layer, true); break;
                }
                List.Refresh(Doc);
            };
            List.Refresh(Doc);
            Window = new Window { Width = 210, Height = 190, Content = List, FontSize = 12 };
            Window.Show();
            Window.UpdateLayout();
        }

        public Point Center(Control control) =>
            control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), Window)!.Value;

        public void Click(Control control)
        {
            var p = Center(control);
            Window.MouseMove(p);
            Window.MouseDown(p, MouseButton.Left);
            Window.MouseUp(p, MouseButton.Left);
            Window.UpdateLayout();
        }

        public void Dispose() => Window.Close();
    }

    [AvaloniaFact]
    public void RefreshKeepsScrollOffsetAndFocusedRow()
    {
        var doc = new Document(8, 8);
        for (int i = 0; i < 8; i++) doc.Add();
        var list = new LayerList();
        list.Refresh(doc);
        var scroll = new ScrollViewer { Content = list };
        var window = new Window { Width = 230, Height = 130, Content = scroll };
        try
        {
            window.Show();
            window.UpdateLayout();
            scroll.Offset = new Vector(0, 120);
            window.UpdateLayout();
            var row = (LayerRow)list.Children[4];
            var eye = row.GetVisualDescendants().OfType<Button>().Single();
            eye.Focus();
            window.UpdateLayout();
            var offset = scroll.Offset;
            Assert.True(offset.Y > 0);
            doc.Visibility(row.Layer);
            list.Refresh(doc);
            window.UpdateLayout();
            Assert.Equal(offset, scroll.Offset);
            Assert.True(eye.IsFocused);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void RowActionsDoNotSelectAndSelectionDoesNotMutateHistory()
    {
        using var h = new Host();
        var original = h.Doc.Current;
        var target = h.Doc.Layers[2];
        var row = h.List.Rows[target];
        foreach (var b in row.GetVisualDescendants().OfType<Button>().ToArray()) h.Click(b);
        Assert.False(target.Visible);
        Assert.True(target.Locked);
        Assert.True(target.AlphaLock);
        Assert.Same(original, h.Doc.Current);
        Assert.Equal(3, h.Requests.Count);
        Assert.Equal(3, h.Doc.Count);
        h.Click(row.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == target.Name));
        Assert.True(row.IsSelected);
        Assert.False(h.List.Rows[original].IsSelected);
        Assert.Same(target, h.Doc.Current);
        Assert.Equal(3, h.Doc.Count);
        h.Window.RequestedThemeVariant = ThemeVariant.Dark;
        Assert.Same(Compact.Dark.Selected, row.Background);
    }

    [AvaloniaFact]
    public void BasicRowKeepsLongNamesAndOpacityInsideNarrowBounds()
    {
        using var h = new Host(false);
        var layer = h.Doc.Current;
        h.Doc.Rename(layer, new string('W', 80));
        h.Doc.SetOpacity(layer, .37);
        h.List.Refresh(h.Doc);
        h.Window.UpdateLayout();
        var row = h.List.Rows[layer];
        var button = Assert.Single(row.GetVisualDescendants().OfType<Button>());
        Assert.Contains(layer.Name, AutomationProperties.GetName(button));
        var texts = row.GetVisualDescendants().OfType<TextBlock>();
        var title = texts.Single(t => t.Text == layer.Name);
        var opacity = texts.Single(t => t.Text == layer.Opacity.ToString("P0"));
        Assert.Equal(TextTrimming.CharacterEllipsis, title.TextTrimming);
        Assert.True(title.Bounds.Width > 0 && title.Bounds.Right <= opacity.Bounds.Left);
        Assert.Equal(36, row.Bounds.Height);
        Assert.Empty(h.Requests);
    }

    [AvaloniaFact]
    public void IdentityOrderAndSelectionSurviveStructuralEdits()
    {
        using var h = new Host();
        var original = h.Doc.Current;
        var retained = h.List.Rows[original];
        void Check()
        {
            h.List.Refresh(h.Doc);
            Assert.Equal(h.Doc.Layers.Reverse(), h.List.Children.Cast<LayerRow>().Select(r => r.Layer));
            Assert.Same(h.Doc.Current, h.List.Rows.Values.Single(r => r.IsSelected).Layer);
            Assert.Same(retained, h.List.Rows[original]);
        }
        Check();
        h.Doc.Add();
        Check();
        var added = h.Doc.Current;
        h.Doc.Move(added, 0);
        Check();
        h.Doc.Delete();
        Check();
        Assert.False(h.List.Rows.ContainsKey(added));
        h.Doc.Undo();
        Check();
        h.Doc.Redo();
        Check();
        Assert.Empty(h.Requests);
    }

    [AvaloniaFact]
    public void GripOnlyMovesOnAValidDropAndMapsToDocumentIndex()
    {
        using var h = new Host();
        var top = h.Doc.Layers[2];
        var grip = h.List.Rows[top].GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == "≡");
        var moves = new List<(Layer, int)>();
        h.List.MoveRequested += (layer, index) => moves.Add((layer, index));
        void Drag(Point target)
        {
            var start = h.Center(grip);
            h.Window.MouseMove(start);
            h.Window.MouseDown(start, MouseButton.Left);
            h.Window.MouseMove(target);
            h.Window.MouseUp(target, MouseButton.Left);
        }
        Drag(new Point(50, 170));
        Drag(h.Center(grip));
        Assert.Empty(moves);
        Drag(h.Center(h.List.Rows[h.Doc.Layers[0]]));
        Assert.Equal((top, 0), Assert.Single(moves));
        Assert.Same(top, h.Doc.Current);
        Assert.Equal(0, h.Doc.Count);
    }
}
