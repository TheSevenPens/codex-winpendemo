using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;

namespace Pen.Controls;

/// <summary>A labeled, single-choice dropdown. Model writes to Value are silent.</summary>
public sealed class CompactSelector<T> : Grid where T : notnull
{
    private readonly ComboBox box;
    private readonly T[] choices;
    private int index;

    public event Action<T>? Changed;

    public T Value
    {
        get => choices[index];
        set
        {
            int next = Array.IndexOf(choices, value);
            if (next < 0) throw new ArgumentException("Unknown choice.", nameof(value));
            // Record the model value before Avalonia raises SelectionChanged.
            index = next;
            box.SelectedIndex = next;
        }
    }

    public CompactSelector(string label, IEnumerable<T> items, T initial,
        Func<T, string>? format = null, double? fieldWidth = null, double? labelWidth = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        choices = items.ToArray();
        if (choices.Length == 0 || choices.Distinct().Count() != choices.Length)
            throw new ArgumentException("Supply one or more distinct choices.", nameof(items));
        index = Array.IndexOf(choices, initial);
        if (index < 0) throw new ArgumentException("Unknown initial choice.", nameof(initial));

        Height = Compact.Selector;
        VerticalAlignment = VerticalAlignment.Center;
        ColumnDefinitions = new ColumnDefinitions("Auto,*");
        if (labelWidth is double captionWidth) ColumnDefinitions[0].Width = new GridLength(captionWidth);
        if (fieldWidth is double width) ColumnDefinitions[1].Width = new GridLength(width);

        var caption = new TextBlock
        {
            Text = label, FontWeight = FontWeight.SemiBold, Opacity = .8, Margin = new(0, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
        };
        ToolTip.SetTip(caption, label);
        string Display(T item) => format?.Invoke(item) ?? item.ToString()!;
        var template = new FuncDataTemplate<T>((item, _) => new TextBlock
        {
            Text = Display(item), TextTrimming = TextTrimming.CharacterEllipsis
        });
        box = new ComboBox
        {
            MinWidth = 0, MinHeight = 0, Height = Compact.Selector, Padding = new(8, 2),
            HorizontalAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Center,
            ItemsSource = choices, ItemTemplate = template, SelectionBoxItemTemplate = template, SelectedIndex = index
        };
        AutomationProperties.SetName(box, label);
        ToolTip.SetTip(box, Display(Value));
        box.SelectionChanged += (_, _) =>
        {
            if (box.SelectedIndex < 0) { box.SelectedIndex = index; return; }
            bool changed = box.SelectedIndex != index;
            index = box.SelectedIndex;
            ToolTip.SetTip(box, Display(Value));
            if (changed) Changed?.Invoke(Value);
        };
        SetColumn(box, 1);
        Children.Add(caption);
        Children.Add(box);
    }
}
