using Avalonia.Controls;
using Avalonia.Layout;
using Pen.Controls;
using Pen.Interaction;

namespace Pen.ControlGallery;

internal sealed class SwatchExamples : StackPanel
{
    public SwatchExamples(Action<string> log)
    {
        var palette = new Palette { RGB = 0xeb6325 };
        uint?[] samples = [0x302010, 0xeb6325, 0x928e0d, 0x57b5fd, 0x4565ef, 0x995abd, null, null];
        samples.CopyTo(palette.Slots, 0);
        var editor = new ColorValueEditor(palette.RGB);
        var wheel = new ColorWheel(palette) { HorizontalAlignment = HorizontalAlignment.Center };
        var compact = new ColorSwatchGrid(palette);
        var large = new ColorSwatchGrid(palette, columns: 4);
        var reset = new Button { Content = "Reset", MinHeight = 0, Height = 26, Padding = new(6, 1) };
        DockPanel.SetDock(reset, Dock.Right);
        Children.Add(new DockPanel { Children = { reset, editor } });
        Children.Add(wheel);
        Children.Add(new CollapsibleSection("Stage 2B", compact));
        Children.Add(new CollapsibleSection("Two rows", large));

        void Refresh()
        {
            editor.Value = palette.RGB;
            wheel.InvalidateVisual();
            compact.Refresh();
            large.Refresh();
        }

        foreach (var grid in new[] { compact, large })
        {
            grid.Picked += index =>
            {
                Refresh();
                log($"Pick {index + 1}     {palette.Hex}");
            };
            grid.FavoritesChanged += () =>
            {
                compact.Refresh();
                large.Refresh();
                log($"Favorites  {palette.Slots.Count(s => s.HasValue)} / {samples.Length} saved");
            };
        }
        wheel.Changed += Refresh;
        wheel.Committed += () => log($"Wheel      {palette.Hex}");
        editor.Committed += rgb =>
        {
            palette.RGB = rgb;
            Refresh();
            log($"Hex        {palette.Hex}");
        };
        reset.Click += (_, _) =>
        {
            samples.CopyTo(palette.Slots, 0);
            palette.RGB = samples[1]!.Value;
            Refresh();
        };
    }
}
