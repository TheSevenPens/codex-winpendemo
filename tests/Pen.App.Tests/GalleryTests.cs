using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Pen.ControlGallery;
using Pen.Controls;

public class GalleryTests
{
    private static void ShowPage(GalleryWindow window, string page)
    {
        window.Show();
        window.UpdateLayout();
        var pages = window.GetVisualDescendants().OfType<ComboBox>()
            .Single(b => Avalonia.Automation.AutomationProperties.GetName(b) == "Page");
        pages.SelectedItem = page;
        window.UpdateLayout();
    }

    [AvaloniaFact]
    public void AllPagesFitAtEachWidthAndThemeAndRestoreSelections()
    {
        var window = new GalleryWindow();
        try
        {
            ShowPage(window, "Readouts");
            var grid = window.GetVisualDescendants().OfType<ReadoutGrid>().Single();
            var theme = window.ActualThemeVariant;
            var width = grid.Bounds.Width;
            var layouts = window.CheckLayouts().ToArray();
            Assert.Equal(13, layouts.Select(l => l.Page).Distinct().Count());
            Assert.Equal(104, layouts.Distinct().Count());
            Assert.All(layouts, l => Assert.True(l.Error == null, $"{l.Page} {l.Width} {l.Theme} {l.Error}"));
            Assert.Equal(theme, window.ActualThemeVariant);
            Assert.Same(grid, window.GetVisualDescendants().OfType<ReadoutGrid>().Single());
            Assert.Equal(width, grid.Bounds.Width);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void LayoutCheckCatchesAnOversizedActionAndRestoresOnEarlyExit()
    {
        var window = new GalleryWindow();
        try
        {
            ShowPage(window, "Readouts");
            var reset = window.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "Reset"));
            reset.Width = 420;
            var failure = window.CheckLayouts().First(l => l.Page == "Readouts" && l.Error != null);
            Assert.Contains("Button", failure.Error);
            Assert.True(reset.IsAttachedToVisualTree());
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ChartRampAndResetWorkWithoutHardware()
    {
        var window = new GalleryWindow();
        try
        {
            ShowPage(window, "Pressure chart");
            var chart = window.GetVisualDescendants().OfType<PressureChart>().Single();
            void Click(string name)
            {
                var button = window.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, name));
                var p = button.TranslatePoint(new Point(10, 10), window)!.Value;
                window.MouseMove(p);
                window.MouseDown(p, MouseButton.Left);
                window.MouseUp(p, MouseButton.Left);
            }
            Click("Ramp");
            Assert.Equal(180, chart.Samples.Count);
            Assert.Equal(0, chart.Samples.First());
            Assert.Equal(1, chart.Samples.Last());
            Click("Reset");
            Assert.Empty(chart.Samples);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ReadoutsHoldPenPressureAndClearItForMouseInput()
    {
        var window = new GalleryWindow();
        try
        {
            ShowPage(window, "Readouts");
            var grid = window.GetVisualDescendants().OfType<ReadoutGrid>().Single();
            var pad = window.GetVisualDescendants().OfType<Border>().Single(b =>
                Avalonia.Automation.AutomationProperties.GetName(b) == "Sample pointer");
            var pen = new Pointer(53, PointerType.Pen, true);
            var props = new PointerPointProperties(RawInputModifiers.LeftMouseButton,
                PointerUpdateKind.LeftButtonPressed, 0, .25f, 0, 0);
            var point = pad.TranslatePoint(new Point(20, 15), window)!.Value;
            pad.RaiseEvent(new PointerPressedEventArgs(pad, pen, window, point, 0, props, KeyModifiers.None, 1));
            pen.Capture(null);
            Assert.Equal($"{.25:F4}", grid.Fields["Pressure"].Text);
            Assert.Equal("Pen", grid.Fields["Pointer"].Text);
            window.MouseMove(point);
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            Assert.Equal("Mouse", grid.Fields["Pointer"].Text);
            Assert.Equal("Unavailable", grid.Fields["Pressure"].Text);
            Assert.Equal("Unavailable", grid.Fields["Tilt X, Y"].Text);
            window.RequestedThemeVariant = ThemeVariant.Dark;
            window.UpdateLayout();
            Assert.Same(Compact.Dark.Emphasis, grid.Fields["Pressure"].Foreground);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void PressurePadUsesPenPressureAndCurveControlsStayLinked()
    {
        var window = new GalleryWindow();
        try
        {
            ShowPage(window, "Pressure curve");
            var plot = window.GetVisualDescendants().OfType<PressureCurveEditor>().Single();
            var pad = window.GetVisualDescendants().OfType<Border>().Single(b =>
                Avalonia.Automation.AutomationProperties.GetName(b) == "Test pen pressure");
            var fields = window.GetVisualDescendants().OfType<NumericSetting>().ToArray();
            var pen = new Pointer(52, PointerType.Pen, true);
            var props = new PointerPointProperties(RawInputModifiers.LeftMouseButton,
                PointerUpdateKind.LeftButtonPressed, 0, .25f, 0, 0);
            var point = pad.TranslatePoint(new Point(pad.Bounds.Width * .8, 15), window)!.Value;
            pad.RaiseEvent(new PointerPressedEventArgs(pad, pen, window, point, 0, props, KeyModifiers.None, 1));
            Assert.Equal(.25, plot.SamplePressure);
            pen.Capture(null);
            var output = window.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text?.StartsWith("Input ") == true);
            var before = output.Text;
            fields[2].GetVisualDescendants().OfType<Slider>().Single().Value = -60;
            Assert.NotEqual(before, output.Text);
            var middle = plot.TranslatePoint(new Point(plot.Bounds.Width / 2, plot.Bounds.Height - 10), window)!.Value;
            window.MouseMove(middle);
            window.MouseDown(middle, MouseButton.Left);
            window.MouseUp(middle, MouseButton.Left);
            Assert.Equal(50, fields[0].Value);
            Assert.EndsWith(0d.ToString("P0"), output.Text);
            plot.Reset();
            Assert.Equal(new double[] { 0, 100, 0 }, fields.Select(r => r.Value));
            Assert.EndsWith(.25.ToString("P0"), output.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SwatchesShareOneSamplePaletteAndResetSilently()
    {
        var window = new GalleryWindow();
        try
        {
            ShowPage(window, "Color swatches");
            var grids = window.GetVisualDescendants().OfType<ColorSwatchGrid>().ToArray();
            Assert.Equal(2, grids.Length);
            var editor = window.GetVisualDescendants().OfType<ColorValueEditor>().Single();
            void Tap(Control control)
            {
                var p = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
                window.MouseMove(p);
                window.MouseDown(p, MouseButton.Left);
                window.MouseUp(p, MouseButton.Left);
                window.UpdateLayout();
            }
            Tap(grids[0].Children[7]);
            Assert.Contains("#2563EB", Avalonia.Automation.AutomationProperties.GetName(grids[1].Children[7]));
            Tap(grids[1].Children[0]);
            Assert.Equal(0x302010u, editor.Value);
            Tap(grids[1].Children[7]);
            Assert.Equal(0xeb6325u, editor.Value);
            var log = window.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text?.StartsWith("Pick 8") == true);
            string? before = log.Text;
            Tap(window.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "Reset")));
            Assert.All(grids, g => Assert.Contains("Empty", Avalonia.Automation.AutomationProperties.GetName(g.Children[7])));
            Assert.Equal(before, log.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void WheelAndHexStayLinkedThroughGrayAndResize()
    {
        var window = new GalleryWindow();
        try
        {
            ShowPage(window, "Color wheel");
            var wheel = window.GetVisualDescendants().OfType<ColorWheel>().Single();
            var editor = window.GetVisualDescendants().OfType<ColorValueEditor>().Single();
            var fields = window.GetVisualDescendants().OfType<NumericSetting>().ToArray();
            var input = editor.GetVisualDescendants().OfType<TextBox>().Single();
            input.Text = "#0F0";
            editor.Commit();
            Assert.Equal(120, fields[0].Value);
            input.Text = "#808080";
            editor.Commit();
            Assert.Equal(120, fields[0].Value);
            Assert.Equal(0, fields[1].Value);
            var width = window.GetVisualDescendants().OfType<ComboBox>()
                .Single(b => Avalonia.Automation.AutomationProperties.GetName(b) == "Width");
            width.SelectedItem = 210;
            window.UpdateLayout();
            Assert.Equal(210, wheel.Bounds.Width);
            void Tap(double x, double y)
            {
                var p = wheel.TranslatePoint(new Point(x * 210, y * 210), window)!.Value;
                window.MouseMove(p);
                window.MouseDown(p, MouseButton.Left);
                window.MouseUp(p, MouseButton.Left);
            }
            Tap(.5, .95);
            Assert.Equal(240, fields[0].Value);
            Assert.Equal("#808080", input.Text);
            Tap(.87, .5);
            Assert.True(fields[1].Value > 90);
            Assert.True((editor.Value >> 16) > 235);
            Assert.Equal(Pen.Core.ColorHex.Format(editor.Value), input.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ViewExampleMirrorsRotatesAndFitsAgain()
    {
        var window = new GalleryWindow();
        try
        {
            ShowPage(window, "View controls");
            var controls = window.GetVisualDescendants().OfType<ViewControls>().Single();
            var buttons = controls.GetVisualDescendants().OfType<ToolButton>().ToDictionary(b => b.Id);
            var angle = controls.GetVisualDescendants().OfType<TextBox>().Single();
            var paper = window.GetVisualDescendants().OfType<Canvas>().Single(c => c.Children.Count == 1).Children[0];
            var initial = paper.RenderTransform!.Value;
            void Click(string id)
            {
                var b = buttons[id];
                var center = b.TranslatePoint(new Point(b.Bounds.Width / 2, b.Bounds.Height / 2), window)!.Value;
                window.MouseMove(center);
                window.MouseDown(center, MouseButton.Left);
                window.MouseUp(center, MouseButton.Left);
                window.UpdateLayout();
            }
            Click("h");
            Assert.True(buttons["h"].IsSelected);
            Assert.True(paper.RenderTransform.Value.M11 < 0);
            Click("right");
            Assert.Equal("15", angle.Text);
            Click("in");
            Assert.NotEqual(initial, paper.RenderTransform.Value);
            Click("fit");
            Assert.False(buttons["h"].IsSelected);
            Assert.Equal("0", angle.Text);
            Assert.Equal(initial, paper.RenderTransform.Value);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void StatusExamplesUpdateIndependentlyAtMinimumWidth()
    {
        var window = new GalleryWindow();
        try
        {
            ShowPage(window, "Status bar");
            ComboBox Find(string name) => window.GetVisualDescendants().OfType<ComboBox>()
                .Single(b => Avalonia.Automation.AutomationProperties.GetName(b) == name);
            Find("Width").SelectedItem = 210;
            Find("Input").SelectedItem = "Touch";
            window.UpdateLayout();
            var bars = window.GetVisualDescendants().OfType<StatusBar>().ToArray();
            Assert.Equal(3, bars.Length);
            Assert.All(bars, bar => Assert.Equal(210, bar.Bounds.Width));
            var plus = bars[1].GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "+"));
            var center = plus.TranslatePoint(new Point(plus.Bounds.Width / 2, plus.Bounds.Height / 2), window)!.Value;
            window.MouseMove(center);
            window.MouseDown(center, MouseButton.Left);
            window.MouseUp(center, MouseButton.Left);
            Assert.Equal("Touch ignored", bars[0].Text);
            Assert.StartsWith("125%", bars[1].Text);
            Assert.Contains("locked", bars[2].Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void LinkedSelectorsReportOnlyTheOriginatingChange()
    {
        var window = new GalleryWindow();
        try
        {
            ShowPage(window, "Selectors");
            ComboBox Find(string name) => window.GetVisualDescendants().OfType<ComboBox>()
                .Single(b => Avalonia.Automation.AutomationProperties.GetName(b) == name);
            var brush = Find("Brush");
            var linked = Find("Linked");
            brush.SelectedItem = "Rotation";
            Assert.Equal("Rotation", linked.SelectedItem);
            linked.SelectedItem = "Opacity";
            Assert.Equal("Opacity", brush.SelectedItem);
            var log = window.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text?.StartsWith("Linked ") == true);
            Assert.Equal(2, log.Text!.Split(Environment.NewLine).Length);
            var before = log.Text;
            var reset = window.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "Reset"));
            var center = reset.TranslatePoint(new Point(reset.Bounds.Width / 2, reset.Bounds.Height / 2), window)!.Value;
            window.MouseMove(center);
            window.MouseDown(center, MouseButton.Left);
            window.MouseUp(center, MouseButton.Left);
            Assert.Equal("Width", brush.SelectedItem);
            Assert.Equal("Width", linked.SelectedItem);
            Assert.Equal(before, log.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void BothLayerViewsFollowAddDeleteUndoAndRedo()
    {
        var window = new GalleryWindow();
        try
        {
            ShowPage(window, "Layers");
            var lists = window.GetVisualDescendants().OfType<LayerList>().ToArray();
            Assert.Equal(2, lists.Length);
            void Click(string label, int count)
            {
                var button = window.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, label));
                var point = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
                window.MouseMove(point);
                window.MouseDown(point, MouseButton.Left);
                window.MouseUp(point, MouseButton.Left);
                window.UpdateLayout();
                Assert.All(lists, list => Assert.Equal(count, list.Rows.Count));
                Assert.Same(lists[0].Rows.Values.Single(r => r.IsSelected).Layer,
                    lists[1].Rows.Values.Single(r => r.IsSelected).Layer);
            }
            Click("Add", 4);
            Click("Delete", 3);
            Click("Undo", 4);
            Click("Redo", 3);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void TipShortcutDoesNotInvokeTwiceOrChangePaintMode()
    {
        var window = new GalleryWindow();
        try
        {
            ShowPage(window, "Brush controls");
            window.UpdateLayout();
            var groups = window.GetVisualDescendants().OfType<ToolGroup>().ToArray();
            var erase = window.GetVisualDescendants().OfType<ToolButton>().Single(b => b.Id == "Erase");
            erase.Focus();
            int activations = 0;
            foreach (var group in groups) group.Invoked += _ => activations++;
            foreach (var key in new[] { PhysicalKey.Enter, PhysicalKey.Digit3 })
            {
                window.KeyPressQwerty(key, RawInputModifiers.None);
                window.KeyReleaseQwerty(key, RawInputModifiers.None);
            }
            Assert.Equal(1, activations);
            Assert.Equal("Triangle", groups[0].SelectedId);
            Assert.Equal("Erase", groups[1].SelectedId);
            var log = window.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text?.StartsWith("Shortcut") == true);
            Assert.Equal(2, log.Text!.Split(Environment.NewLine).Length);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void RowWidthsAndThemesPreserveTheSameExamples()
    {
        var window = new GalleryWindow();
        try
        {
            ShowPage(window, "Brush controls");
            var rows = window.GetVisualDescendants().OfType<NumericSetting>().ToArray();
            Assert.Equal(5, rows.Length);
            var width = window.GetVisualDescendants().OfType<ComboBox>()
                .Single(b => Avalonia.Automation.AutomationProperties.GetName(b) == "Width");
            var switches = window.GetVisualDescendants().OfType<CheckBox>().ToArray();
            var dark = switches.Single(c => Equals(c.Content, "Dark theme"));
            var enabled = switches.Single(c => Equals(c.Content, "Enabled"));
            foreach (int size in new[] { 210, 260, 320, 380 })
            {
                width.SelectedItem = size;
                window.UpdateLayout();
                Assert.All(rows, row =>
                {
                    Assert.Equal(size, row.Bounds.Width);
                    Assert.Equal(29, row.Bounds.Height);
                    Assert.True(row.GetVisualDescendants().OfType<Slider>().Single().Bounds.Width > 0);
                });
            }
            enabled.IsChecked = false;
            Assert.All(rows, row => Assert.False(row.IsEffectivelyEnabled));
            enabled.IsChecked = true;
            Assert.True(rows[0].IsEffectivelyEnabled);
            Assert.False(rows[^1].IsEffectivelyEnabled);
            foreach (bool state in new[] { true, false })
            {
                dark.IsChecked = state;
                Assert.Equal(state ? ThemeVariant.Dark : ThemeVariant.Light, window.ActualThemeVariant);
                Assert.Same(Compact.Palette(state).Surface, window.Background);
                Assert.Equal(rows, window.GetVisualDescendants().OfType<NumericSetting>().ToArray());
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void LiveLogTracksEditsAndSilentReset()
    {
        var window = new GalleryWindow();
        try
        {
            ShowPage(window, "Brush controls");
            window.UpdateLayout();
            var row = window.GetVisualDescendants().OfType<NumericSetting>().First();
            var input = row.GetVisualDescendants().OfType<TextBox>().Single();
            void Click(string label)
            {
                var button = window.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, label));
                var center = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
                Assert.True(button.IsEffectivelyVisible);
                window.MouseMove(center);
                window.MouseDown(center, MouseButton.Left);
                window.MouseUp(center, MouseButton.Left);
            }
            void Edit(string text, PhysicalKey key)
            {
                input.Focus();
                input.SelectAll();
                window.KeyTextInput(text);
                window.KeyPressQwerty(key, RawInputModifiers.None);
                window.KeyReleaseQwerty(key, RawInputModifiers.None);
            }
            Edit("45", PhysicalKey.Enter);
            Edit("7", PhysicalKey.Escape);
            var log = window.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text?.Contains("Committed") == true);
            Assert.StartsWith("Canceled", log.Text);
            Assert.Contains("Preview", log.Text);
            Assert.Equal(45, row.Value);
            var before = log.Text;
            Click("Reset");
            Assert.Equal(16, row.Value);
            Assert.Equal(before, log.Text);
            Click("Clear");
            Assert.Equal("", log.Text);
        }
        finally { window.Close(); }
    }
}
