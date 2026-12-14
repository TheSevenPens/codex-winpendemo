using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Pen.Controls;

/// <summary>Fixed diagnostic rows. Hosts format samples and update the existing value blocks in place.</summary>
public sealed class ReadoutGrid : Grid
{
    public IReadOnlyDictionary<string, TextBlock> Fields { get; }

    public ReadoutGrid(params string[] labels)
    {
        ArgumentNullException.ThrowIfNull(labels);
        var fields = new Dictionary<string, TextBlock>();
        Fields = fields.AsReadOnly();
        ColumnDefinitions = new("Auto,*");
        ColumnDefinitions[0].MaxWidth = 104;
        foreach (var label in labels)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(label);
            var caption = new TextBlock
            {
                Text = label, Opacity = .78, TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center
            };
            var value = new TextBlock
            {
                Text = "—", FontFamily = new FontFamily("Consolas"),
                TextAlignment = TextAlignment.Right, TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center, Margin = new(Compact.Gap, 0, 0, 0)
            };
            fields.Add(label, value);
            AutomationProperties.SetLabeledBy(value, caption);
            SetRow(caption, RowDefinitions.Count);
            SetRow(value, RowDefinitions.Count);
            SetColumn(value, 1);
            RowDefinitions.Add(new RowDefinition(GridLength.Auto) { MinHeight = Compact.ReadoutHeight });
            Children.Add(caption);
            Children.Add(value);
        }
    }
}
