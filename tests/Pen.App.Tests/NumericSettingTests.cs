using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Pen.Controls;

public class NumericSettingTests
{
    private sealed class Host : IDisposable
    {
        public readonly Window Window;
        public readonly NumericSetting Row;
        public readonly Slider Slider;
        public readonly TextBox Editor;
        public readonly List<double> Previews = [], Commits = [], Cancels = [];

        public Host(NumericSetting row)
        {
            Row = row;
            Window = new Window { Content = row, Width = 210, Height = 29, FontSize = 12 };
            Window.Show();
            Window.UpdateLayout();
            Slider = row.GetVisualDescendants().OfType<Slider>().Single();
            Editor = row.GetVisualDescendants().OfType<TextBox>().Single();
            row.Preview += Previews.Add;
            row.Committed += Commits.Add;
            row.Canceled += Cancels.Add;
        }
        public void Type(string text)
        {
            Editor.Focus();
            Editor.SelectAll();
            Window.KeyTextInput(text);
        }
        public void Key(PhysicalKey key)
        {
            Window.KeyPressQwerty(key, RawInputModifiers.None);
            Window.KeyReleaseQwerty(key, RawInputModifiers.None);
        }
        public void Dispose() => Window.Close();
    }

    [AvaloniaFact]
    public void EditAndCancel()
    {
        using var h = new Host(new("Size", 1, 300, 16, unit: "px"));
        h.Type("120");
        Assert.Equal(120, h.Slider.Value);
        Assert.Empty(h.Commits);
        h.Key(PhysicalKey.Escape);
        Assert.Equal("16", h.Editor.Text);
        Assert.Equal(16, Assert.Single(h.Cancels));
        h.Type("500");
        h.Key(PhysicalKey.Enter);
        Assert.Equal("300", h.Editor.Text);
        Assert.Equal(300, Assert.Single(h.Commits));
        Assert.True(h.Slider.IsFocused);
        h.Type("bad");
        h.Key(PhysicalKey.Enter);
        Assert.Equal(300, h.Row.Value);
        Assert.Single(h.Commits);
        h.Type("0");
        h.Slider.Focus();
        Assert.Equal(1, h.Row.Value);
        Assert.Equal(2, h.Commits.Count);
    }

    [AvaloniaFact]
    public void SignedStepsAndSilentModelUpdates()
    {
        using var h = new Host(new("Bend", -100, 100, 0, .25, 2, "%"));
        h.Row.Value = -2.31;
        Assert.Equal(-2.25, h.Slider.Value);
        Assert.Empty(h.Previews);
        Assert.Empty(h.Commits);
        h.Editor.Focus();
        h.Key(PhysicalKey.ArrowUp);
        Assert.Equal(-2, Assert.Single(h.Commits));
        h.Slider.Focus();
        h.Key(PhysicalKey.ArrowLeft);
        Assert.Equal(-2.25, h.Row.Value);
        Assert.Equal(2, h.Commits.Count);
        Assert.Equal("Bend % value", AutomationProperties.GetName(h.Editor));
    }

    [AvaloniaFact]
    public void DragPreviewsAndCommitsOnce()
    {
        using var h = new Host(new("Opacity", 0, 100, 50));
        var centre = h.Slider.TranslatePoint(new Rect(h.Slider.Bounds.Size).Center, h.Window)!.Value;
        h.Window.MouseDown(centre, MouseButton.Left);
        h.Window.MouseMove(centre.WithX(centre.X+12), RawInputModifiers.LeftMouseButton);
        h.Window.MouseMove(centre.WithX(centre.X+25), RawInputModifiers.LeftMouseButton);
        Assert.True(h.Previews.Count >= 2);
        Assert.Empty(h.Commits);
        h.Window.MouseUp(centre.WithX(centre.X+25), MouseButton.Left);
        Assert.Equal(h.Row.Value, Assert.Single(h.Commits));
        Assert.True(h.Row.Value > 50);
    }

    [AvaloniaFact]
    public void TwoRowsStayInSyncWithoutEcho()
    {
        using var dock = new Host(new("Hardness", 0, 100, 100));
        using var panel = new Host(new("Hardness", 0, 100, 100));
        panel.Row.Preview += n => dock.Row.Value = n;
        dock.Row.Preview += n => panel.Row.Value = n;
        panel.Slider.Value = 35;
        Assert.Equal("35", dock.Editor.Text);
        Assert.Empty(dock.Previews);
        dock.Slider.Value = 87;
        Assert.Equal("87", panel.Editor.Text);
        Assert.Single(panel.Previews);
        Assert.Single(dock.Previews);
    }

