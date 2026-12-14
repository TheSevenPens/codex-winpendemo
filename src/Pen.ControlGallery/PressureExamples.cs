using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Pen.Controls;
using Pen.Interaction;

namespace Pen.ControlGallery;

internal sealed class PressureExamples : StackPanel
{
    private readonly Settings settings = new() { Low = .1, High = .9, Bend = .35 };
    private readonly PressureCurveEditor plot;
    private readonly NumericSetting low, high, bend;
    private readonly TextBlock readout = new() { HorizontalAlignment = HorizontalAlignment.Center };
    private readonly Border pad = new() { Height = 42, CornerRadius = new(4), BorderThickness = new(1) };
    private readonly Border dot = new() { Background = Compact.Accent, CornerRadius = new(20),
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private double pressure = .5;
    private IPointer? pointer;

    public PressureExamples(Action<string> log)
    {
        Spacing = Compact.Gap;
        plot = new PressureCurveEditor(settings) { HorizontalAlignment = HorizontalAlignment.Center };
        SizeChanged += (_, e) =>
        {
            if (e.NewSize.Width > 0) plot.Width = plot.Height = Math.Min(270, e.NewSize.Width);
        };
        var reset = new Button { Content = "Reset", MinHeight = 0, Height = 26 };
        reset.Click += (_, _) => plot.Reset();
        DockPanel.SetDock(reset, Dock.Right);
        Children.Add(new DockPanel { Children = { reset, new TextBlock { Text = "Pressure curve",
            VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeight.SemiBold } } });
        Children.Add(plot);
        low = new NumericSetting("Low %", 0, 99, 10) { Constrain = n => Math.Min(n, settings.High * 100 - 1) };
        high = new NumericSetting("High %", 1, 100, 90) { Constrain = n => Math.Max(n, settings.Low * 100 + 1) };
        bend = new NumericSetting("Bend", -100, 100, 35);
        Connect(low, n => settings.Node(false, n / 100));
        Connect(high, n => settings.Node(true, n / 100));
        Connect(bend, n => settings.Bend = n / 100);
        plot.Changed += () => Refresh();
        plot.Canceled += () => log("Canceled   Curve");
        plot.Committed += Report;

        AutomationProperties.SetName(pad, "Test pen pressure");
        var sample = new Grid { ColumnDefinitions = new("*,44") };
        sample.Children.Add(new TextBlock { Text = "Press here", Margin = new(10, 0), VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(dot, 1);
        sample.Children.Add(dot);
        pad.Child = sample;
        pad.PointerPressed += (_, e) =>
        {
            if (pointer != null || !e.GetCurrentPoint(pad).Properties.IsLeftButtonPressed) return;
            pointer = e.Pointer;
            pointer.Capture(pad);
            Sample(e);
        };
        pad.PointerMoved += (_, e) => { if (e.Pointer == pointer) Sample(e); };
        pad.PointerReleased += (_, e) =>
        {
            if (e.Pointer != pointer) return;
            pointer = null;
            e.Pointer.Capture(null);
            log($"Test       {pressure:P0} → {settings.Curve(pressure):P0}");
        };
        pad.PointerCaptureLost += (_, _) => pointer = null;
        Children.Add(pad);
        Children.Add(readout);
        ActualThemeVariantChanged += (_, _) => StylePad();
        StylePad();
        Refresh();

        void Report() => log($"Curve  {settings.Low:P0}–{settings.High:P0}  Bend {settings.Bend * 100:0}");
        void Connect(NumericSetting row, Action<double> change)
        {
            void Apply(double n) { change(n); Refresh(row); }
            row.Preview += Apply;
            row.Canceled += Apply;
            row.Committed += _ => Report();
            Children.Add(row);
        }
    }

    private void StylePad()
    {
        var colors = Compact.Palette(ActualThemeVariant == ThemeVariant.Dark);
        pad.Background = colors.Surface;
        pad.BorderBrush = colors.Outline;
    }

    private void Sample(PointerEventArgs e)
    {
        var point = e.GetCurrentPoint(pad);
        pressure = Math.Clamp(e.Pointer.Type == PointerType.Pen ? point.Properties.Pressure :
            point.Position.X / pad.Bounds.Width, 0, 1);
        e.Handled = true;
        ShowSample();
    }

    private void ShowSample()
    {
        double output = settings.Curve(pressure);
        plot.SamplePressure = pressure;
        dot.Width = dot.Height = 3 + 31 * output;
        readout.Text = $"Input {pressure:P0}    →    Output {output:P0}";
    }

    private void Refresh(NumericSetting? source = null)
    {
        if (source != low) low.Value = settings.Low * 100;
        if (source != high) high.Value = settings.High * 100;
        if (source != bend) bend.Value = settings.Bend * 100;
        ShowSample();
    }
}
