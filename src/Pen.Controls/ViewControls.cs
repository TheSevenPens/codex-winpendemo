using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;

namespace Pen.Controls;

/// <summary>Zoom, rotation and mirror commands. The host owns the view transform.</summary>
public sealed class ViewControls : WrapPanel
{
    public static IReadOnlyList<(string Id, string Label, string Icon, string? Shortcut)> Commands { get; } =
    [
        ("fit", "Fit", "Fit", "Ctrl+0"), ("actual", "Actual pixels", "100%", "Ctrl+1"),
        ("out", "Zoom out", "−", "Ctrl+OemMinus"), ("in", "Zoom in", "+", "Ctrl+OemPlus"),
        ("left", "Rotate left", "↶", null), ("reset", "Reset rotation", "0°", null),
        ("right", "Rotate right", "↷", null), ("h", "Mirror left–right", "⇆", null),
        ("v", "Mirror top–bottom", "⇅", null)
    ];
    public static IReadOnlyList<int> ZoomLevels { get; } = [25, 33, 50, 67, 100, 150, 200, 300, 400, 800];

    private readonly TextBox angle = new()
    {
        Width = 64, MinWidth = 0, MinHeight = 0, Height = 26, Padding = new(4, 1),
        VerticalContentAlignment = VerticalAlignment.Center
    };
    private readonly Dictionary<string, ToolButton> buttons = [];
    private readonly Button? zoom;
    private bool syncing;
    private double currentAngle;

    public bool IsEditingAngle { get; private set; }
    public event Action<string>? CommandRequested;
    public event Action<int>? ZoomRequested;
    public event Action<double>? AngleCommitted;

    public ViewControls(bool showPresets = false, bool doubleTapReset = false)
    {
        Orientation = Orientation.Horizontal;
        ItemSpacing = LineSpacing = 3;
        Focusable = true;
        IsTabStop = false;
        AutomationProperties.SetName(angle, "Rotation in degrees");
        ToolTip.SetTip(angle, doubleTapReset ? "Rotation in degrees · double-tap to reset" : "Rotation in degrees");
        if (showPresets)
        {
            var levels = new ContextMenu();
            foreach (int n in ZoomLevels)
            {
                var item = new MenuItem { Header = $"Zoom to {n}%" };
                item.Click += (_, _) => ZoomRequested?.Invoke(n);
                levels.Items.Add(item);
            }
            zoom = new Button { ContextMenu = levels, Width = 76, MinHeight = 0, Height = 26,
                Padding = new(3, 1), HorizontalContentAlignment = HorizontalAlignment.Center };
            AutomationProperties.SetName(zoom, "Zoom presets");
            ToolTip.SetTip(zoom, "Zoom presets");
            zoom.Click += (_, _) => levels.Open(zoom);
        }

        // Keep related buttons together when the gallery or a narrow panel wraps.
        StackPanel group = null!;
        foreach (var (id, label, icon, shortcut) in Commands)
        {
            if (id is "fit" or "out" or "left" or "h")
            {
                group = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3 };
                Children.Add(group);
            }
            if (id == "in" && zoom != null) group.Children.Add(zoom);
            if (id == "reset") group.Children.Add(angle);
            var button = new ToolButton(id, label, icon, id switch { "fit" => 34, "actual" => 52, _ => 28 })
            {
                Height = 26, Padding = new(2, 1)
            };
            if (shortcut != null) ToolTip.SetTip(button, $"{label} ({shortcut.Replace("OemPlus", "+").Replace("OemMinus", "−")})");
            button.Click += (_, _) => CommandRequested?.Invoke(id);
            buttons.Add(id, button);
            group.Children.Add(button);
        }

        angle.TextChanging += (_, _) => { if (!syncing) IsEditingAngle = true; };
        angle.LostFocus += (_, _) => FinishAngle(true);
        angle.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key is not (Key.Enter or Key.Escape)) return;
            e.Handled = true;
            FinishAngle(e.Key == Key.Enter);
            Focus();
        }, RoutingStrategies.Tunnel);
        if (doubleTapReset)
            angle.DoubleTapped += (_, e) =>
            {
                FinishAngle(false);
                CommandRequested?.Invoke("reset");
                e.Handled = true;
            };
        Refresh(1, 0, false, false);
    }

    public void Refresh(double scale, double degrees, bool horizontal, bool vertical)
    {
        if (zoom != null) zoom.Content = $"{scale:P0} ▾";
        buttons["h"].Select(horizontal);
        buttons["v"].Select(vertical);
        currentAngle = degrees;
        if (!IsEditingAngle) DisplayAngle();
    }

    private void DisplayAngle()
    {
        syncing = true;
        try { angle.Text = currentAngle.ToString("0.##", CultureInfo.CurrentCulture); }
        finally { syncing = false; }
    }

    private void FinishAngle(bool commit)
    {
        if (!IsEditingAngle) return;
        IsEditingAngle = false;
        if (commit && double.TryParse(angle.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out var degrees)
            && double.IsFinite(degrees) && currentAngle != degrees)
        {
            currentAngle = degrees;
            AngleCommitted?.Invoke(degrees);
        }
        DisplayAngle();
    }
}