    [AvaloniaFact]
    public void LayerDragOnlyChangesDisplayUntilCommit()
    {
        var document = new Pen.Core.Document(64, 64);
        document.Current.Pixels[0] = 0xff000000;
        var tile = new int[4096];
        int labels = 0;
        using var h = new Host(LayerOpacity.Create(document, () => document.RenderTile(0, tile), () => labels++));
        var end = h.Slider.TranslatePoint(new Point(h.Slider.Bounds.Width - 9, h.Slider.Bounds.Height/2), h.Window)!.Value;
        h.Window.MouseDown(end, MouseButton.Left);
        h.Window.MouseMove(end.WithX(end.X - 20), RawInputModifiers.LeftMouseButton);
        h.Window.MouseMove(end.WithX(end.X - 40), RawInputModifiers.LeftMouseButton);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.InRange(tile[0] & 255, 1, 254);
        Assert.Equal(0xff000000u, document.Composite(0, 0));
        Assert.Equal(1, document.Current.Opacity);
        Assert.Equal(0, document.Count);
        int preview = tile[0];
        h.Window.MouseUp(end.WithX(end.X - 40), MouseButton.Left);
        Assert.Equal(1, document.Count);
        Assert.Equal(1, labels);
        Assert.Equal(preview, tile[0]);
        double committed = document.Current.Opacity;
        Assert.Equal(h.Row.Value / 100, committed);
        document.Undo();
        Assert.Equal(1, document.Current.Opacity);
        document.Redo();
        Assert.Equal(committed, document.Current.Opacity);
    }

    [AvaloniaFact]
    public void CancelMidDragIgnoresRemainingMotion()
    {
        using var h = new Host(new("Opacity", 0, 100, 50));
        var centre = h.Slider.TranslatePoint(new Rect(h.Slider.Bounds.Size).Center, h.Window)!.Value;
        h.Window.MouseDown(centre, MouseButton.Left);
        h.Window.MouseMove(centre.WithX(centre.X+24), RawInputModifiers.LeftMouseButton);
        h.Key(PhysicalKey.Escape);
        h.Window.MouseMove(centre.WithX(centre.X-20), RawInputModifiers.LeftMouseButton);
        h.Window.MouseUp(centre.WithX(centre.X-20), MouseButton.Left);
        Assert.Equal(50, Assert.Single(h.Cancels));
        Assert.Empty(h.Commits);
        Assert.Equal(50, h.Slider.Value);
        Assert.False(h.Row.IsEditing);
    }

    [AvaloniaFact]
    public void LayerInvalidInputAndEscapeRestorePreviewWithoutHistory()
    {
        var document = new Pen.Core.Document(64, 64);
        document.Current.Pixels[0] = 0xff000000;
        var tile = new int[4096];
        using var h = new Host(LayerOpacity.Create(document, () => document.RenderTile(0, tile), () => { }));
        h.Type("25");
        Assert.Equal(191, tile[0] & 255);
        h.Type("invalid");
        h.Key(PhysicalKey.Enter);
        Assert.Equal(0, tile[0] & 255);
        h.Type("60");
        h.Key(PhysicalKey.Escape);
        Assert.Equal(0, tile[0] & 255);
        Assert.Equal(0, document.Count);
        Assert.Empty(h.Commits);
    }

    [AvaloniaFact]
    public void CompactBounds()
    {
        using var h = new Host(new("Bend", -100, 100, -100));
        Assert.Equal(29, h.Row.Bounds.Height);
        Assert.Equal("-100", h.Editor.Text);
        Assert.True(h.Editor.Bounds.Right <= h.Row.Bounds.Width);
        Assert.True(h.Slider.Bounds.Width > 60);
        var text = new TextBlock { Text = h.Editor.Text, FontSize = h.Editor.FontSize };
        text.Measure(Size.Infinity);
        Assert.True(h.Editor.Bounds.Width - h.Editor.Padding.Left - h.Editor.Padding.Right >= text.DesiredSize.Width, $"editor {h.Editor.Bounds}, padding {h.Editor.Padding}, glyphs {text.DesiredSize}");
    }
}
