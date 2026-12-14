using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Pen.Controls;
using Pen.ControlGallery;
using Pen.Interaction;

public class PromotionToggleTests
{
    [AvaloniaFact]
    public void SilentRefreshAndOneRequestPerClickOrSpace()
    {
        var eye = new PromotionToggle("Bend", false);
        var window = new Window { Content = eye, Width = 100, Height = 100 };
        var requests = new List<bool>();
        eye.Requested += requests.Add;
        try
        {
            window.Show();
            window.UpdateLayout();
            Assert.Equal("Show Bend in dock", AutomationProperties.GetName(eye));
            eye.IsChecked = true;
            Assert.Empty(requests);
            var pos = eye.TranslatePoint(new Point(12, 12), window)!.Value;
            void Click()
            {
                window.MouseMove(pos);
                window.MouseDown(pos, MouseButton.Left);
                window.MouseUp(pos, MouseButton.Left);
            }
            Click();
            Assert.False(Assert.Single(requests));
            eye.Focus();
            window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
            Assert.Equal(new[] { false, true }, requests);
            eye.IsEnabled = false;
            Click();
            Assert.Equal(2, requests.Count);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void GalleryKeepsPromotionAndValuePerBrush()
    {
        var window = new GalleryWindow();
        try
        {
            window.Show();
            window.UpdateLayout();
            ComboBox List(string name) => window.GetVisualDescendants().OfType<ComboBox>()
                .Single(c => AutomationProperties.GetName(c) == name);
            List("Page").SelectedItem = "Promotions";
            List("Width").SelectedItem = 210;
            window.UpdateLayout();
            PromotionToggle Bend() => window.GetVisualDescendants().OfType<PromotionToggle>().Single(t => t.Setting == "Bend");
            var pos = Bend().TranslatePoint(new Point(10, 10), window)!.Value;
            window.MouseMove(pos);
            window.MouseDown(pos, MouseButton.Left);
            window.MouseUp(pos, MouseButton.Left);
            window.UpdateLayout();
            Assert.True(Bend().IsChecked);
            var dock = window.GetVisualDescendants().OfType<NumericSetting>().Last();
            Assert.True(dock.IsVisible);
            dock.GetVisualDescendants().OfType<Slider>().Single().Value = -37;
            List("Brush").SelectedItem = Tool.Pencil;
            window.UpdateLayout();
            Assert.False(Bend().IsChecked);
            List("Brush").SelectedItem = Tool.Round;
            window.UpdateLayout();
            Assert.True(Bend().IsChecked);
            Assert.Equal(-37, window.GetVisualDescendants().OfType<NumericSetting>().Last().Value);
        }
        finally { window.Close(); }
    }
}
