using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Styling;

namespace Pen.Controls;

/// <summary>Single-line status with an optional host-owned action area.</summary>
public sealed class StatusBar : Border
{
    private readonly TextBlock readout = new()
    {
        VerticalAlignment = VerticalAlignment.Center,
        MaxLines = 1, TextTrimming = TextTrimming.CharacterEllipsis
    };
    private readonly TextBlock fullText = new() { MaxWidth = 360, TextWrapping = TextWrapping.Wrap };
    private readonly Flyout details;

    public string Text
    {
        get => readout.Text ?? "";
        set
        {
            if (readout.Text == value) return;
            readout.Text = value;
            AutomationProperties.SetName(readout, value);
            if (details.IsOpen) fullText.Text = value;
        }
    }

    public StatusBar(Control? actions = null, bool inline = false)
    {
        Height = Compact.StatusHeight;
        VerticalAlignment = VerticalAlignment.Center;
        ClipToBounds = true;
        if (inline)
        {
            readout.TextAlignment = TextAlignment.Right;
        }
        else
        {
            Padding = new(Compact.Gutter, 0);
            BorderThickness = new(0, 1, 0, 0);
            void ApplyTheme() => BorderBrush = Compact.Palette(ActualThemeVariant == ThemeVariant.Dark).Divider;
            ActualThemeVariantChanged += (_, _) => ApplyTheme();
            ApplyTheme();
        }

        var hitArea = new Border { Child = readout, Background = Brushes.Transparent, ClipToBounds = true };
        var layout = new Grid { ColumnDefinitions = new("*,Auto"), Children = { hitArea } };
        if (actions != null)
        {
            hitArea.Margin = new(0, 0, Compact.Gap, 0);
            actions.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(actions, 1);
            layout.Children.Add(actions);
        }
        Child = layout;

        details = new Flyout { Content = fullText };
        FlyoutBase.SetAttachedFlyout(hitArea, details);
        hitArea.Tapped += (_, _) =>
        {
            if (readout.TextLayout.TextLines.FirstOrDefault()?.HasCollapsed != true) return;
            fullText.Text = Text;
            FlyoutBase.ShowAttachedFlyout(hitArea);
        };
        DetachedFromVisualTree += (_, _) => details.Hide();
    }
}
