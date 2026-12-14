using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Pen.Controls;
using Pen.Interaction;

public class PressureChartTests
{
    [AvaloniaFact]
    public void LatestAtRightWithFixedSpacingAndInsetExtremes()
    {
        var data = new Telemetry();
        var chart = new PressureChart(data.History);
        var window = new Window { Content = chart, Width = 210, Height = 84 };
        try
        {
            window.Show();
            window.UpdateLayout();
            Assert.Empty(chart.Samples);
            Assert.Contains("180", AutomationProperties.GetName(chart));
            Assert.Equal(new Point(208, 82), chart.PlotPoint(0, -.1));
            Assert.Equal(new Point(2, 2), chart.PlotPoint(179, 1.1));
            for (int i = 0; i <= 180; i++) data.Accept(new() { Pressure = i / 180d }, i);
            Assert.Equal(180, chart.Samples.Count);
            Assert.Equal(1 / 180d, chart.Samples.First());
            Assert.Equal(1, chart.Samples.Last());
            Assert.Equal(42, chart.PlotPoint(0, .5).Y);
            Assert.Throws<ArgumentOutOfRangeException>(() => chart.PlotPoint(180, 1));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void FoldedChartKeepsLiveSourceAcrossResizeAndTheme()
    {
        var samples = new Queue<double>();
        var chart = new PressureChart(samples);
        var section = new CollapsibleSection("Pressure", chart);
        var window = new Window { Width = 400, Height = 200, Content = section };
        try
        {
            window.Show();
            section.Toggle();
            samples.Enqueue(.75);
            window.RequestedThemeVariant = ThemeVariant.Dark;
            section.Toggle();
            foreach (int width in new[] { 210, 260, 320, 380 })
            {
                chart.Width = width;
                window.UpdateLayout();
                Assert.Equal(width - 2, chart.PlotPoint(0, chart.Samples.Single()).X);
                Assert.Equal(22, chart.PlotPoint(0, chart.Samples.Single()).Y);
            }
        }
        finally { window.Close(); }
    }
}
