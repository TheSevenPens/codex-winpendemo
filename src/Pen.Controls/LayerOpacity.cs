using Pen.Core;

namespace Pen.Controls;

public static class LayerOpacity
{
    public static NumericSetting Create(Document document, Action repaint, Action updateLabel, int labelWidth = 65)
        => Create(()=>document,repaint,updateLabel,labelWidth);
    public static NumericSetting Create(Func<Document> active, Action repaint, Action updateLabel, int labelWidth = 65)
    {
        var row = new NumericSetting("Opacity", 0, 100, active().Current.Opacity * 100,
            unit: "%", accessibleName: "Layer opacity", labelWidth: labelWidth);
        row.Preview += percent =>
        {
            var opacity = percent / 100;
            active().PreviewOpacity(opacity == active().Current.Opacity ? null : opacity);
            repaint();
        };
        row.Canceled += _ =>
        {
            active().PreviewOpacity(null);
            repaint();
        };
        row.Committed += percent =>
        {
            active().PreviewOpacity(null);
            active().SetOpacity(active().Current, percent / 100);
            updateLabel();
            repaint();
        };
        return row;
    }
}
