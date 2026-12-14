using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Pen.Core;

namespace Pen.Controls;

/// <summary>Foreground swatch and editable hex. The host owns any companion controls.</summary>
public sealed class ColorValueEditor : StackPanel
{
    private readonly Border swatch = new()
    {
        Width = 28, Height = 26, CornerRadius = new(4), BorderThickness = new(1),
        BorderBrush = Brushes.SlateGray, VerticalAlignment = VerticalAlignment.Center
    };
    private readonly TextBox editor = new()
    {
        Width = 100, MinHeight = 0, Height = 26, Padding = new(6, 1),
        VerticalContentAlignment = VerticalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        PlaceholderText = "#RRGGBB"
    };
    private uint value;
    private bool syncing;

    public event Action<uint>? Committed;
    public event Action<uint>? Canceled;
    public bool IsEditing { get; private set; }

    /// <summary>Committed RGB, red in the low byte. External writes silently replace a draft.</summary>
    public uint Value
    {
        get => value;
        set
        {
            if (value > 0xffffff) throw new ArgumentOutOfRangeException(nameof(value));
            this.value = value;
            IsEditing = false;
            syncing = true;
            try { editor.Text = ColorHex.Format(value); }
            finally { syncing = false; }
            Show(value);
        }
    }

    public ColorValueEditor(uint initial, Control? accessory = null)
    {
        Orientation = Orientation.Horizontal;
        Spacing = Compact.Gap;
        Height = Compact.Row;
        Focusable = true;
        IsTabStop = false;
        Children.Add(swatch);
        if (accessory != null) Children.Add(accessory);
        Children.Add(editor);
        AutomationProperties.SetName(editor, "Foreground color");
        AutomationProperties.SetHelpText(editor, "Enter #RGB or #RRGGBB. Escape cancels.");
        ToolTip.SetTip(editor, "#RGB or #RRGGBB");
        Value = initial;
        editor.TextChanging += (_, _) =>
        {
            if (syncing) return;
            IsEditing = true;
            Show(ColorHex.TryParse(editor.Text, out var rgb) ? rgb : value);
        };
        editor.LostFocus += (_, _) => Commit();
        editor.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key is not (Key.Enter or Key.Escape)) return;
            e.Handled = true;
            if (e.Key == Key.Enter) Commit();
            else Cancel();
            Focus();
        }, RoutingStrategies.Tunnel);
        DetachedFromVisualTree += (_, _) => Cancel();
    }

    private void Show(uint rgb)
    {
        swatch.Background = new SolidColorBrush(Color.FromRgb((byte)rgb, (byte)(rgb >> 8), (byte)(rgb >> 16)));
        ToolTip.SetTip(swatch, ColorHex.Format(rgb));
    }

    public void Commit()
    {
        if (!IsEditing) return;
        if (!ColorHex.TryParse(editor.Text, out var rgb)) { Cancel(); return; }
        bool changed = value != rgb;
        Value = rgb;
        if (changed) Committed?.Invoke(rgb);
    }

    public void Cancel()
    {
        if (!IsEditing) return;
        Value = value;
        Canceled?.Invoke(value);
    }
}
