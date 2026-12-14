using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Pen.Controls;

namespace Pen.ControlGallery;

public sealed partial class GalleryWindow
{
    public IEnumerable<(string Page, int Width, ThemeVariant Theme, string? Error)> CheckLayouts()
    {
        UpdateLayout();
        ComboBox Selector(string name) => this.GetVisualDescendants().OfType<ComboBox>()
            .Single(c => AutomationProperties.GetName(c) == name);
        var pages = Selector("Page");
        var widths = Selector("Width");
        var dark = this.GetVisualDescendants().OfType<CheckBox>().Single(c => Equals(c.Content, "Dark theme"));
        var original = (pages.SelectedItem, widths.SelectedItem, dark.IsChecked);
        try
        {
            foreach (var theme in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                dark.IsChecked = theme == ThemeVariant.Dark;
                foreach (var page in pages.Items.Cast<string>())
                {
                    pages.SelectedItem = page;
                    foreach (int width in widths.Items.Cast<int>())
                    {
                        widths.SelectedItem = width;
                        UpdateLayout();
                        yield return (page, width, theme, CheckPreview(width, theme));
                    }
                }
            }
        }
        finally
        {
            (pages.SelectedItem, widths.SelectedItem, dark.IsChecked) = original;
            UpdateLayout();
        }
    }

    private string? CheckPreview(int width, ThemeVariant theme)
    {
        double tolerance = 1.01 / RenderScaling;
        if (preview.Child is not Control page || page.Bounds.Height <= 0 ||
            Math.Abs(page.Bounds.Width - width) > tolerance) return $"Unexpected preview bounds {preview.Child?.Bounds}";
        if (page.ActualThemeVariant != theme) return $"Unexpected theme {page.ActualThemeVariant}";
        foreach (var control in page.GetVisualDescendants().OfType<Control>())
        {
            // Slider and scrollbar tracks legitimately collapse one side at either endpoint.
            if (control is RepeatButton && control.FindAncestorOfType<Track>() != null) continue;
            if (!control.IsEffectivelyVisible || control is not
                (Button or Slider or TextBox or ComboBox or NumericSetting or PressureChart or PressureCurveEditor
                or ColorWheel or BrushPreview or ReadoutGrid or ViewControls)) continue;
            if (control.TranslatePoint(default, page) is not { } pos) return $"Detached {control.GetType().Name}";
            var rect = new Rect(pos, control.Bounds.Size);
            if (rect.Width <= 0 || rect.Height <= 0 || rect.X < -tolerance || rect.Right > page.Bounds.Width + tolerance)
                return $"{control.GetType().Name} {AutomationProperties.GetName(control) ?? (control as Button)?.Content?.ToString()} at {rect} outside {page.Bounds.Width}";
        }
        return null;
    }
}
