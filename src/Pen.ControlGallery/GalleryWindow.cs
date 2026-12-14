using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Pen.Controls;
using Pen.Core;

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
        Height = 660;
        MinWidth = 740;
        MinHeight = 410;
        FontSize = Compact.Body;

        var dark = new CheckBox { Content = "Dark theme", IsChecked = ActualThemeVariant == ThemeVariant.Dark };
        dark.IsCheckedChanged += (_, _) => RequestedThemeVariant =
            dark.IsChecked == true ? ThemeVariant.Dark : ThemeVariant.Light;
        var page = new CompactSelector<string>("Page", ["Selectors", "Layers", "Brush controls"], "Selectors",
            fieldWidth: 164, labelWidth: 72);
        var width = new CompactSelector<int>("Width", [210, 260, 320, 380], 260,
            n => $"{n} DIPs", fieldWidth: 164, labelWidth: 72);
        samples.Width = width.Value;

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
        var layers = new LayerExamples(Log) { Width = samples.Width };
        var examples = new StackPanel { Width = samples.Width, Children = { BuildColorExample(enabled), BuildToolExamples(enabled), brush, help } };
        var selectors = BuildSelectorExamples();
        selectors.Width = samples.Width;
        width.Changed += n => layers.Width = examples.Width = samples.Width = selectors.Width = n;
        enabled.IsCheckedChanged += (_, _) => layers.IsEnabled = selectors.IsEnabled = enabled.IsChecked == true;

        preview.Child = selectors;
        var left = new StackPanel { Margin = new(16, 10), Spacing = 12 };
        left.Children.Add(Header("Control gallery", dark));
        left.Children.Add(new StackPanel { Spacing = Compact.Gap, Children =
        {
            page, new WrapPanel { ItemSpacing = 14, Children = { width, enabled } }
        } });
        left.Children.Add(preview);
        const string selectorTips = "Change either brush to update both lists. Try the longest preset at 210 DIPs, then use Reset to restore the defaults.";
        var tips = new TextBlock { Text = selectorTips, Opacity = .8, LineHeight = 19, TextWrapping = TextWrapping.Wrap };
        left.Children.Add(tips);
        page.Changed += choice =>
        {
            preview.Child = choice switch { "Layers" => layers, "Brush controls" => examples, _ => selectors };
            tips.Text = choice switch
            {
                "Layers" => "Tap a name to select. Drag the Stage 2B handle to reorder. Visibility and locks act on their own row. Both lists share one document.",
                "Brush controls" => "Try #F80, use 1–3 for tips, or drag a slider. Enter applies and Escape cancels.",
                _ => selectorTips
            };
        };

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

    private StackPanel BuildSelectorExamples()
    {
        string[] brushes = ["Width", "Opacity", "Tilt direction", "Tilt amount", "Rotation"];
        var api = new CompactSelector<string>("Input API", ["Avalonia Pointer"], "Avalonia Pointer", labelWidth: 72);
        var brush = new CompactSelector<string>("Brush", brushes, "Width", labelWidth: 72);
        var peer = new CompactSelector<string>("Linked", brushes, "Width", labelWidth: 72);
        var preset = new CompactSelector<int>("Preset", [1, 2, 3], 1,
            n => n switch { 1 => "Round", 2 => "Soft pencil", _ => "Fine ink with pressure taper" }, labelWidth: 72);
        var disabled = new CompactSelector<string>("Disabled", brushes, "Opacity", labelWidth: 72) { IsEnabled = false };
        brush.Changed += value => { peer.Value = value; Log($"Brush      {value}"); };
        peer.Changed += value => { brush.Value = value; Log($"Linked     {value}"); };
        preset.Changed += value => Log($"Preset     {value}");
        var reset = new Button { Content = "Reset", MinHeight = 0, Height = Compact.Selector };
        reset.Click += (_, _) => { brush.Value = peer.Value = "Width"; preset.Value = 1; };
        return new StackPanel
        {
            Children =
            {
                new CollapsibleSection("Selectors", new StackPanel { Spacing = Compact.Gap,
                    Children = { api, brush, peer, preset, disabled } }, reset)
            }
        };
    }

    private Control BuildColorExample(CheckBox enabled)
    {
        uint background = 0x0044ff;
        var back = new Border { Width = 26, Height = 26, BorderThickness = new(1),
            BorderBrush = Brushes.SlateGray, CornerRadius = new(4) };
        var swap = new Button { Content = "⇆", Width = 30, MinWidth = 0, MinHeight = 0, Height = 26,
            Padding = new(0), HorizontalContentAlignment = HorizontalAlignment.Center };
        ToolTip.SetTip(swap, "Swap colors");
        AutomationProperties.SetName(swap, "Swap colors");
        var pair = new StackPanel { Orientation = Orientation.Horizontal, Spacing = Compact.Gap, Children = { back, swap } };
        var color = new ColorValueEditor(0xcc6633, pair);
        var channels = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Opacity = .8 };
        void Refresh()
        {
            uint n = color.Value;
            channels.Text = $"R {(byte)n}   G {(byte)(n >> 8)}   B {(byte)(n >> 16)}";
            back.Background = new SolidColorBrush(Color.FromRgb((byte)background, (byte)(background >> 8), (byte)(background >> 16)));
            ToolTip.SetTip(back, ColorHex.Format(background));
        }
        Refresh();
        color.Committed += n => { Refresh(); Log($"Committed  {ColorHex.Format(n)}"); };
        color.Canceled += n => Log($"Canceled   {ColorHex.Format(n)}");
        swap.Click += (_, _) =>
        {
            (color.Value, background) = (background, color.Value);
            Refresh();
            Log($"Swap       {ColorHex.Format(color.Value)}");
        };
        enabled.IsCheckedChanged += (_, _) => color.IsEnabled = enabled.IsChecked == true;
        return new CollapsibleSection("Color", color, channels);
    }

    private Control BuildToolExamples(CheckBox enabled)
    {
        static PathIcon Tip(string path) => new() { Width = 15, Height = 15, Data = Geometry.Parse(path) };
        var tips = new ToolGroup(
            new ToolButton("Round", "Round (1)", Tip("M8 0 A8 8 0 1 1 8 16 A8 8 0 1 1 8 0 Z"), 48),
            new ToolButton("Square", "Square (2)", Tip("M0 0 H16 V16 H0 Z"), 48),
            new ToolButton("Diamond", "Diamond", Tip("M8 0 L16 8 8 16 0 8 Z"), 48) { IsEnabled = false },
            new ToolButton("Triangle", "Triangle (3)", Tip("M8 0 L16 16 0 16 Z"), 48));
        var modes = new ToolGroup(new ToolButton("Paint", "Paint", "Paint", 100),
            new ToolButton("Erase", "Erase", "Erase", 100));
        var current = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Opacity = .8 };
        void Refresh() => current.Text = $"{tips.SelectedId} · {modes.SelectedId}";
        Refresh();
        tips.Invoked += id => { Refresh(); Log($"Tip        {id}"); };
        modes.Invoked += id => { Refresh(); Log($"Mode       {id}"); };
        var content = new StackPanel { Spacing = Compact.Gap, Children = { tips, modes } };
        enabled.IsCheckedChanged += (_, _) => content.IsEnabled = enabled.IsChecked == true;
        KeyDown += (_, e) =>
        {
            if (e.Source is TextBox || e.KeyModifiers != KeyModifiers.None ||
                TopLevel.GetTopLevel(content) == null || !content.IsEffectivelyEnabled || !content.IsEffectivelyVisible) return;
            var id = e.Key switch { Key.D1 => "Round", Key.D2 => "Square", Key.D3 => "Triangle", _ => null };
            if (id == null) return;
            tips.SelectedId = id;
            Refresh();
            Log($"Shortcut   {id}");
            e.Handled = true;
        };
        return new CollapsibleSection("Tools", content, current);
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
