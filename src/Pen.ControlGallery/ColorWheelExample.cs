using Avalonia.Controls;
using Avalonia.Layout;
using Pen.Controls;
using Pen.Interaction;

namespace Pen.ControlGallery;

internal sealed class ColorWheelExample : StackPanel
{
    private readonly Palette palette = new() { RGB = 0xeb6325 };
    private readonly ColorWheel wheel;
    private readonly ColorValueEditor editor;
    private readonly NumericSetting hue, saturation, value;

    public ColorWheelExample(Action<string> log)
    {
        Spacing = Compact.Gap;
        wheel = new ColorWheel(palette) { HorizontalAlignment = HorizontalAlignment.Center };
        SizeChanged += (_, e) =>
        {
            if (e.NewSize.Width > 0) wheel.Width = wheel.Height = Math.Min(320, e.NewSize.Width);
        };
        editor = new ColorValueEditor(palette.RGB);
        var gray = new Button { Content = "Gray", Height = 26, MinHeight = 0, Padding = new(6, 1) };
        DockPanel.SetDock(gray, Dock.Right);
        Children.Add(new DockPanel { Children = { gray, editor } });
        Children.Add(wheel);
        hue = Field("Hue", 359, "°", n => palette.Hue = n);
        saturation = Field("Saturation", 100, "%", n => palette.Saturation = n / 100);
        value = Field("Value", 100, "%", n => palette.Value = n / 100);
        Refresh();

        wheel.Changed += () => Refresh();
        wheel.Committed += () => log($"Wheel  {palette.Hex}  {palette.Hue:0.#}°");
        wheel.Canceled += () => log($"Canceled   {palette.Hex}");
        editor.Committed += rgb =>
        {
            palette.RGB = rgb;
            Refresh();
            log($"Hex        {palette.Hex}");
        };
        gray.Click += (_, _) =>
        {
            palette.RGB = 0x808080;
            Refresh();
            log($"Gray       {palette.Hue:0.#}°");
        };

        NumericSetting Field(string name, int max, string unit, Action<double> set)
        {
            var row = new NumericSetting(name, 0, max, 0, unit: unit, labelWidth: 76);
            void Apply(double n)
            {
                set(n);
                Refresh(row);
            }
            row.Preview += Apply;
            row.Canceled += Apply;
            row.Committed += _ => log($"{name,-11}{palette.Hex}");
            Children.Add(row);
            return row;
        }
    }

    private void Refresh(NumericSetting? source = null)
    {
        editor.Value = palette.RGB;
        if (source != hue) hue.Value = Math.Round(palette.Hue) % 360;
        if (source != saturation) saturation.Value = palette.Saturation * 100;
        if (source != value) value.Value = palette.Value * 100;
        wheel.InvalidateVisual();
    }
}
