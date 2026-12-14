using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Pen.Controls;

public class ToolGroupTests
{
    private sealed class Host : IDisposable
    {
        public readonly ToolButton Brush = new("brush", "Brush (B)", "B");
        public readonly ToolButton Skip = new("skip", "Disabled", "X") { IsEnabled = false };
        public readonly ToolButton Pick = new("pick", "Pick (I)", "I");
        public readonly ToolGroup Group;
        public readonly List<string> Calls = [];
        public readonly Window Window;

        public Host()
        {
            Group = new(Brush, Skip, Pick);
            Group.Invoked += Calls.Add;
            Window = new Window { Width = 210, Height = 60, Content = Group };
            Window.Show();
            Window.UpdateLayout();
        }

        public void Click(ToolButton button)
        {
            var p = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), Window)!.Value;
            Window.MouseMove(p);
            Window.MouseDown(p, MouseButton.Left);
            Window.MouseUp(p, MouseButton.Left);
        }

        public void Key(PhysicalKey key)
        {
            Window.KeyPressQwerty(key, RawInputModifiers.None);
            Window.KeyReleaseQwerty(key, RawInputModifiers.None);
        }

        public void Dispose() => Window.Close();
    }

    [AvaloniaFact]
    public void ActivationIsExclusiveAndEachTapRunsOnce()
    {
        using var h = new Host();
        Assert.True(h.Brush.IsSelected);
        Assert.Equal("Brush (B)", AutomationProperties.GetName(h.Brush));
        Assert.Equal("Brush (B)", ToolTip.GetTip(h.Brush));
        Assert.Equal(29, h.Brush.Bounds.Height);
        Assert.Equal(4, h.Skip.Bounds.Left - h.Brush.Bounds.Right);
        h.Click(h.Skip);
        Assert.Empty(h.Calls);
        h.Click(h.Pick);
        Assert.False(h.Brush.IsSelected);
        Assert.True(h.Pick.IsSelected);
        Assert.Equal("pick", h.Group.SelectedId);
        h.Click(h.Pick);
        Assert.True(h.Pick.IsSelected);
        h.Group.IsEnabled = false;
        h.Click(h.Brush);
        Assert.Equal(new[] { "pick", "pick" }, h.Calls);
    }

    [AvaloniaFact]
    public void KeyboardSkipsDisabledAndWraps()
    {
        using var h = new Host();
        h.Brush.Focus();
        h.Key(PhysicalKey.ArrowRight);
        Assert.True(h.Pick.IsFocused);
        h.Key(PhysicalKey.ArrowRight);
        Assert.True(h.Brush.IsFocused);
        h.Key(PhysicalKey.ArrowLeft);
        h.Key(PhysicalKey.Enter);
        h.Key(PhysicalKey.Space);
        Assert.Equal(new[] { "pick", "brush", "pick", "pick", "pick" }, h.Calls);
    }

    [AvaloniaFact]
    public void SilentSelectionSurvivesThemeAndInvalidInput()
    {
        using var h = new Host();
        h.Group.SelectedId = "pick";
        h.Window.RequestedThemeVariant = ThemeVariant.Dark;
        h.Group.SelectedId = "pick";
        Assert.Throws<ArgumentException>(() => h.Group.SelectedId = "missing");
        Assert.True(h.Pick.IsSelected);
        Assert.Same(Compact.Accent, h.Pick.Background);
        Assert.False(h.Brush.IsSelected);
        Assert.Empty(h.Calls);
        Assert.Throws<ArgumentException>(() => new ToolGroup());
        Assert.Throws<ArgumentException>(() => new ToolGroup(h.Brush, h.Brush));
    }
}
