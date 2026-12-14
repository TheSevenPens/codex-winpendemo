using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Pen.Controls;

namespace Pen.ControlGallery;

public sealed class GalleryWindow : Window
{
    private readonly StackPanel samples = new() { Spacing = Compact.Gap, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly TextBlock events = new() { FontFamily = new FontFamily("Consolas"), LineHeight = 21 };
    private readonly TextBlock empty = new() { Text = "Edit a value to see events here.", Opacity = .7 };
    private readonly Queue<string> history = new();
    private readonly List<(NumericSetting Row, double Initial)> defaults = [];
    private readonly Border preview = new() { Padding = new(Compact.Gutter), CornerRadius = new(5), BorderThickness = new(1) };
    private readonly Border activity = new() { Padding = new(14, 10), BorderThickness = new(1, 0, 0, 0) };

    public GalleryWindow()
    {
        Title = "Pen Control Gallery";
        Width = 760;
        Height = 440;
        MinWidth = 740;
        MinHeight = 410;
        FontSize = Compact.Body;

        var dark = new CheckBox { Content = "Dark theme", IsChecked = ActualThemeVariant == ThemeVariant.Dark };
        dark.IsCheckedChanged += (_, _) => RequestedThemeVariant =
            dark.IsChecked == true ? ThemeVariant.Dark : ThemeVariant.Light;
        var width = new ComboBox { ItemsSource = new[] { 210, 260, 320, 380 }, SelectedIndex = 1, Width = 82 };
        AutomationProperties.SetName(width, "Row width in DIPs");
        samples.Width = (int)width.SelectedItem!;

        var enabled = new CheckBox { Content = "Enabled", IsChecked = true };
        enabled.IsCheckedChanged += (_, _) => samples.IsEnabled = enabled.IsChecked == true;
        var reset = new Button { Content = "Reset" };
        reset.Click += (_, _) =>
        {
            foreach (var (row, initial) in defaults) row.Value = initial;
        };

        Add("Size", 1, 300, 16, "px");
        Add("Opacity", 0, 100, 100, "%");
        Add("Offset", -100, 100, -100, "%");
        Add("Spacing", 0, 5, 0.25, "px", 0.05, 2);
        Add("Disabled", 0, 100, 40, "%").IsEnabled = false;
        preview.HorizontalAlignment = HorizontalAlignment.Center;
        var brush = new CollapsibleSection("Brush", samples, reset);
        brush.ExpansionChanged += open => Log(open ? "Expanded   Brush" : "Collapsed  Brush");
        var help = new CollapsibleSection("Editing", new TextBlock
        {
            Text = "Drag or type. Enter or leaving the field commits. Esc restores the previous value. ↑ and ↓ step the value.",
            TextWrapping = TextWrapping.Wrap, LineHeight = 18, Opacity = .8
        }, new TextBlock { Text = "Tips", VerticalAlignment = VerticalAlignment.Center, Opacity = .7 },
            dense: true) { IsExpanded = false };
        help.ExpansionChanged += open => Log(open ? "Expanded   Editing" : "Collapsed  Editing");
        var examples = new StackPanel { Width = samples.Width, Children = { brush, help } };
        width.SelectionChanged += (_, _) =>
        {
            if (width.SelectedItem is int n) examples.Width = samples.Width = n;
        };
        preview.Child = examples;
        var left = new StackPanel { Margin = new(16, 10), Spacing = 12 };
        left.Children.Add(Header("Collapsible section", dark));
        left.Children.Add(new WrapPanel
        {
            Orientation = Orientation.Horizontal, ItemSpacing = 8, LineSpacing = 4,
            Children = { new TextBlock { Text = "Width", VerticalAlignment = VerticalAlignment.Center },
                width, new TextBlock { Text = "DIPs", VerticalAlignment = VerticalAlignment.Center }, enabled }
        });
        left.Children.Add(preview);
        left.Children.Add(new TextBlock
        {
            Text = "Tap a heading to fold or expand it. Reset works even when Brush is folded. Open Editing for slider tips.",
            Opacity = .8, LineHeight = 19, TextWrapping = TextWrapping.Wrap
        });

        var clear = new Button { Content = "Clear" };
        var scroll = new ScrollViewer { Content = events };
        clear.Click += (_, _) => { history.Clear(); events.Text = ""; empty.IsVisible = true; };
        var right = new DockPanel();
        var heading = Header("Event log", clear);
        heading.Margin = new(0, 0, 0, 12);
        DockPanel.SetDock(heading, Dock.Top);
        right.Children.Add(heading);
        right.Children.Add(new Grid { Children = { empty, scroll } });
        activity.Child = right;
        Grid.SetColumn(activity, 1);
        Content = new Grid { ColumnDefinitions = new("440,*"), Children = { new ScrollViewer { Content = left }, activity } };
        ActualThemeVariantChanged += (_, _) => ApplyPalette();
        ApplyPalette();
    }

    private static Grid Header(string title, Control action)
    {
        Grid.SetColumn(action, 1);
        return new Grid
        {
            ColumnDefinitions = new("*,Auto"),
            Children = { new TextBlock { Text = title, FontSize = 16, FontWeight = FontWeight.SemiBold,
                VerticalAlignment = VerticalAlignment.Center }, action }
        };
    }

    private NumericSetting Add(string label, double min, double max, double initial, string unit,
        double step = 1, int precision = 0)
    {
        var row = new NumericSetting(label, min, max, initial, step, precision, unit);
        void Record(string kind, double value)
        {
            Log($"{kind,-10} {label,-8} {value.ToString($"F{precision}")} {unit}");
        }
        row.Preview += n => Record("Preview", n);
        row.Committed += n => Record("Committed", n);
        row.Canceled += n => Record("Canceled", n);
        defaults.Add((row, initial));
        samples.Children.Add(row);
        return row;
    }

    private void Log(string message)
    {
        if (history.Count == 100) history.Dequeue();
        history.Enqueue(message);
        empty.IsVisible = false;
        events.Text = string.Join(Environment.NewLine, history.Reverse());
    }

    private void ApplyPalette()
    {
        var colors = Compact.Palette(ActualThemeVariant == ThemeVariant.Dark);
        Background = colors.Surface;
        activity.BorderBrush = preview.BorderBrush = colors.Divider;
        preview.Background = colors.Strip;
        Resources["ButtonBackground"] = colors.Button;
        Resources["ButtonBorderBrush"] = colors.Outline;
    }
}
