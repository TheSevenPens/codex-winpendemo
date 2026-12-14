using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Pen.ControlGallery;
using Pen.Controls;
using Pen.Core;

public class SettingsPanelTests
{
    [AvaloniaFact]
    public void OutsideDownAndQueuedDismissalConsumeThroughLiftOrCancel()
    {
        var panel = new SettingsPanel();
        int closed = 0;
        panel.Dismissed += () => closed++;
        panel.Open("Round", new Border(), new StackPanel());
        Assert.True(panel.Consume(Phase.Down, false));
        Assert.True(panel.Consume(Phase.Move, true));
        Assert.True(panel.Consume(Phase.Up, true));
        Assert.True(panel.IsVisible);
        Assert.True(panel.Consume(Phase.Down, true));
        Assert.False(panel.IsVisible);
        Assert.True(panel.Consume(Phase.Move, true));
        Assert.True(panel.Consume(Phase.Up, true));
        Assert.False(panel.Consume(Phase.Down, true));
        panel.Open("Pencil", new Border(), new StackPanel());
        panel.Dismiss(consumeContact: true);
        panel.Dismiss();
        Assert.True(panel.Consume(Phase.Down, true));
        Assert.True(panel.Consume(Phase.Cancel, true));
        Assert.False(panel.Consume(Phase.Down, true));
        Assert.Equal(2, closed);
        panel.Open("Round", new Border(), new StackPanel());
        panel.Dismiss(consumeContact: true);
        panel.CancelContact();
        Assert.False(panel.Consume(Phase.Down, true));
    }

    [AvaloniaFact]
    public void HeaderStaysFixedAndEscapeClosesAfterScrolling()
    {
        var panel = new SettingsPanel();
        var preview = new Border { Height = 80 };
        var body = new Button { Content = "Test", Height = 600 };
        panel.Open("Very long brush title for a small screen", preview, body);
        var window = new Window { Content = panel, Width = 210, Height = 250 };
        try
        {
            window.Show();
            window.UpdateLayout();
            var close = panel.GetVisualDescendants().OfType<Button>()
                .Single(b => AutomationProperties.GetName(b) == "Close settings");
            var scroll = panel.GetVisualDescendants().OfType<ScrollViewer>().First();
            var top = preview.TranslatePoint(default, window);
            scroll.Offset = new Vector(0, 80);
            window.UpdateLayout();
            Assert.True(scroll.Offset.Y > 0);
            Assert.Equal(top, preview.TranslatePoint(default, window));
            Assert.True(close.TranslatePoint(new Point(close.Bounds.Width, 0), window)!.Value.X <= 210);
            panel.Open("Pencil", preview, new TextBlock { Text = "Grain" });
            window.UpdateLayout();
            Assert.Equal(0, scroll.Offset.Y);
            close.Focus();
            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Assert.False(panel.IsVisible);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void FirstEscapeCancelsEditAndSecondDismissesPanel()
    {
        var panel = new SettingsPanel();
        var field = new NumericSetting("Bend", -100, 100, 25);
        panel.Open("Round", new Border(), field);
        var window = new Window { Content = panel, Width = 260, Height = 250 };
        try
        {
            window.Show();
            window.UpdateLayout();
            var editor = field.GetVisualDescendants().OfType<TextBox>().Single();
            editor.Focus();
            editor.SelectAll();
            window.KeyTextInput("-45");
            Assert.Equal(-45, field.Value);
            void Escape()
            {
                window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
                window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            }
            Escape();
            Assert.Equal(25, field.Value);
            Assert.True(panel.IsVisible);
            Escape();
            Assert.False(panel.IsVisible);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void GalleryDragDismissesAndReopenRestoresThePreview()
    {
        var window = new GalleryWindow();
        try
        {
            window.Show();
            window.UpdateLayout();
            window.GetVisualDescendants().OfType<ComboBox>().Single(c =>
                AutomationProperties.GetName(c) == "Page").SelectedItem = "Settings panel";
            window.UpdateLayout();
            var panel = window.GetVisualDescendants().OfType<SettingsPanel>().Single();
            var pad = window.GetVisualDescendants().OfType<Border>().Single(b =>
                AutomationProperties.GetName(b) == "Test outside contact");
            var point = pad.TranslatePoint(new Point(10, 8), window)!.Value;
            window.MouseMove(point);
            window.MouseDown(point, MouseButton.Left);
            window.MouseMove(point + new Vector(10, 15));
            window.MouseUp(point, MouseButton.Left);
            window.UpdateLayout();
            Assert.False(panel.IsVisible);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.Contains("Blocked    Up") == true);
            var open = window.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "Open settings"));
            point = open.TranslatePoint(new Point(10, 10), window)!.Value;
            window.MouseMove(point);
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            window.UpdateLayout();
            Assert.True(panel.IsVisible);
            Assert.Single(panel.GetVisualDescendants().OfType<BrushPreview>());
        }
        finally { window.Close(); }
    }
}
