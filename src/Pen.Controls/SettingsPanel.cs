using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Pen.Core;

namespace Pen.Controls;

/// <summary>Keep the caption and preview fixed while the settings scroll independently.</summary>
public sealed class SettingsPanel : Border
{
    private readonly TextBlock title = new() { VerticalAlignment = VerticalAlignment.Center,
        FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly Border preview = new();
    private readonly ScrollViewer scroll = new();
    private bool consuming;
    public event Action? Dismissed;

    public SettingsPanel()
    {
        IsVisible = false;
        Padding = new(Compact.Gutter);
        BorderThickness = new(1);
        var close = new Button { Content = "✕", Width = Compact.Row, Height = Compact.Row,
            MinWidth = 0, MinHeight = 0, Padding = new(0), HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(close, "Close settings");
        ToolTip.SetTip(close, "Close settings (Esc)");
        close.Click += (_, _) => Dismiss();
        DockPanel.SetDock(close, Dock.Right);
        var header = new StackPanel { Spacing = Compact.Gap, Children =
            { new DockPanel { Children = { close, title } }, preview } };
        DockPanel.SetDock(header, Dock.Top);
        Child = new DockPanel { Children = { header, scroll } };
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && !e.Handled) { Dismiss(); e.Handled = true; }
        };
        void Theme()
        {
            var colors = Compact.Palette(ActualThemeVariant == ThemeVariant.Dark);
            Background = colors.Surface;
            BorderBrush = colors.Outline;
        }
        ActualThemeVariantChanged += (_, _) => Theme();
        Theme();
    }

    public void Open(string caption, Control previewControl, Control body)
    {
        title.Text = caption;
        AutomationProperties.SetName(this, caption);
        ToolTip.SetTip(title, caption);
        preview.Child = previewControl;
        scroll.Content = body;
        scroll.Offset = default;
        IsVisible = true;
    }

    public void Dismiss(bool consumeContact = false)
    {
        if (!IsVisible) return;
        consuming |= consumeContact;
        IsVisible = false;
        Dismissed?.Invoke();
    }

    // A routed press can hide the panel before the queued pen down arrives.
    public bool Consume(Phase phase, bool outsideOnCanvas)
    {
        if (IsVisible && phase == Phase.Down)
        {
            consuming = true;
            if (outsideOnCanvas) Dismiss();
        }
        if (!consuming) return IsVisible;
        if (phase is Phase.Up or Phase.Cancel) consuming = false;
        return true;
    }

    public void CancelContact() => consuming = false;
}
