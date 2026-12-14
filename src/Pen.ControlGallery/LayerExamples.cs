using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Pen.Controls;
using Pen.Core;

namespace Pen.ControlGallery;

/// <summary>Both views observe the same small document. All edits happen in this host.</summary>
internal sealed class LayerExamples : StackPanel
{
    private readonly Document document = new(32, 32);
    private readonly LayerList simple = new();
    private readonly LayerList advanced = new(advanced: true, thumbnail: Thumbnail);
    private readonly NumericSetting opacity;
    private readonly TextBox name = new() { Height = 26, MinHeight = 0, Padding = new(5, 1) };
    private readonly Button add = new() { Content = "Add" }, delete = new() { Content = "Delete" },
        undo = new() { Content = "Undo" }, redo = new() { Content = "Redo" };
    private readonly Action<string> log;

    public LayerExamples(Action<string> log)
    {
        this.log = log;
        document.Rename(document.Layers[2], "Ink and fine details");
        document.Rename(document.Current, "Sketch");
        document.SetOpacity(document.Current, .65);
        document.Lock(document.Layers[0]);
        baseline = document.Count;
        var actions = new UniformGrid { Columns = 4, Rows = 1 };
        foreach (var button in new[] { add, delete, undo, redo })
        {
            button.MinWidth = 0;
            button.Padding = new(1);
            button.Height = 27;
            button.HorizontalContentAlignment = HorizontalAlignment.Center;
            button.Margin = new(1, 0);
            actions.Children.Add(button);
        }
        add.Click += (_, _) => { document.Add(); Refresh("Add"); };
        delete.Click += (_, _) => { document.Delete(); Refresh("Delete"); };
        undo.Click += (_, _) => { document.Undo(); Refresh("Undo"); };
        redo.Click += (_, _) => { document.Redo(); Refresh("Redo"); };
        opacity = LayerOpacity.Create(document, () => { }, () => Refresh("Opacity"));
        AutomationProperties.SetName(name, "Layer name");
        name.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) name.Text = document.Current.Name;
            else if (e.Key == Key.Enter) Rename();
            else return;
            e.Handled = true;
        };
        var rename = new Button { Content = "Rename", Height = 26, MinHeight = 0, Padding = new(6, 1) };
        rename.Click += (_, _) => Rename();
        DockPanel.SetDock(rename, Dock.Right);
        simple.Requested += Handle;
        advanced.Requested += Handle;
        advanced.MoveRequested += (layer, index) =>
        {
            document.Move(layer, index);
            Refresh("Move");
        };
        Spacing = Compact.Gap;
        Children.Add(actions);
        Children.Add(new DockPanel { Children = { rename, name } });
        Children.Add(opacity);
        Children.Add(new CollapsibleSection("Stage 2B", View(advanced)));
        Children.Add(new CollapsibleSection("Stage 2A", View(simple)));
        Refresh();
    }

    private readonly int baseline;
    private static ScrollViewer View(LayerList list) => new() { Content = list, MaxHeight = 140 };

    private static Control Thumbnail(Layer layer)
    {
        var fill = new SolidColorBrush(layer.Name switch
        {
            "Sketch" => Color.Parse("#6993D7"), "Layer 1" => Color.Parse("#E5B878"),
            _ => Color.Parse("#395267")
        });
        return new Border { Width = 36, Height = 28, Background = fill, CornerRadius = new(3) };
    }

    private void Rename()
    {
        if (!string.IsNullOrWhiteSpace(name.Text) && name.Text != document.Current.Name)
            document.Rename(document.Current, name.Text);
        Refresh("Rename");
    }

    private void Handle(Layer layer, LayerAction action)
    {
        switch (action)
        {
            case LayerAction.Select: document.Select(layer); break;
            case LayerAction.Visibility: document.Visibility(layer); break;
            case LayerAction.Lock: document.Lock(layer); break;
            case LayerAction.AlphaLock: document.Lock(layer, true); break;
            case LayerAction.Rename: name.Focus(); name.SelectAll(); return;
        }
        Refresh(action.ToString(), layer);
    }

    private void Refresh(string? operation = null, Layer? target = null)
    {
        simple.Refresh(document);
        advanced.Refresh(document);
        name.Text = document.Current.Name;
        opacity.Value = document.Current.Opacity * 100;
        delete.IsEnabled = document.Layers.Count > 1;
        undo.IsEnabled = document.Count > baseline;
        redo.IsEnabled = document.RedoCount > 0;
        if (operation != null) log($"{operation,-11}{(target ?? document.Current).Name}");
    }
}
