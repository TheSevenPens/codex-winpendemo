using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Pen.Controls;

public class StatusBarTests
{
    private sealed class Host : IDisposable
    {
        public readonly Button Action = new() { Content = "+", Width = 32, Height = 26 };
        public readonly StatusBar Bar;
        public readonly Window Window;
        public readonly TextBlock Text;
        public readonly Flyout Details;

        public Host(bool inline = false)
        {
            Bar = new StatusBar(inline ? null : Action, inline) { Text = "Ready" };
            Window = new Window { Content = Bar, Width = 210, Height = 60, FontSize = Compact.Body };
            Window.Show();
            Window.UpdateLayout();
            Text = Bar.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == "Ready");
            Details = Assert.IsType<Flyout>(FlyoutBase.GetAttachedFlyout((Control)Text.Parent!));
        }

        public void Click(Control control)
        {
            var center = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), Window)!.Value;
            Window.MouseMove(center);
            Window.MouseDown(center, MouseButton.Left);
            Window.MouseUp(center, MouseButton.Left);
            Window.UpdateLayout();
        }

        public void Dispose() => Window.Close();
    }

    [AvaloniaFact]
    public void LongReadoutLeavesActionsReachable()
    {
        using var h = new Host();
        var action = h.Action.Bounds;
        int clicks = 0;
        h.Action.Click += (_, _) => clicks++;
        h.Bar.Text = new string('W', 160);
        h.Window.UpdateLayout();
        Assert.Equal(34, h.Bar.Bounds.Height);
        Assert.Equal(action, h.Action.Bounds);
        Assert.True(h.Text.Bounds.Width > 0);
        Assert.True(h.Text.TranslatePoint(new Point(h.Text.Bounds.Width, 0), h.Action)!.Value.X <= 0);
        Assert.Equal(TextTrimming.CharacterEllipsis, h.Text.TextTrimming);
        Assert.Equal(h.Bar.Text, AutomationProperties.GetName(h.Text));
        h.Click(h.Action);
        Assert.Equal(1, clicks);
        Assert.False(h.Details.IsOpen);
        h.Window.RequestedThemeVariant = ThemeVariant.Dark;
        Assert.Same(Compact.Dark.Divider, h.Bar.BorderBrush);
        h.Bar.Text = "";
        h.Window.UpdateLayout();
        Assert.Equal(action, h.Action.Bounds);
    }

    [AvaloniaFact]
    public void TappingShortenedTextShowsTheFullLiveMessage()
    {
        using var h = new Host();
        h.Bar.Text = "A deliberately long layer name that should be truncated in a narrow footer";
        h.Window.UpdateLayout();
        h.Click(h.Text);
        Assert.True(h.Details.IsOpen);
        var full = Assert.IsType<TextBlock>(h.Details.Content);
        Assert.Equal(h.Bar.Text, full.Text);
        h.Bar.Text = "New status";
        Assert.Equal(h.Bar.Text, full.Text);
        h.Window.Content = null;
        Assert.False(h.Details.IsOpen);
    }

    [AvaloniaFact]
    public void InlineStatusIsRightAlignedAndShortTextNeedsNoPopup()
    {
        using var h = new Host(inline: true);
        Assert.Equal(TextAlignment.Right, h.Text.TextAlignment);
        Assert.Equal(default, h.Bar.BorderThickness);
        Assert.Equal(default, h.Bar.Padding);
        h.Click(h.Text);
        Assert.False(h.Details.IsOpen);
        h.Bar.Text = "Pen detected";
        h.Window.UpdateLayout();
        Assert.Equal("Pen detected", h.Text.Text);
    }
}
