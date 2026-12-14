using Avalonia.Controls;
using Pen.Controls;
using Pen.Interaction;

namespace Pen.ControlGallery;

internal sealed class PromotionExamples : StackPanel
{
    public PromotionExamples(Action<string> log)
    {
        Spacing = Compact.Gap;
        var tools = new CompactSelector<Tool>("Brush", [Tool.Round, Tool.Pencil], Tool.Round, labelWidth: 55);
        var brushes = new Dictionary<Tool, Settings> { [Tool.Round] = new(), [Tool.Pencil] = new() { Size = 10, Promoted = ["Size"] } };
        var settings = new StackPanel { Spacing = 3 };
        var dock = new StackPanel { Spacing = 3 };
        Children.Add(tools);
        Children.Add(new CollapsibleSection("Settings", settings));
        Children.Add(new CollapsibleSection("Dock", dock));
        void Load(Tool tool)
        {
            var model = brushes[tool];
            settings.Children.Clear();
            dock.Children.Clear();
            void Add(string key, int min, int max, double value, Action<double> write)
            {
                var eye = new PromotionToggle(key, model.Promoted.Contains(key));
                var edit = new NumericSetting(key, min, max, value, labelWidth: 48);
                var peer = new NumericSetting(key, min, max, value) { IsVisible = eye.IsChecked == true };
                void FromEdit(double n) { write(n); peer.Value = n; }
                void FromDock(double n) { write(n); edit.Value = n; }
                edit.Preview += FromEdit;
                edit.Canceled += FromEdit;
                peer.Preview += FromDock;
                peer.Canceled += FromDock;
                eye.Requested += show =>
                {
                    if (show) model.Promoted.Add(key); else model.Promoted.Remove(key);
                    peer.IsVisible = show;
                    log($"{tool}   {key} {(show ? "shown" : "hidden")}");
                };
                settings.Children.Add(new DockPanel { Children = { eye, edit } });
                dock.Children.Add(peer);
            }
            Add("Size", 1, 300, model.Size, n => model.Size = n);
            Add("Opacity", 0, 100, model.Opacity * 100, n => model.Opacity = n / 100);
            Add("Bend", -100, 100, model.Bend * 100, n => model.Bend = n / 100);
        }
        tools.Changed += Load;
        Load(tools.Value);
    }
}
