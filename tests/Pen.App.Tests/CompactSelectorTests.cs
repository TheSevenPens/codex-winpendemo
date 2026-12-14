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

public class CompactSelectorTests
{
    private sealed class Host : IDisposable
    {
        public readonly CompactSelector<int> Selector = new("Size", [10, 20, 30], 10,
            n => n == 30 ? "Very long custom preset name" : $"{n} px", labelWidth: 72);
        public readonly List<int> Changes = [];
        public readonly Window Window;
        public readonly ComboBox Box;

        public Host()
        {
            Selector.Changed += Changes.Add;
            Window = new Window { Content = Selector, Width = 210, Height = 50, FontSize = Compact.Body };
            Window.Show();
            Window.UpdateLayout();
            Box = Selector.GetVisualDescendants().OfType<ComboBox>().Single();
        }

        public void Key(PhysicalKey key)
        {
            Window.KeyPressQwerty(key, RawInputModifiers.None);
            Window.KeyReleaseQwerty(key, RawInputModifiers.None);
        }

        public void Click()
        {
            var center = Box.TranslatePoint(new Point(Box.Bounds.Width / 2, Box.Bounds.Height / 2), Window)!.Value;
            Window.MouseMove(center);
            Window.MouseDown(center, MouseButton.Left);
            Window.MouseUp(center, MouseButton.Left);
        }

        public void Dispose() => Window.Close();
    }

    [AvaloniaFact]
    public void SelectionEmitsOnceAndModelUpdatesAreSilent()
    {
        using var h = new Host();
        Assert.Empty(h.Changes);
        h.Box.SelectedIndex = 1;
        Assert.Equal(20, h.Selector.Value);
        h.Box.SelectedItem = 20;
        h.Selector.Value = 30;
        Assert.Equal(30, h.Box.SelectedItem);
        Assert.Equal(new[] { 20 }, h.Changes);
        Assert.Throws<ArgumentException>(() => h.Selector.Value = 100);
        Assert.Equal(30, h.Selector.Value);
        Assert.Equal("Very long custom preset name", ToolTip.GetTip(h.Box));
    }

    [AvaloniaFact]
    public void NarrowLayoutAndThemeSwitchKeepTheSelectedLabel()
    {
        using var h = new Host();
        h.Selector.Value = 30;
        foreach (var theme in new[] { ThemeVariant.Dark, ThemeVariant.Light })
        {
            h.Window.RequestedThemeVariant = theme;
            h.Window.UpdateLayout();
            Assert.Equal(27, h.Box.Bounds.Height);
            Assert.Equal(72, h.Box.Bounds.Left);
            Assert.Equal(210, h.Box.Bounds.Right);
            Assert.Equal("Size", AutomationProperties.GetName(h.Box));
            var selected = h.Box.GetVisualDescendants().OfType<TextBlock>()
                .Single(t => t.Text == "Very long custom preset name");
            Assert.Equal(TextTrimming.CharacterEllipsis, selected.TextTrimming);
            Assert.InRange(selected.Bounds.Width, 1, h.Box.Bounds.Width);
        }
        Assert.Empty(h.Changes);
    }

    [AvaloniaFact]
    public void KeyboardChangesValueAndEscapeDismissesThePopup()
    {
        using var h = new Host();
        h.Box.Focus();
        h.Key(PhysicalKey.ArrowDown);
        Assert.Equal(20, h.Selector.Value);
        h.Click();
        Assert.True(h.Box.IsDropDownOpen);
        h.Key(PhysicalKey.Escape);
        Assert.False(h.Box.IsDropDownOpen);
        Assert.Equal(new[] { 20 }, h.Changes);
        h.Selector.IsEnabled = false;
        h.Click();
        Assert.False(h.Box.IsDropDownOpen);
    }

    [AvaloniaFact]
    public void InvalidChoicesAreRejectedBeforeUse()
    {
        Assert.Throws<ArgumentException>(() => new CompactSelector<int>("Size", [], 10));
        Assert.Throws<ArgumentException>(() => new CompactSelector<int>("Size", [10, 10], 10));
        Assert.Throws<ArgumentException>(() => new CompactSelector<int>("Size", [10], 20));
    }
}
