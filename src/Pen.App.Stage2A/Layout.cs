using Pen.Controls;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Pen.Interaction;

namespace Pen.App.Stage2A;

internal sealed partial class PainterWindow
{
    private readonly List<Action> sectionToggles=[];
    private readonly List<Border> sections=[];
    private readonly Dictionary<Tool,Button> choices=[];
    private readonly Dictionary<Pen.Core.Layer,Border> rows=[];
    private readonly Border tab=new(),tabs=new(),footer=new();
    private readonly StackPanel dock=new() {Margin=new(Compact.Gutter,0),VerticalAlignment=VerticalAlignment.Top};
    private readonly StackPanel layerActions=Row();
    private bool Dark=>ActualThemeVariant==ThemeVariant.Dark;
    private static readonly IBrush Accent=Compact.Accent;
    private static readonly FontFamily Symbols=new("Segoe Fluent Icons, Segoe MDL2 Assets");
    private static Button Symbol(Button b,string glyph)
    {
        b.Content=glyph;b.FontFamily=Symbols;b.FontSize=14;
        return b;
    }

    private void UpdateSelection()
    {
        foreach(var (tool,button) in choices)
        {
            bool active=tool==painter.Effective;
            if(ReferenceEquals(button.Background,Accent)==active) continue;
            if(active)
            {
                button.Background=button.BorderBrush=Accent;
                button.Foreground=Brushes.White;
            }
            else
            {
                button.ClearValue(BackgroundProperty);
                button.ClearValue(BorderBrushProperty);
                button.ClearValue(ForegroundProperty);
            }
        }
    }

    private void StyleRows()
    {
        foreach(var (layer,row) in rows)
        {
            bool active=layer==Doc.Current;
            row.BorderBrush=active?Accent:Brushes.Transparent;
            row.Background=active ? Compact.Palette(Dark).Selected : Compact.Palette(Dark).Item;
        }
    }

    private Border Section(string name,Control body,Control? action=null)
    {
        var group=new StackPanel {Spacing=Compact.Gap};
        var header=new DockPanel {Height=Compact.Header};
        if(action!=null)
        {
            DockPanel.SetDock(action,Dock.Right);
            header.Children.Add(action);
        }
        string Caption()=> (body.IsVisible?"▾   ":"▸   ")+name.ToUpperInvariant();
        void Toggle(){body.IsVisible=!body.IsVisible;}
        var button=ButtonFor(Caption(),name,Toggle);
        body.PropertyChanged+=(_,e)=>{if(e.Property==IsVisibleProperty) button.Content=Caption();};
        sectionToggles.Add(Toggle);
        button.FontWeight=FontWeight.SemiBold;
        button.FontSize=Compact.Heading;button.Opacity=.78;
        button.Background=button.BorderBrush=Brushes.Transparent;
        button.HorizontalAlignment=HorizontalAlignment.Stretch;
        button.HorizontalContentAlignment=HorizontalAlignment.Left;
        button.Padding=new(1,0);
        header.Children.Add(button);
        group.Children.Add(header);group.Children.Add(body);
        var frame=new Border { Child=group,Padding=new(0,7,0,10),BorderThickness=new(0,0,0,1) };
        sections.Add(frame);
        return frame;
    }

    private void BuildLayout(StackPanel bar)
    {
        Put(menu,0,0,3);
        tab.Child=new TextBlock {Text="Untitled",FontWeight=FontWeight.SemiBold};
        tab.Padding=new(13,3);tab.Margin=new(7,3,0,0);tab.HorizontalAlignment=HorizontalAlignment.Left;
        tab.CornerRadius=new(4,4,0,0);tab.BorderThickness=new(1,1,1,0);
        tabs.Child=tab;tabs.BorderThickness=new(0,1,0,1);Put(tabs,0,1,3);
        dock.Children.Add(Section("Tools",tools));
        dock.Children.Add(Section("Brush options",options));
        dock.Children.Add(Section("Color",colors));
        Put(new ScrollViewer {Content=dock},0,2);
        Put(board,1,2);Put(notice,1,2);
        layerActions.Children.Add(Symbol(ButtonFor("+","New layer",()=>Edit(()=>Doc.Add())),"\uE710"));
        layerActions.Children.Add(Symbol(ButtonFor("Delete","Delete layer",()=>Edit(Doc.Delete)),"\uE74D"));
        var right=Section("Layers",layers,layerActions);
        right.Margin=new(Compact.Gutter,0);right.VerticalAlignment=VerticalAlignment.Top;
        Put(new ScrollViewer {Content=right},2,2);
        var bottom=new Grid {ColumnDefinitions=new("*,Auto"),Margin=new(Compact.Gutter,0)};
        bar.VerticalAlignment=VerticalAlignment.Center;
        bottom.Children.Add(status);Grid.SetColumn(bar,1);bottom.Children.Add(bar);
        footer.Child=bottom;footer.BorderThickness=new(0,1,0,0);Put(footer,0,3,3);
        StyleLayout();
    }

    private void StyleLayout()
    {
        var paletteColors = Compact.Palette(Dark);
        Resources["ButtonBackground"]=paletteColors.Button;
        Resources["ButtonBorderBrush"]=paletteColors.Outline;
        root.Background=tab.Background=paletteColors.Surface;
        tabs.Background=paletteColors.Strip;
        var line=paletteColors.Divider;
        footer.BorderBrush=tabs.BorderBrush=tab.BorderBrush=line;
        foreach(var s in sections) s.BorderBrush=line;

        StyleRows();
    }

}
