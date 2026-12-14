using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Pen.Controls;

public class CollapsibleSectionTests
{
    private sealed class Host : IDisposable
    {
        public readonly TextBox Field = new() { Text = "kept", Height = 32 };
        public readonly Button Action = new() { Content = "+", Width = 32 };
        public readonly CollapsibleSection Section;
        public readonly Window Window;
        public readonly Button Header;
        public readonly List<bool> Changes = [];

        public Host(bool dense = false)
        {
            Section = new CollapsibleSection("Options", Field, Action, dense);
            Section.ExpansionChanged += Changes.Add;
            Window = new Window { Width = 210, Height = 130, Content = new StackPanel { Children = { Section } } };
            Window.Show();
            Window.UpdateLayout();
            Header = Section.GetVisualDescendants().OfType<Button>().Single(b => AutomationProperties.GetName(b) == "Options");
        }

        public void Click(Button button)
        {
            var p = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), Window)!.Value;
            Window.MouseMove(p);
            Window.MouseDown(p, MouseButton.Left);
            Window.MouseUp(p, MouseButton.Left);
            Window.UpdateLayout();
        }

        public void Dispose() => Window.Close();
    }

    [AvaloniaFact]
    public void ReclaimsSpaceAndKeepsContent()
    {
        foreach (bool dense in new[] { false, true })
        {
            using var h = new Host(dense);
            double height = h.Section.Bounds.Height;
            Assert.Equal(28, h.Header.Bounds.Height);
            h.Click(h.Header);
            Assert.False(h.Field.IsVisible);
            Assert.Equal(height - 32 - (dense ? 0 : 5), h.Section.Bounds.Height);
            h.Click(h.Header);
            Assert.Equal(height, h.Section.Bounds.Height);
            Assert.Same(h.Field, h.Section.GetVisualDescendants().OfType<TextBox>().Single());
            Assert.Equal("kept", h.Field.Text);
            Assert.Equal(new[] { false, true }, h.Changes);
        }
    }

    [AvaloniaFact]
    public void AccessoryWorksInBothStatesWithoutToggling()
    {
        using var h = new Host();
        int clicks = 0;
        h.Action.Click += (_, _) => clicks++;
        h.Click(h.Action);
        h.Click(h.Header);
        h.Click(h.Action);
        Assert.Equal(2, clicks);
        Assert.False(h.Section.IsExpanded);
        Assert.Single(h.Changes);
        h.Section.IsEnabled = false;
        h.Click(h.Header);
        Assert.False(h.Section.IsExpanded);
    }

    [AvaloniaFact]
    public void KeyboardAndExternalVisibilityStayInSync()
    {
        using var h = new Host();
        h.Header.Focus();
        foreach (var key in new[] { PhysicalKey.Space, PhysicalKey.Enter })
        {
            h.Window.KeyPressQwerty(key, RawInputModifiers.None);
            h.Window.KeyReleaseQwerty(key, RawInputModifiers.None);
        }
        Assert.Equal(new[] { false, true }, h.Changes);
        h.Field.IsVisible = false;
        h.Section.IsExpanded = false;
        Assert.StartsWith("Collapsed", AutomationProperties.GetHelpText(h.Header));
        h.Window.RequestedThemeVariant = ThemeVariant.Dark;
        Assert.Same(Compact.Dark.Divider, h.Section.BorderBrush);
        h.Section.Toggle();
        Assert.StartsWith("Expanded", AutomationProperties.GetHelpText(h.Header));
        Assert.Equal(new[] { false, true, false, true }, h.Changes);
    }
}
