using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Input;
using Avalonia.Automation;
using Pen.Controls;
using Pen.Core;
using Pen.Interaction;

namespace Pen.ControlGallery;

internal sealed class PreviewExamples : StackPanel, IDisposable
{
    private readonly BrushPreview preview = new();
    private readonly Sample[] ramp = Enumerable.Range(0, 101).Select(i => new Sample
    {
        X = 10 + 2 * i, Y = 40 + 10 * Math.Sin(.06 * i), Pressure = i / 100d,
        Phase = i == 0 ? Phase.Down : Phase.Move, Microseconds = i * 5000
    }).ToArray();

    public PreviewExamples(Action<string> log, bool inPanel = false)
    {
        Spacing = Compact.Gap;
        var tool = new CompactSelector<Tool>("Brush", Enum.GetValues<Tool>(), Tool.Round, labelWidth: 60);
        var settings = new Settings { Size = 38 };
        void Paint() => preview.Update(tool.Value, settings, 0xDB6025, ramp);
        tool.Changed += t => { Paint(); log($"Preview    {t}"); };
        var body = new StackPanel { Spacing = Compact.Gap };
        if (inPanel)
        {
            var panel = new SettingsPanel { Height = 260, Focusable = true };
            var open = new Button { Content = "Open settings", HorizontalAlignment = HorizontalAlignment.Center };
            void Show()
            {
                open.IsVisible = false;
                panel.Open("Brush settings", preview, body);
            }
            open.Click += (_, _) => { Show(); panel.Focus(); };
            panel.Dismissed += () => { open.IsVisible = true; open.Focus(); log("Dismissed  Settings"); };
            var area = new Border { Height = 60, Background = Compact.Accent, CornerRadius = new(4),
                Child = new TextBlock { Text = "Test outside contact", Foreground = Avalonia.Media.Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            AutomationProperties.SetName(area, "Test outside contact");
            IPointer? active = null;
            area.PointerPressed += (_, e) =>
            {
                if (active != null) return;
                active = e.Pointer;
                active.Capture(area);
                log(panel.Consume(Phase.Down, true) ? "Blocked    Down" : "Accepted   Down");
            };
            area.PointerMoved += (_, e) => { if (active == e.Pointer) panel.Consume(Phase.Move, true); };
            area.PointerReleased += (_, e) =>
            {
                if (active != e.Pointer) return;
                log(panel.Consume(Phase.Up, true) ? "Blocked    Up" : "Accepted   Up");
                e.Pointer.Capture(null);
            };
            area.PointerCaptureLost += (_, _) => { active = null; panel.CancelContact(); };
            Children.Add(new Grid { Height = 260, Children = { open, panel } });
            Children.Add(area);
            body.Children.Add(tool);
            Show();
        }
        else
        {
            Children.Add(tool);
            Children.Add(preview);
            Children.Add(body);
        }
        void Add(string key, int min, int max, double initial, Action<double> change)
        {
            var field = new NumericSetting(key, min, max, initial);
            void Apply(double value) { change(value); Paint(); }
            field.Preview += Apply;
            field.Canceled += Apply;
            field.Committed += n => log($"{key}   {n}");
            body.Children.Add(field);
        }
        Add("Size", 1, 100, settings.Size, n => settings.Size = n);
        Add("Opacity", 0, 100, 100, n => settings.Opacity = n / 100);
        Add("Bend", -100, 100, 0, n => settings.Bend = n / 100);
        if (inPanel)
        {
            Add("Taper", 0, 200, 0, n => settings.Taper = n);
            Add("Min width", 0, 40, settings.Minimum, n => settings.Minimum = n);
        }
        Paint();
    }

    public void Dispose() => preview.Dispose();
}
