using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

namespace Pen.Controls;

/// <summary>Compact disclosure header with an independent action or readout.</summary>
public sealed class CollapsibleSection : Border
{
    private readonly Control body;

    public bool IsExpanded
    {
        get => body.IsVisible;
        set => body.SetCurrentValue(IsVisibleProperty, value);
    }

    public event Action<bool>? ExpansionChanged;

    public void Toggle() => IsExpanded = !IsExpanded;

    public CollapsibleSection(string title, Control body, Control? accessory = null, bool dense = false)
    {
        this.body = body;
        var caption = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis };
        var button = new Button
        {
            Content = caption, FontWeight = FontWeight.SemiBold, FontSize = Compact.Heading,
            Opacity = dense ? .82 : .78, MinWidth = 0, MinHeight = 0, Height = Compact.Header,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            Padding = new(1, 0), Background = Brushes.Transparent, BorderBrush = Brushes.Transparent
        };
        AutomationProperties.SetName(button, title);
        ToolTip.SetTip(button, title);
        void Refresh()
        {
            caption.Text = (IsExpanded ? "▾   " : "▸   ") + title.ToUpperInvariant();
            AutomationProperties.SetHelpText(button, IsExpanded ? "Expanded. Activate to collapse." : "Collapsed. Activate to expand.");
        }
        Refresh();
        button.Click += (_, _) => Toggle();
        body.PropertyChanged += (_, e) =>
        {
            if (e.Property != IsVisibleProperty) return;
            Refresh();
            ExpansionChanged?.Invoke(IsExpanded);
        };

        var header = new DockPanel { Height = Compact.Header };
        if (accessory != null)
        {
            DockPanel.SetDock(accessory, Dock.Right);
            header.Children.Add(accessory);
        }
        header.Children.Add(button);
        Child = new StackPanel { Spacing = dense ? 0 : Compact.Gap, Children = { header, body } };
        Padding = dense ? new(0, 4, 0, 7) : new(0, 7, 0, 10);
        BorderThickness = new(0, 0, 0, 1);
        void ApplyTheme() => BorderBrush = Compact.Palette(ActualThemeVariant == ThemeVariant.Dark).Divider;
        ActualThemeVariantChanged += (_, _) => ApplyTheme();
        ApplyTheme();
    }
}
