using Avalonia.Controls;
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

    public PreviewExamples(Action<string> log)
    {
        Spacing = Compact.Gap;
        var tool = new CompactSelector<Tool>("Brush", Enum.GetValues<Tool>(), Tool.Round, labelWidth: 60);
        var settings = new Settings { Size = 38 };
        void Paint() => preview.Update(tool.Value, settings, 0xDB6025, ramp);
        tool.Changed += t => { Paint(); log($"Preview    {t}"); };
        Children.Add(tool);
        Children.Add(preview);
        void Add(string key, int min, int max, double initial, Action<double> change)
        {
            var field = new NumericSetting(key, min, max, initial);
            void Apply(double value) { change(value); Paint(); }
            field.Preview += Apply;
            field.Canceled += Apply;
            field.Committed += n => log($"{key}   {n}");
            Children.Add(field);
        }
        Add("Size", 1, 100, settings.Size, n => settings.Size = n);
        Add("Opacity", 0, 100, 100, n => settings.Opacity = n / 100);
        Add("Bend", -100, 100, 0, n => settings.Bend = n / 100);
        Paint();
    }

    public void Dispose() => preview.Dispose();
}
