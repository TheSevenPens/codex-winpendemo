using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Pen.Controls;

/// <summary>A compact command button. ToolGroup owns the selected state.</summary>
public sealed class ToolButton : Button
{
    protected override Type StyleKeyOverride => typeof(Button);
    public string Id { get; }
    public bool IsSelected { get; private set; }

    public ToolButton(string id, string label, object content, double width = 52)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        Id = id;
        Content = content;
        Width = width;
        Height = Compact.Row;
        MinWidth = MinHeight = 0;
        Padding = new(6, 1);
        CornerRadius = new(4);
        VerticalContentAlignment = VerticalAlignment.Center;
        HorizontalContentAlignment = HorizontalAlignment.Center;
        AutomationProperties.SetName(this, label);
        ToolTip.SetTip(this, label);
    }

    internal void Select(bool selected)
    {
        if (selected == IsSelected) return;
        IsSelected = selected;
        AutomationProperties.SetHelpText(this, selected ? "Selected" : "Not selected");
        if (selected)
        {
            Background = BorderBrush = Compact.Accent;
            Foreground = Brushes.White;
        }
        else
        {
            ClearValue(BackgroundProperty);
            ClearValue(BorderBrushProperty);
            ClearValue(ForegroundProperty);
        }
    }
}
