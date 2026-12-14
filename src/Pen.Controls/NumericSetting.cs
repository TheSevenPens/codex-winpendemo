using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;

namespace Pen.Controls;

/// <summary>One compact numeric preference. Value writes from a model never raise edit events.</summary>
public sealed class NumericSetting : Grid
{
    private readonly Slider slider;
    private readonly TextBox editor;
    private readonly double step;
    private readonly int precision;
    private double value, baseline;
    private bool syncing, typing, dragging, ignoreDrag;

    public event Action<double>? Preview;
    public event Action<double>? Committed;
    public event Action<double>? Canceled;

    /// <summary>Optional limit from a related setting, applied to user edits before preview.</summary>
    public Func<double,double>? Constrain { get; init; }

    public bool IsEditing => typing || dragging;

    public double Value
    {
        get => value;
        set
        {
            if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
            baseline = Normalize(value);
            typing = false;
            if (dragging) ignoreDrag = true;
            Display(baseline);
        }
    }

    public NumericSetting(string label, double minimum, double maximum, double initial,
        double step = 1, int precision = 0, string unit = "", int labelWidth = 65, string? accessibleName = null)
    {
        if (!double.IsFinite(minimum) || !double.IsFinite(maximum) || maximum <= minimum)
            throw new ArgumentOutOfRangeException(nameof(maximum));
        if (precision is < 0 or > 10) throw new ArgumentOutOfRangeException(nameof(precision));
        if (!double.IsFinite(step) || step <= 0 || Math.Round(step, precision) == 0)
            throw new ArgumentOutOfRangeException(nameof(step));
        this.step = step;
        this.precision = precision;
        Height = Compact.Row;
        ColumnDefinitions = new($"{labelWidth},*,{Compact.MinNumberWidth}");
        var name = $"{accessibleName ?? label} {unit}".Trim();
        var caption = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center };
        slider = new Slider
        {
            Minimum = minimum, Maximum = maximum, SmallChange = step, LargeChange = step * 10,
            Height = 48, Margin = new(0, -10, 6, -10)
        };
        editor = new TextBox
        {
            MinWidth = 0, MinHeight = 0, Height = Compact.NumericEditor, Padding = new(5, 1),
            VerticalAlignment = VerticalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(slider, name);
        AutomationProperties.SetName(editor, name + " value");
        ToolTip.SetTip(caption, name);
        // Clip the Fluent track host so its pointer target cannot overlap adjacent rows.
        var track = new Border { ClipToBounds = true, Child = slider };
        SetColumn(track, 1);
        SetColumn(editor, 2);
        // Reserve room for either endpoint, including sign, decimal separator and padding.
        // The editor itself must not widen the row while the user is typing.
        AttachedToVisualTree += (_, _) =>
        {
            double width = Compact.MinNumberWidth;
            foreach (var endpoint in new[] { minimum, maximum })
            {
                var measure = new TextBlock { Text = endpoint.ToString($"F{precision}"),
                    FontFamily = editor.FontFamily, FontSize = editor.FontSize };
                measure.Measure(Size.Infinity);
                width = Math.Max(width, measure.DesiredSize.Width + 12);
            }
            ColumnDefinitions[2].Width = new GridLength(width);
        };
        editor.MaxLength = 16;
        Children.Add(caption);
        Children.Add(track);
        Children.Add(editor);
        Value = initial;

        slider.AddHandler(PointerPressedEvent, (_, e) =>
        {
            if (!e.GetCurrentPoint(slider).Properties.IsLeftButtonPressed) return;
            FinishText();
            dragging = true;
            ignoreDrag = false;
            slider.Focus();
        }, RoutingStrategies.Tunnel, true);
        slider.ValueChanged += (_, _) =>
        {
            if (syncing) return;
            if (ignoreDrag) { Display(baseline); return; }
            Change(slider.Value);
            if (!dragging) Commit();
        };
        slider.AddHandler(PointerReleasedEvent, (_, _) =>
        {
            if (!dragging) return;
            dragging = ignoreDrag = false;
            Commit();
        }, handledEventsToo: true);
        slider.AddHandler(PointerCaptureLostEvent, (_, _) =>
        {
            // Thumb releases capture before the routed release reaches this slider.
            Dispatcher.UIThread.Post(() =>
            {
                if (!dragging) return;
                dragging = ignoreDrag = false;
                Cancel();
            });
        }, handledEventsToo: true);
        editor.TextChanging += (_, _) =>
        {
            if (syncing) return;
            typing = true;
            if (Read(out var n)) Change(n, keepText: true);
        };
        editor.LostFocus += (_, _) => FinishText();
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        DetachedFromVisualTree += (_, _) =>
        {
            dragging = ignoreDrag = false;
            Cancel();
        };
    }

    private double Normalize(double n)
    {
        double min = slider.Minimum, max = slider.Maximum;
        double steps = Math.Round((Math.Clamp(n, min, max) - min) / step, MidpointRounding.AwayFromZero);
        return Math.Clamp(Math.Round(min + steps * step, precision), min, max);
    }

    private bool Read(out double n) =>
        double.TryParse(editor.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out n) && double.IsFinite(n);

    private void Display(double n, bool keepText = false)
    {
        syncing = true;
        try
        {
            value = slider.Value = n;
            if (!keepText) editor.Text = n.ToString($"F{precision}", CultureInfo.CurrentCulture);
        }
        finally { syncing = false; }
    }

    private void Change(double n, bool keepText = false)
    {
        double before = value;
        var next = Normalize(n);
        Display(Constrain == null ? next : Normalize(Constrain(next)), keepText);
        if (before != value) Preview?.Invoke(value);
    }

    private void Commit()
    {
        typing = false;
        if (baseline == value) return;
        baseline = value;
        Committed?.Invoke(value);
    }

    private void FinishText()
    {
        if (!typing) return;
        if (!Read(out var n)) { Cancel(); return; }
        Change(n);
        Commit();
    }

    public void Cancel()
    {
        if (!typing && value == baseline) return;
        typing = false;
        Display(baseline);
        Canceled?.Invoke(baseline);
    }

    private void OnKey(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (!IsEditing) return;
            ignoreDrag = dragging;
            Cancel();
        }
        else if (e.Key == Key.Enter && editor.IsFocused) FinishText();
        else if (e.Key is Key.Up or Key.Down || (!editor.IsFocused && e.Key is Key.Left or Key.Right))
        {
            Change(value + (e.Key is Key.Up or Key.Right ? step : -step));
            Commit();
            e.Handled = true;
            return;
        }
        else return;
        e.Handled = true;
        slider.Focus();
    }
}
