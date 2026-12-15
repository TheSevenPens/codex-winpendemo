using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;

namespace Pen.Controls;

/// <summary>Exclusive choices. Assign SelectedId to reflect model changes without invoking commands.</summary>
public sealed class ToolGroup : Border
{
    private readonly ToolButton[] buttons;
    private ToolButton selected;

    public event Action<string>? Invoked;

    public void ShowSelection(bool visible)=>selected.Select(visible);

    public string SelectedId
    {
        get => selected.Id;
        set
        {
            if (selected.Id == value) return;
            var next = Array.Find(buttons, b => b.Id == value)
                ?? throw new ArgumentException("Unknown tool id.", nameof(value));
            selected.Select(false);
            selected = next;
            selected.Select(true);
        }
    }

    public ToolGroup(params ToolButton[] choices)
    {
        if (choices.Length == 0 || choices.DistinctBy(b => b.Id).Count() != choices.Length)
            throw new ArgumentException("Supply one or more tools with unique ids.", nameof(choices));

        buttons = [.. choices];
        selected = buttons.FirstOrDefault(b => b.IsEnabled) ?? buttons[0];
        selected.Select(true);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        foreach (var button in buttons)
        {
            row.Children.Add(button);
            button.Click += (_, _) => Activate(button);
        }
        Child = row;
        KeyDown += Navigate;
    }

    private void Activate(ToolButton button)
    {
        if (!button.IsEffectivelyEnabled || !button.IsEffectivelyVisible) return;
        SelectedId = button.Id;
        // Re-selecting a brush can also exit a temporary mode such as the eyedropper.
        Invoked?.Invoke(button.Id);
    }

    private void Navigate(object? sender, KeyEventArgs e)
    {
        if (e.Source is not ToolButton current || e.KeyModifiers != KeyModifiers.None ||
            e.Key is not (Key.Left or Key.Right)) return;
        e.Handled = true;
        int index = Array.IndexOf(buttons, current);
        int step = e.Key == Key.Left ? -1 : 1;
        for (int i = 1; i < buttons.Length; i++)
        {
            index = (index + step + buttons.Length) % buttons.Length;
            var next = buttons[index];
            if (!next.IsEffectivelyEnabled || !next.IsEffectivelyVisible) continue;
            next.Focus(NavigationMethod.Directional);
            Activate(next);
            return;
        }
    }
}
