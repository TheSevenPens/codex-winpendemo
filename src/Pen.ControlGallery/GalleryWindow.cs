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

public sealed partial class GalleryWindow : Window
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
        var page = new CompactSelector<string>("Page", ["Settings panel", "Brush preview", "Promotions", "Pressure chart", "Readouts", "Pressure curve", "Color swatches", "Color wheel", "View controls", "Status bar", "Selectors", "Layers", "Brush controls"], "Settings panel",
            fieldWidth: 164, labelWidth: 72);
        var width = new CompactSelector<int>("Width", [210, 260, 320, 380], 260,
            n => $"{n} DIPs", fieldWidth: 164, labelWidth: 72);
        samples.Width = width.Value;

        var enabled = new CheckBox { Content = "Enabled", IsChecked = true };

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
        var examples = new StackPanel { Width = samples.Width, Children = { BuildColorExample(), BuildToolExamples(), brush, help } };
        var previews = new PreviewExamples(Log);
        var settingsExample = new PreviewExamples(Log, inPanel: true);
        Closed += (_, _) => { previews.Dispose(); settingsExample.Dispose(); };
        var pages = new Dictionary<string, Control>
        {
            ["Settings panel"] = settingsExample,
            ["Brush preview"] = previews,
            ["Promotions"] = new PromotionExamples(Log),
            ["Pressure chart"] = new ReadoutExamples(Log, showChart: true),
            ["Readouts"] = new ReadoutExamples(Log),
            ["Pressure curve"] = new PressureExamples(Log),
            ["Color swatches"] = new SwatchExamples(Log),
            ["Color wheel"] = new ColorWheelExample(Log),
            ["View controls"] = new ViewExamples(Log),
            ["Status bar"] = BuildStatusExamples(),
            ["Selectors"] = BuildSelectorExamples(),
            ["Layers"] = layers,
            ["Brush controls"] = examples
        };
        void SetWidth(int n)
        {
            samples.Width = n;
            foreach (var view in pages.Values) view.Width = n;
        }
        SetWidth(width.Value);
        width.Changed += SetWidth;
        enabled.IsCheckedChanged += (_, _) =>
        {
            foreach (var view in pages.Values) view.IsEnabled = enabled.IsChecked == true;
        };
        preview.Child = pages[page.Value];
        var left = new StackPanel { Margin = new(16, 10), Spacing = 12 };
        left.Children.Add(Header("Control gallery", dark));
        left.Children.Add(new StackPanel { Spacing = Compact.Gap, Children =
        {
            page, new WrapPanel { ItemSpacing = 14, Children = { width, enabled } }
        } });
        left.Children.Add(preview);
        const string panelTips = "Scroll the settings below the preview. Drag on the blue area to dismiss. The first contact is blocked through lift. Try again to see an accepted contact.";
        const string previewTips = "Adjust size, opacity and bend on the same pressure ramp. Choose Eraser to reveal the paper through a dark background.";
        const string promotionTips = "Toggle the eye beside a setting to show it in the dock. Edit either copy, then switch brushes and back.";
        const string chartTips = "Drag with a pen to plot the latest 180 samples. Mouse input leaves the trace intact. Ramp fills the chart with example data.";
        const string readoutTips = "Drag in the pad and lift to hold the last sample. Try Long values at 210 DIPs to check wrapping. Mouse input leaves pen fields unavailable.";
        const string pressureTips = "Drag either endpoint or adjust Bend. Press in the test area with your pen to see the response. With a mouse, drag horizontally.";
        const string swatchTips = "Both grids share sample favorites. Tap + to save or a color to pick. Drag to swap. Hold with a pen or right-click to replace or clear.";
        const string wheelTips = "Drag the ring for hue or the triangle for saturation and value. Try Gray, change hue, then raise saturation. Esc cancels a drag.";
        const string viewTips = "Try a zoom preset, enter an angle, or mirror the sailboat. Double-tap the angle to reset rotation. Fit restores the whole drawing.";
        const string statusTips = "Tap shortened text for the full message. Change the sample input or zoom, then try a narrower width. The action buttons stay in place.";
        var tips = new TextBlock { Text = panelTips, Opacity = .8, LineHeight = 19, TextWrapping = TextWrapping.Wrap };
        left.Children.Add(tips);
        page.Changed += choice =>
        {
            preview.Child = pages[choice];
            tips.Text = choice switch
            {
                "Layers" => "Tap a name to select. Drag the Stage 2B handle to reorder. Visibility and locks act on their own row. Both lists share one document.",
                "Brush controls" => "Try #F80, use 1–3 for tips, or drag a slider. Enter applies and Escape cancels.",
                "Selectors" => "Change either brush to update both lists. Try the longest preset at 210 DIPs, then use Reset to restore the defaults.",
                "Status bar" => statusTips,
                "View controls" => viewTips,
                "Color wheel" => wheelTips,
                "Color swatches" => swatchTips,
                "Pressure curve" => pressureTips,
                "Readouts" => readoutTips,
                "Pressure chart" => chartTips,
                "Promotions" => promotionTips,
                "Brush preview" => previewTips,
                _ => panelTips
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

    private StackPanel BuildStatusExamples()
    {
        var input = new CompactSelector<string>("Input", ["Pen", "Mouse", "Touch", "Idle"], "Pen", labelWidth: 65);
        var inline = new StatusBar(inline: true) { Text = "Pen detected" };
        input.Changed += device =>
        {
            inline.Text = device switch
            {
                "Mouse" => "Mouse: no pressure", "Touch" => "Touch ignored",
                "Idle" => "No new samples", _ => "Pen detected"
            };
            Log($"Input      {inline.Text}");
        };

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3 };
        var painter = new StatusBar(actions);
        int zoom = 100;
        void Refresh() => painter.Text = $"{zoom}% · 0° · Round 16 px · Sketch · 4000 × 3000";
        Refresh();
        foreach (var (caption, name, step) in new[] { ("−", "Zoom out", -25), ("100%", "Actual size", 0), ("+", "Zoom in", 25) })
        {
            var button = new Button { Content = caption, MinWidth = 26, MinHeight = 0,
                Height = 26, Padding = new(5, 1), HorizontalContentAlignment = HorizontalAlignment.Center };
            AutomationProperties.SetName(button, name);
            ToolTip.SetTip(button, name);
            button.Click += (_, _) =>
            {
                zoom = step == 0 ? 100 : Math.Clamp(zoom + step, 25, 400);
                Refresh();
                Log($"Zoom       {zoom}%");
            };
            actions.Children.Add(button);
        }

        return new StackPanel
        {
            Children =
            {
                new CollapsibleSection("Stage 1", new StackPanel { Children = { input, inline } }),
                new CollapsibleSection("Stage 2A / 2B", painter),
                new CollapsibleSection("Long message", new StatusBar
                {
                    Text = "The selected layer is locked. Unlock it or choose another layer to continue painting."
                })
            }
        };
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

    private Control BuildColorExample()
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
        var channels = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Opacity = .8,
            MaxWidth = 135, TextTrimming = TextTrimming.CharacterEllipsis };
        void Refresh()
        {
            uint n = color.Value;
            channels.Text = $"R {(byte)n}   G {(byte)(n >> 8)}   B {(byte)(n >> 16)}";
            ToolTip.SetTip(channels, channels.Text);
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
        return new CollapsibleSection("Color", color, channels);
    }

    private Control BuildToolExamples()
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
