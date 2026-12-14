using Pen.Controls;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

namespace Pen.App.Stage1;

public sealed partial class TesterWindow
{
    private readonly StackPanel panel = new() { Margin = new(12, 4, 12, 10), VerticalAlignment = VerticalAlignment.Top };
    private readonly List<CollapsibleSection> sections = [];

    private void BuildLayout()
    {
        FontSize = Compact.Body;
        var root = new Grid { RowDefinitions = new("40,*"), ColumnDefinitions = new("*,264") };
        var header = new Grid { ColumnDefinitions = new("Auto,Auto,Auto,*"), Margin = new(12, 0) };
        void Add(Control control, int column)
        {
            Grid.SetColumn(control, column);
            header.Children.Add(control);
        }
        api.Margin = brush.Margin = new(0, 0, 16, 0);
        Add(api, 0);
        Add(brush, 1);
        var clear = new Button { Content = "Clear", MinHeight = 0, Height = Compact.Selector,
            Padding = new(14, 1), CornerRadius = new(4), VerticalContentAlignment = VerticalAlignment.Center };
        clear.Click += (_, _) => ClearInk();
        Add(clear, 2);
        status.HorizontalAlignment = HorizontalAlignment.Right;
        status.TextTrimming = TextTrimming.CharacterEllipsis;
        Add(status, 3);

        Readouts("Position and rate", "Pointer", "Desktop px", "Canvas px", "Samples/s");
        Readouts("Pen", "Pressure", "Raw / max", "Tilt X, Y", "Azimuth, altitude", "Twist");
        Readouts("Contact", "Buttons", "Cursor", "Eraser", "Proximity");
        fields["Proximity"].Text = "Unavailable";
        Section("Pressure", chart, "Last 180 samples");
        panel.Children.Add(new TextBlock { Text = "Eraser draws red. Touch is ignored. No layers, undo, zoom, colors or saving.",
            TextWrapping = TextWrapping.Wrap, FontSize = 11.5, Opacity = .72, Margin = new(0, 10, 0, 0) });

        var sidebar = new Border { BorderThickness = new(1, 0, 0, 0), Child = new ScrollViewer { Content = panel } };
        var divider = new Border { Height = 1, VerticalAlignment = VerticalAlignment.Bottom };
        Grid.SetColumnSpan(header, 2);
        Grid.SetColumnSpan(divider, 2);
        Grid.SetRow(canvas, 1);
        Grid.SetRow(sidebar, 1);
        Grid.SetColumn(sidebar, 1);
        root.Children.Add(header);
        root.Children.Add(divider);
        root.Children.Add(canvas);
        root.Children.Add(sidebar);
        Content = root;

        void StyleLayout()
        {
            bool dark = ActualThemeVariant == ThemeVariant.Dark;
            var colors = Compact.Palette(dark);
            root.Background = colors.Surface;
            divider.Background = sidebar.BorderBrush = colors.Divider;
            Resources["ButtonBackground"] = colors.Button;
            Resources["ButtonBorderBrush"] = sidebar.BorderBrush;
            fields["Pressure"].Foreground = colors.Emphasis;
        }
        ActualThemeVariantChanged += (_, _) => StyleLayout();
        StyleLayout();
    }

    private void Readouts(string title, params string[] keys)
    {
        var group = new StackPanel();
        foreach (string key in keys)
        {
            var row = new Grid { ColumnDefinitions = new("Auto,*"), MinHeight = 22 };
            row.Children.Add(new TextBlock { Text = key, Opacity = .78, VerticalAlignment = VerticalAlignment.Center });
            var value = new TextBlock { Text = "—", FontFamily = new FontFamily("Consolas"),
                TextAlignment = TextAlignment.Right, TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center, Margin = new(5, 0, 0, 0) };
            Grid.SetColumn(value, 1);
            row.Children.Add(value);
            fields.Add(key, value);
            group.Children.Add(row);
        }
        Section(title, group);
    }

    private void Section(string title, Control body, string? note = null)
    {
        var caption = note == null ? null : new TextBlock { Text = note, FontSize = 11, Opacity = .7,
            VerticalAlignment = VerticalAlignment.Center };
        var section = new CollapsibleSection(title, body, caption, dense: true);
        sections.Add(section);
        panel.Children.Add(section);
    }
}
