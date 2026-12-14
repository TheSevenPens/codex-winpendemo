using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Pen.Core;
using Pen.Interaction;
using Brush = Avalonia.Media.Brush;

namespace Pen.Controls;

/// <summary>Favorite slots share a palette. Only FavoritesChanged needs persistence.</summary>
public sealed class ColorSwatchGrid : Grid
{
    private static readonly IBrush Outline = Brush.Parse("#909DAF");
    private readonly Palette palette;
    private readonly Slot[] slots;
    private readonly int columns;
    private readonly DispatcherTimer hold = new() { Interval = TimeSpan.FromMilliseconds(550) };
    private IPointer? pointer;
    private Point start;
    private int source = -1, target = -1;
    private bool dragged;

    public event Action<int>? Picked;
    public event Action? FavoritesChanged;
    public bool IsDragging => pointer != null;

    public ColorSwatchGrid(Palette palette, int columns = 8)
    {
        this.palette = palette;
        slots = new Slot[palette.Slots.Length];
        if (columns < 1 || columns > slots.Length) throw new ArgumentOutOfRangeException(nameof(columns));
        this.columns = columns;
        ColumnSpacing = RowSpacing = 3;
        for (int i = 0; i < columns; i++) ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        for (int i = 0; i < slots.Length; i++)
        {
            if (i % columns == 0) RowDefinitions.Add(new RowDefinition(new GridLength(25)));
            var slot = slots[i] = CreateSlot(i);
            SetColumn(slot, i % columns);
            SetRow(slot, i / columns);
            Children.Add(slot);
        }
        Refresh();

        // Own the entire gesture so Button.Click cannot pick a color after a drag.
        AddHandler(PointerPressedEvent, Begin, RoutingStrategies.Tunnel);
        PointerMoved += (_, e) =>
        {
            if (pointer != e.Pointer) return;
            var point = e.GetPosition(this);
            if (double.Hypot(point.X - start.X, point.Y - start.Y) > 5) { dragged = true; hold.Stop(); }
            Highlight(Hit(point));
        };
        PointerReleased += (_, e) =>
        {
            if (pointer != e.Pointer) return;
            e.Handled = true;
            int from = source, to = Hit(e.GetPosition(this));
            bool tap = !dragged;
            Cancel();
            if (to < 0) return;
            if (from == to)
            {
                if (tap) Activate(from);
                return;
            }
            if (palette.Slots[from] == palette.Slots[to]) return;
            palette.Exchange(from, to);
            NotifyEdit();
        };
        PointerCaptureLost += (_, e) => { if (pointer == e.Pointer) Cancel(); };
        DetachedFromVisualTree += (_, _) => Cancel();
        hold.Tick += (_, _) =>
        {
            if (source < 0) return;
            var button = slots[source];
            Cancel();
            button.ContextMenu!.Open(button);
        };
        KeyDown += Navigate;
    }

    // Draw the color inside the button so Fluent hover and pressed states cannot tint it.
    private sealed class Slot : Button
    {
        protected override Type StyleKeyOverride => typeof(Button);
        public uint? ColorValue { get; set; }
        public readonly Border Face = new() { CornerRadius = new(2) };
        public readonly Border Marker = new() { Width = 9, Height = 9, CornerRadius = new(5),
            BorderThickness = new(2), BorderBrush = Brushes.White, Background = Brushes.Black };
        public readonly TextBlock Empty = new() { Text = "+", HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center };
    }

    private Slot CreateSlot(int index)
    {
        var button = new Slot
        {
            MinWidth = 0, MinHeight = 0, Padding = new(0), CornerRadius = new(3),
            HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch,
            BorderThickness = new(1), BorderBrush = Outline
        };
        button.Content = button.Face;
        button.Click += (_, _) => Activate(index);
        var replace = new MenuItem { Header = "Save current color" };
        var clear = new MenuItem { Header = "Clear favorite" };
        replace.Click += (_, _) => Write(index, palette.RGB);
        clear.Click += (_, _) => Write(index, null);
        button.ContextMenu = new ContextMenu { Items = { replace, clear } };
        return button;
    }

    private void Activate(int index)
    {
        bool empty = palette.Slots[index] == null;
        palette.Favorite(index);
        if (empty) NotifyEdit();
        else
        {
            Refresh();
            Picked?.Invoke(index);
        }
    }

    private void Write(int index, uint? color)
    {
        if (palette.Slots[index] == color) return;
        palette.Slots[index] = color;
        NotifyEdit();
    }

    private void NotifyEdit()
    {
        Refresh();
        FavoritesChanged?.Invoke();
    }

    public void Refresh()
    {
        uint current = palette.RGB;
        for (int i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];
            uint? color = palette.Slots[i];
            if (slot.ColorValue != color || slot.Face.Background == null)
            {
                slot.ColorValue = color;
                slot.Face.Background = color is uint n
                    ? new SolidColorBrush(Color.FromRgb((byte)n, (byte)(n >> 8), (byte)(n >> 16)))
                    : Brushes.Transparent;

                string name = $"Favorite {i + 1} · " + (color is uint rgb ? ColorHex.Format(rgb) : "Empty");
                AutomationProperties.SetName(slot, name);
                ToolTip.SetTip(slot, name + (color == null ? " · tap to save" : " · tap to pick, drag to swap"));
            }
            slot.Face.Child = color == null ? slot.Empty : color == current ? slot.Marker : null;
        }
    }

    private int Hit(Point point) => Array.FindIndex(slots, b => b.Bounds.Contains(point));

    private void Begin(object? sender, PointerPressedEventArgs e)
    {
        if (pointer != null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        start = e.GetPosition(this);
        source = Hit(start);
        if (source < 0) return;
        e.Handled = true;
        slots[source].Focus();
        pointer = e.Pointer;
        pointer.Capture(this);
        dragged = false;
        Highlight(source);
        if (pointer.Type != PointerType.Mouse) hold.Start();
    }

    private void Highlight(int index)
    {
        if (target == index) return;
        if (target >= 0) slots[target].BorderBrush = Outline;
        target = index;
        if (target >= 0) slots[target].BorderBrush = Compact.Accent;
    }

    public void Cancel()
    {
        hold.Stop();
        Highlight(-1);
        source = -1;
        var active = pointer;
        pointer = null;
        if (active?.Captured == this) active.Capture(null);
    }

    private void Navigate(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && IsDragging) { Cancel(); e.Handled = true; return; }
        if (e.Source is not Button button || e.KeyModifiers != KeyModifiers.None) return;
        int i = Array.IndexOf(slots, button);
        int next = e.Key switch
        {
            Key.Left when i % columns > 0 => i - 1,
            Key.Right when i % columns < columns - 1 => i + 1,
            Key.Up => i - columns,
            Key.Down => i + columns,
            _ => -1
        };
        if (next < 0 || next >= slots.Length) return;
        slots[next].Focus(NavigationMethod.Directional);
        e.Handled = true;
    }
}
