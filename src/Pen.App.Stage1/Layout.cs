using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

namespace Pen.App.Stage1;

public sealed partial class TesterWindow
{
    private readonly StackPanel panel = new() { Margin = new(12, 4, 12, 10), VerticalAlignment = VerticalAlignment.Top };
    private readonly List<Border> sections = [];
    private readonly List<Action> toggles = [];

    private void BuildLayout()
    {
        FontSize = 12;
        var root = new Grid { RowDefinitions = new("40,*"), ColumnDefinitions = new("*,264") };
        var header = new Grid { ColumnDefinitions = new("Auto,Auto,Auto,Auto,Auto,*"), Margin = new(12, 0) };
        void Add(Control control, int column)
        {
            Grid.SetColumn(control, column);
            header.Children.Add(control);
        }
        void Selector(string name, ComboBox box, int column, double width)
        {
            var caption = new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center,
                FontWeight = FontWeight.SemiBold, Margin = new(0, 0, 8, 0), Opacity = .8 };
            box.VerticalAlignment = VerticalAlignment.Center;
            box.Width = width;
            box.MinHeight = 0;
            box.Height = 27;
            box.Margin = new(0, 0, 16, 0);
            box.Padding = new(8, 2);
            box.VerticalContentAlignment = VerticalAlignment.Center;
            Avalonia.Automation.AutomationProperties.SetName(box, name);
            Add(caption, column);
            Add(box, column + 1);
        }
        Selector("Input API", api, 0, 154);
        Selector("Brush", brush, 2, 138);
        var clear = new Button { Content = "Clear", MinHeight = 0, Height = 27,
            Padding = new(14, 1), CornerRadius = new(4), VerticalContentAlignment = VerticalAlignment.Center };
        clear.Click += (_, _) => ClearInk();
        Add(clear, 4);
        status.HorizontalAlignment = HorizontalAlignment.Right;
        status.TextTrimming = TextTrimming.CharacterEllipsis;
        Add(status, 5);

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
            root.Background = Brush.Parse(dark ? "#20252D" : "#F5F7FA");
            divider.Background = sidebar.BorderBrush = Brush.Parse(dark ? "#414A57" : "#C6D0DE");
            foreach (var frame in sections) frame.BorderBrush = sidebar.BorderBrush;
            Resources["ButtonBackground"] = Brush.Parse(dark ? "#313A48" : "#E8EDF4");
            Resources["ButtonBorderBrush"] = sidebar.BorderBrush;
            fields["Pressure"].Foreground = Brush.Parse(dark ? "#80B4FF" : "#1D55CC");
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
        var header = new DockPanel { Height = 28 };
        if (note != null)
        {
            var caption = new TextBlock { Text = note, FontSize = 11, Opacity = .7, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(caption, Dock.Right);
            header.Children.Add(caption);
        }
        var button = new Button { FontSize = 11.5, FontWeight = FontWeight.SemiBold, Opacity = .82,
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new(1, 0), Background = Brushes.Transparent, BorderBrush = Brushes.Transparent };
        void Label() => button.Content = (body.IsVisible ? "▾   " : "▸   ") + title.ToUpperInvariant();
        void Toggle() { body.IsVisible = !body.IsVisible; Label(); }
        Label();
        toggles.Add(Toggle);
        button.Click += (_, _) => Toggle();
        header.Children.Add(button);
        var group = new StackPanel { Children = { header, body } };
        var frame = new Border { Child = group, Padding = new(0, 4, 0, 7), BorderThickness = new(0, 0, 0, 1) };
        sections.Add(frame);
        panel.Children.Add(frame);
    }
}
