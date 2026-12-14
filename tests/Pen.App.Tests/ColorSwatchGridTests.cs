using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Pen.Controls;
using Pen.Interaction;

public class ColorSwatchGridTests
{
    private sealed class Host : IDisposable
    {
        public readonly Palette Palette = new() { RGB = 0x302010 };
        public readonly ColorSwatchGrid Grid;
        public readonly Window Window;
        public readonly List<int> Picks = [];
        public int Edits;

        public Host(int columns = 8)
        {
            Grid = new ColorSwatchGrid(Palette, columns);
            Grid.Picked += Picks.Add;
            Grid.FavoritesChanged += () => Edits++;
            Window = new Window { Content = new StackPanel { Children = { Grid } }, Width = 210, Height = 100 };
            Window.Show();
            Window.UpdateLayout();
        }

        public Button Slot(int index) => (Button)Grid.Children[index];
        public Point Center(int index) => Slot(index).Bounds.Center;

        public void Down(int index)
        {
            Window.MouseMove(Center(index));
            Window.MouseDown(Center(index), MouseButton.Left);
        }

        public void Drag(int index, Point end)
        {
            Down(index);
            Window.MouseMove(end);
            Window.MouseUp(end, MouseButton.Left);
        }

        public void Tap(int index) => Drag(index, Center(index));

        public void Key(PhysicalKey key)
        {
            Window.KeyPressQwerty(key, RawInputModifiers.None);
            Window.KeyReleaseQwerty(key, RawInputModifiers.None);
        }

        public void Dispose() => Window.Close();
    }

    [AvaloniaFact]
    public async Task PenHoldOpensMenuWithoutSavingOrPicking()
    {
        using var h = new Host();
        var slot = h.Slot(2);
        var menu = slot.ContextMenu!;
        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        menu.Opened += (_, _) => opened.TrySetResult();
        var pen = new Pointer(51, PointerType.Pen, true);
        var props = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed);
        slot.RaiseEvent(new PointerPressedEventArgs(slot, pen, h.Window, h.Center(2), 0, props, KeyModifiers.None, 1));
        await opened.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.False(h.Grid.IsDragging);
        Assert.Null(pen.Captured);
        Assert.Null(h.Palette.Slots[2]);
        Assert.Equal(0, h.Edits);
        Assert.Empty(h.Picks);
        menu.Close();
    }

    [AvaloniaFact]
    public void EmptyTapSavesAndFilledTapOnlyPicks()
    {
        using var h = new Host();
        Assert.Equal(8, h.Grid.Children.Count);
        Assert.Equal(25, h.Grid.Bounds.Height);
        Assert.True(h.Slot(7).Bounds.Right <= 210);
        h.Tap(7);
        Assert.Equal(0x302010u, h.Palette.Slots[7]);
        Assert.Empty(h.Picks);
        h.Palette.RGB = 0;
        h.Grid.Refresh();
        h.Tap(7);
        Assert.Equal(0x302010u, h.Palette.RGB);
        Assert.Equal(new[] { 7 }, h.Picks);
        Assert.Equal(1, h.Edits);
        Assert.Contains("#102030", AutomationProperties.GetName(h.Slot(7)));
    }

    [AvaloniaFact]
    public void DragAcrossRowsExchangesColorsWithoutPicking()
    {
        using var h = new Host(4);
        h.Palette.Slots[0] = 0;
        h.Palette.Slots[7] = 0xffffff;
        h.Grid.Refresh();
        h.Drag(0, h.Center(7));
        Assert.Equal(0xffffffu, h.Palette.Slots[0]);
        Assert.Equal(0u, h.Palette.Slots[7]);
        h.Drag(7, h.Center(2));
        Assert.Null(h.Palette.Slots[7]);
        Assert.Equal(0u, h.Palette.Slots[2]);
        Assert.Equal(2, h.Edits);
        Assert.Empty(h.Picks);
        Assert.Equal(0x302010u, h.Palette.RGB);
    }

    [AvaloniaFact]
    public void GapsOutsideDropsAndDisabledSlotsAreInert()
    {
        using var h = new Host(4);
        h.Palette.Slots[0] = 0;
        h.Grid.Refresh();
        h.Drag(0, new Point(h.Slot(1).Bounds.Right + 1, 10));
        h.Drag(0, new Point(180, 26));
        h.Drag(0, new Point(180, 90));
        h.Grid.IsEnabled = false;
        h.Tap(2);
        Assert.Equal(0, h.Edits);
        Assert.Empty(h.Picks);
        Assert.Equal(0u, h.Palette.Slots[0]);
    }

    [AvaloniaFact]
    public void EscapeAndLostCaptureCancelTheGesture()
    {
        using var h = new Host();
        IPointer? pointer = null;
        h.Grid.AddHandler(InputElement.PointerPressedEvent, (_, e) => pointer = e.Pointer, handledEventsToo: true);
        h.Down(0);
        Assert.True(h.Grid.IsDragging);
        h.Key(PhysicalKey.Escape);
        Assert.False(h.Grid.IsDragging);
        h.Window.MouseUp(h.Center(0), MouseButton.Left);
        h.Down(1);
        pointer!.Capture(null);
        Assert.False(h.Grid.IsDragging);
        h.Window.MouseUp(h.Center(1), MouseButton.Left);
        Assert.Equal(0, h.Edits);
    }

    [AvaloniaFact]
    public void ContextActionsReplaceAndClearOnlyWhenChanged()
    {
        using var h = new Host();
        h.Palette.Slots[2] = 0;
        h.Grid.Refresh();
        var menu = h.Slot(2).ContextMenu!;
        var items = menu.Items.OfType<MenuItem>().ToArray();
        foreach (var item in items)
        {
            item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            if (item == items[0]) Assert.Equal(h.Palette.RGB, h.Palette.Slots[2]);
        }
        Assert.Null(h.Palette.Slots[2]);
        Assert.Equal(2, h.Edits);
        Assert.Empty(h.Picks);
    }

    [AvaloniaFact]
    public void RestoredSlotsRefreshInPlaceAndSupportKeyboardNavigation()
    {
        using var h = new Host(4);
        var last = h.Slot(7);
        h.Palette.Restore("[null,null,null,null,null,null,null,255]");
        h.Grid.Refresh();
        Assert.Same(last, h.Slot(7));
        h.Slot(2).Focus();
        h.Key(PhysicalKey.ArrowRight);
        h.Key(PhysicalKey.ArrowDown);
        Assert.True(last.IsFocused);
        h.Key(PhysicalKey.Enter);
        Assert.Equal("#FF0000", h.Palette.Hex);
        Assert.Equal(new[] { 7 }, h.Picks);
        Assert.Equal(0, h.Edits);
    }
}
