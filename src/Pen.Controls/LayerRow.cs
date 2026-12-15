using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Layer = Pen.Core.Layer;

namespace Pen.Controls;

public enum LayerAction { Select, Visibility, Lock, AlphaLock, Rename }

/// <summary>A single layer. The host supplies the thumbnail and handles requests.</summary>
public sealed class LayerRow : Border
{
    private static readonly FontFamily Symbols = new("Segoe Fluent Icons, Segoe MDL2 Assets");
    private static readonly IBrush Highlight = Brush.Parse("#302563EB");
    private readonly TextBlock title = new() { TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock percent = new() { Opacity = .8, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button eye;
    private readonly Button? padlock, alpha;
    private readonly Grid details = new() { Background = Brushes.Transparent };
    internal TextBlock? Grip { get; }
    public Layer Layer { get; }
    public bool IsSelected { get; private set; }
    public event Action<Layer, LayerAction>? Requested;

    public LayerRow(Layer layer, bool advanced = false, Control? thumbnail = null)
    {
        Layer = layer;
        CornerRadius = new(4);
        BorderThickness = new(1);
        Padding = new(3, 4);
        Margin = new(0, 2);
        Height = advanced ? 40 : 36;
        var line = new DockPanel();
        Child = line;
        if (advanced)
        {
            Grip = new TextBlock { Text = "≡", FontSize = 16, Width = 18, Background = Brushes.Transparent,
                VerticalAlignment = VerticalAlignment.Stretch, LineHeight = 28, Cursor = new(StandardCursorType.SizeNorthSouth) };
            ToolTip.SetTip(Grip, "Drag to reorder");
            line.Children.Add(Grip);
        }
        eye = Toggle(LayerAction.Visibility);
        if (advanced)
        {
            padlock = Toggle(LayerAction.Lock);
            alpha = Toggle(LayerAction.AlphaLock);
            alpha.Content = "▣";
            alpha.ClearValue(Button.FontFamilyProperty);
        }

        if (thumbnail != null)
        {
            details.ColumnDefinitions = new("Auto,*");
            thumbnail.Margin = new(3, 0, 5, 0);
            details.Children.Add(thumbnail);
            Grid.SetColumn(title, 1);
            Grid.SetColumn(percent, 1);
        }
        if (advanced)
        {
            title.VerticalAlignment = VerticalAlignment.Top;
            percent.VerticalAlignment = VerticalAlignment.Bottom;
            percent.FontSize = 10;
            title.DoubleTapped += (_, _) => Requested?.Invoke(Layer, LayerAction.Rename);
        }
        else
        {
            title.VerticalAlignment = VerticalAlignment.Center;
            details.ColumnDefinitions = new(thumbnail == null ? "*,Auto" : "Auto,*,Auto");
            Grid.SetColumn(percent, details.ColumnDefinitions.Count - 1);
            title.Margin = new(6, 0, 4, 0);
            percent.HorizontalAlignment = HorizontalAlignment.Right;
        }
        details.Children.Add(title);
        details.Children.Add(percent);
        line.Children.Add(details);
        details.Focusable = true;
        details.PointerPressed += (_, _) =>
        {
            details.Focus();
            Requested?.Invoke(Layer, LayerAction.Select);
        };
        details.KeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Enter or Key.Space)) return;
            e.Handled = true;
            Requested?.Invoke(Layer, LayerAction.Select);
        };
        ActualThemeVariantChanged += (_, _) => ApplyTheme();
        Refresh(false);

        Button Toggle(LayerAction action)
        {
            var button = new Button { Width = 26, Height = 26, MinWidth = 0, MinHeight = 0, Padding = new(0),
                Margin = new(0, 0, 1, 0), FontFamily = Symbols, FontSize = 14, CornerRadius = new(4),
                VerticalContentAlignment = VerticalAlignment.Center, HorizontalContentAlignment = HorizontalAlignment.Center,
                BorderBrush = Brushes.Transparent };
            button.Click += (_, _) => Requested?.Invoke(Layer, action);
            line.Children.Add(button);
            return button;
        }
    }

    public void SetDescription(string text)
    {
        percent.Text=text;
        ToolTip.SetTip(details,Layer.Name+" · "+text);
        if(alpha!=null)alpha.IsVisible=Layer.Kind==Pen.Core.LayerKind.Paint;
    }

    public void Refresh(bool selected)
    {
        IsSelected = selected;
        title.Text = (Layer.Vector?"◇ ":"")+(Layer.Reference?"Ref · ":"")+Layer.Name;
        title.FontWeight = selected ? FontWeight.SemiBold : FontWeight.Normal;
        percent.Text = Layer.Opacity.ToString("P0");
        ToolTip.SetTip(details, Layer.Name);
        AutomationProperties.SetName(details, $"Select {Layer.Name}, {percent.Text}");
        AutomationProperties.SetHelpText(details, selected ? "Selected" : "Not selected");
        eye.Content = Layer.Visible ? "\uE7B3" : "\uED1A";
        Mark(eye, Layer.Visible, Layer.Visible ? "Hide" : "Show");
        if (padlock != null && alpha != null)
        {
            padlock.Content = Layer.Locked ? "\uE72E" : "\uE785";
            Mark(padlock, Layer.Locked, Layer.Locked ? "Unlock" : "Lock");
            Mark(alpha, Layer.AlphaLock, Layer.AlphaLock ? "Unlock alpha for" : "Lock alpha for");
        }
        ApplyTheme();

        void Mark(Button button, bool on, string verb)
        {
            string label = $"{verb} {Layer.Name}";
            AutomationProperties.SetName(button, label);
            ToolTip.SetTip(button, label);
            button.Background = on ? Highlight : Brushes.Transparent;
            button.Opacity = on ? 1 : .58;
        }
    }

    private void ApplyTheme()
    {
        var palette = Compact.Palette(ActualThemeVariant == ThemeVariant.Dark);
        BorderBrush = IsSelected ? Compact.Accent : Brushes.Transparent;
        Background = IsSelected ? palette.Selected : palette.Item;
    }
}
