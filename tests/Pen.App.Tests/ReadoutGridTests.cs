using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Pen.Controls;

public class ReadoutGridTests
{
    [AvaloniaFact]
    public void RequiresDistinctNonblankLabels()
    {
        Assert.Throws<ArgumentException>(() => new ReadoutGrid("Tilt", "Tilt"));
        Assert.Throws<ArgumentException>(() => new ReadoutGrid(" "));
    }

    [AvaloniaFact]
    public void LongSamplesWrapWithoutMovingColumnsOrOverlappingRows()
    {
        var grid = new ReadoutGrid("Azimuth, altitude", "Buttons", "X") { VerticalAlignment = VerticalAlignment.Top };
        var window = new Window { Width = 420, Height = 400, Content = grid, FontSize = Compact.Body };
        try
        {
            window.Show();
            var buttons = grid.Fields["Buttons"];
            foreach (int width in new[] { 210, 260, 320, 380 })
            {
                grid.Width = width;
                buttons.Text = "—";
                window.UpdateLayout();
                var before = buttons.Bounds;
                buttons.Text = "7 · tip, barrel 1, barrel 2, additional long button description";
                window.UpdateLayout();
                Assert.True(buttons.Bounds.Height > before.Height);
                Assert.Equal(before.X, buttons.Bounds.X);
                double bottom = 0;
                foreach (var (key, field) in grid.Fields)
                {
                    var label = Assert.IsType<TextBlock>(AutomationProperties.GetLabeledBy(field));
                    Assert.Equal(key, label.Text);
                    Assert.Equal(TextAlignment.Right, field.TextAlignment);
                    Assert.Equal(before.X, field.Bounds.X);
                    Assert.Equal(width, field.Bounds.Right);
                    Assert.True(label.Bounds.Right + Compact.Gap <= field.Bounds.Left);
                    Assert.True(Math.Min(field.Bounds.Top, label.Bounds.Top) >= bottom);
                    bottom = Math.Max(field.Bounds.Bottom, label.Bounds.Bottom);
                }
                Assert.True(bottom <= grid.Bounds.Height);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void FoldedUpdatesRetainValueBlocksAndCompactHeight()
    {
        var grid = new ReadoutGrid("A", "B");
        var section = new CollapsibleSection("Test", grid, dense: true);
        var window = new Window { Width = 260, Height = 200, Content = new StackPanel { Children = { section } },
            FontSize = Compact.Body };
        try
        {
            window.Show();
            var field = grid.Fields["A"];
            Assert.Equal("—", field.Text);
            section.Toggle();
            window.UpdateLayout();
            for (int i = 0; i < 100; i++) grid.Fields["A"].Text = i.ToString();
            section.Toggle();
            window.UpdateLayout();
            Assert.Same(field, grid.Fields["A"]);
            Assert.Equal("99", field.Text);
            Assert.Equal("—", grid.Fields["B"].Text);
            Assert.Equal(2 * Compact.ReadoutHeight, grid.Bounds.Height);
        }
        finally { window.Close(); }
    }
}
