using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace Pen.Controls;

/// <summary>The host owns per-brush preferences. Only user activation requests a change.</summary>
public sealed class PromotionToggle : ToggleButton
{
    protected override Type StyleKeyOverride => typeof(ToggleButton);
    public string Setting { get; }
    public event Action<bool>? Requested;

    public PromotionToggle(string setting, bool promoted)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(setting);
        Setting = setting;
        Width = Height = Compact.Row;
        MinWidth = MinHeight = 0;
        Padding = new(2);
        Margin = new(0, 0, Compact.Gap, 0);
        HorizontalContentAlignment = HorizontalAlignment.Center;
        VerticalContentAlignment = VerticalAlignment.Center;
        Content = "\uE7B3";
        FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        FontSize = 14;
        AutomationProperties.SetName(this, $"Show {setting} in dock");
        void Refresh() => ToolTip.SetTip(this, IsChecked == true
            ? $"Hide {setting} from dock" : $"Show {setting} in dock");
        IsCheckedChanged += (_, _) => Refresh();
        IsChecked = promoted;
        Refresh();
        Click += (_, _) => Requested?.Invoke(IsChecked == true);
    }
}
