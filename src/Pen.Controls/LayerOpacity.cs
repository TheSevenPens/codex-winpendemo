using Pen.Core;

namespace Pen.Controls;

public static class LayerOpacity
{
    public static NumericSetting Create(Document document, Action repaint, Action updateLabel, int labelWidth = 65)
    {
        var row = new NumericSetting("Opacity", 0, 100, document.Current.Opacity * 100,
            unit: "%", accessibleName: "Layer opacity", labelWidth: labelWidth);
        row.Preview += percent =>
        {
            var opacity = percent / 100;
            document.PreviewOpacity(opacity == document.Current.Opacity ? null : opacity);
            repaint();
        };
        row.Canceled += _ =>
        {
            document.PreviewOpacity(null);
            repaint();
        };
        row.Committed += percent =>
        {
            document.PreviewOpacity(null);
            document.SetOpacity(document.Current, percent / 100);
            updateLabel();
            repaint();
        };
        return row;
    }
}
