using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Pen.Controls;

public class ViewControlsTests
{
    private sealed class Host : IDisposable
    {
        public readonly ViewControls Row;
        public readonly Window Window;
        public readonly TextBox Angle;
        public readonly List<string> Commands = [];
        public readonly List<double> Angles = [];
        public readonly List<int> Zooms = [];
        public ToolButton Button(string id) => Row.GetVisualDescendants().OfType<ToolButton>().Single(b => b.Id == id);

        public Host(bool advanced = true, int width = 600)
        {
            Row = new ViewControls(advanced, advanced);
            Row.CommandRequested += Commands.Add;
            Row.AngleCommitted += Angles.Add;
            Row.ZoomRequested += Zooms.Add;
            Window = new Window { Content = new StackPanel { Children = { Row } }, Width = width, Height = 200, FontSize = 12 };
            Window.Show();
            Window.UpdateLayout();
            Angle = Row.GetVisualDescendants().OfType<TextBox>().Single();
        }

        public void Click(Control c)
        {
            var p = c.TranslatePoint(new Point(c.Bounds.Width / 2, c.Bounds.Height / 2), Window)!.Value;
            Window.MouseMove(p);
            Window.MouseDown(p, MouseButton.Left);
            Window.MouseUp(p, MouseButton.Left);
        }

        public void Type(string text)
        {
            Angle.Focus();
            Angle.SelectAll();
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
    public void BasicCommandsFitOneLineAndInvokeOnce()
    {
        using var h = new Host(advanced: false);
        Assert.Equal(26, h.Row.Bounds.Height);
        Assert.DoesNotContain(h.Row.GetVisualDescendants().OfType<Button>(), b => b.ContextMenu != null);
        foreach (var (id, label, _, _) in ViewControls.Commands)
        {
            var b = h.Button(id);
            Assert.Equal(label, AutomationProperties.GetName(b));
            h.Click(b);
        }
        Assert.Equal(new[] { "fit", "actual", "out", "in", "left", "reset", "right", "h", "v" }, h.Commands);
    }

    [AvaloniaFact]
    public void AngleCommitAndFocusLossFireOnlyOnce()
    {
        using var h = new Host();
        h.Type((-12.5).ToString());
        h.Key(PhysicalKey.Enter);
        Assert.False(h.Angle.IsFocused);
        h.Type("45");
        h.Button("in").Focus();
        h.Type("45");
        h.Key(PhysicalKey.Enter);
        Assert.Equal(new[] { -12.5, 45 }, h.Angles);
    }

    [AvaloniaFact]
    public void ExternalUpdatesKeepDraftAndCancelRestoresLatestAngle()
    {
        using var h = new Host();
        h.Type("123");
        h.Row.Refresh(2, -15, true, false);
        Assert.Equal("123", h.Angle.Text);
        Assert.True(h.Button("h").IsSelected);
        Assert.False(h.Button("v").IsSelected);
        h.Key(PhysicalKey.Escape);
        Assert.Equal("-15", h.Angle.Text);
        foreach (var text in new[] { "NaN", "bad", "1e999" })
        {
            h.Type(text);
            h.Key(PhysicalKey.Enter);
            Assert.Equal("-15", h.Angle.Text);
        }
        Assert.Empty(h.Angles);
        Assert.Empty(h.Commands);
        Assert.Empty(h.Zooms);
    }

    [AvaloniaFact]
    public void PresetsAndDoubleTapAreOptional()
    {
        using var h = new Host();
        var zoom = h.Row.GetVisualDescendants().OfType<Button>().Single(b => b.ContextMenu != null);
        h.Row.Refresh(2, 17, false, false);
        Assert.Equal($"{2d:P0} ▾", zoom.Content);
        h.Click(zoom);
        var menu = zoom.ContextMenu!;
        Assert.True(menu.IsOpen);
        Assert.Equal(10, menu.Items.Count);
        menu.Items.OfType<MenuItem>().Single(m => Equals(m.Header, "Zoom to 150%"))
            .RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        menu.Close();
        Assert.Equal(new[] { 150 }, h.Zooms);
        h.Click(h.Angle);
        h.Click(h.Angle);
        Assert.Equal(new[] { "reset" }, h.Commands);
    }

    [AvaloniaFact]
    public void NarrowRowsWrapWithoutLosingButtons()
    {
        using var h = new Host(width: 210);
        Assert.True(h.Row.Bounds.Height > 26);
        foreach (var (id, _, _, _) in ViewControls.Commands)
        {
            var b = h.Button(id);
            var pos = b.TranslatePoint(default, h.Row)!.Value;
            Assert.InRange(pos.X, 0, h.Row.Bounds.Width - b.Bounds.Width);
            Assert.InRange(pos.Y, 0, h.Row.Bounds.Height - b.Bounds.Height);
            h.Click(b);
        }
        Assert.Equal(9, h.Commands.Count);
    }
}
