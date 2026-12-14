using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Pen.Interaction;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    private readonly List<Action> sectionToggles=[];
    private readonly List<Border> sections=[];
    private readonly Dictionary<string,Button> choices=[];
    private readonly TextBlock lightness=new() { VerticalAlignment=VerticalAlignment.Center,FontSize=11 };
    private readonly Border tab=new(),tabs=new(),footer=new();
    private readonly StackPanel dock=new() {Margin=new(10,0),VerticalAlignment=VerticalAlignment.Top};
    private readonly StackPanel layerActions=Row();
    private bool Dark=>ActualThemeVariant==ThemeVariant.Dark;
    private static readonly IBrush Accent=Brush.Parse("#2563EB");
    private static readonly FontFamily Symbols=new("Segoe Fluent Icons, Segoe MDL2 Assets");
    private static Button Symbol(Button b,string glyph)
    {
        b.Content=glyph;b.FontFamily=Symbols;b.FontSize=14;
        return b;
    }

    private Button Choice(string id,string glyph,double width)
    {
        var b=Icon(glyph,id);
        if(glyph[0]>=0xe000) Symbol(b,glyph);
        if(id=="brush") b.Content=new PathIcon {Width=15,Height=15,Data=Geometry.Parse("M2 16C3 12 6 12 8 14C10 16 8 20 1 20Q2 19 2 16Z M7 12L18 1Q21 -1 20 3L10 15Z")};
        if(id=="air") b.Content=new PathIcon {Width=16,Height=16,Data=Geometry.Parse("M1 17L8 10L11 13L4 20Z M9 5h3v3h-3Z M14 8h3v3h-3Z M14 2h2v2h-2Z M19 5h2v2h-2Z M19 0h2v2h-2Z")};
        if(id=="round") b.FontSize=17;
        b.Width=width;b.Height=29;
        choices[id]=b;
        return b;
    }

    private void UpdateSelection()
    {
        foreach(var (id,b) in choices)
        {
            bool on=id switch
            {
                "brush"=>!picker && !alt,"pick"=>picker || alt,
                "paint"=>!painter.Current.Erase,"erase"=>painter.Current.Erase,
                "round"=>painter.Tool==Tool.Round,"air"=>painter.Tool==Tool.Airbrush,
                "pencil"=>painter.Tool==Tool.Pencil,"eraser"=>painter.Tool==Tool.Eraser,
                _=>false
            };
            if(ReferenceEquals(b.Background,Accent)==on) continue;
            if(on)
            {
                b.Background=Accent;b.Foreground=Brushes.White;
                b.BorderBrush=Accent;
            }
            else
            {
                b.ClearValue(BackgroundProperty);b.ClearValue(ForegroundProperty);
                b.ClearValue(BorderBrushProperty);
            }
        }
    }

    private Border Section(string name,Control body,Control? action=null)
    {
        var group=new StackPanel {Spacing=5};
        var header=new DockPanel {Height=28};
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
        button.FontSize=11.5;button.Opacity=.78;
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
        var settings=Icon("Settings…","settings");
        settings.Background=settings.BorderBrush=Brushes.Transparent;
        dock.Children.Add(Section("Brush options",options,settings));
        dock.Children.Add(Section("Color",colors,lightness));
        Put(new ScrollViewer {Content=dock},0,2);
        Put(board,1,2);Put(notice,1,2);
        foreach(var (id,glyph) in new[]{("add","\uE710"),("copy","\uE8C8"),("clear","\uE894"),("delete","\uE74D")})
            layerActions.Children.Add(Symbol(Icon(glyph,id),glyph));
        var right=Section("Layers",layers,layerActions);
        right.Margin=new(10,0);right.VerticalAlignment=VerticalAlignment.Top;
        Put(new ScrollViewer {Content=right},2,2);
        var bottom=new Grid {ColumnDefinitions=new("*,Auto"),Margin=new(10,0)};
        zoom.Padding=new(6,1);zoom.MinHeight=0;zoom.Height=26;
        bar.VerticalAlignment=VerticalAlignment.Center;
        bottom.Children.Add(status);Grid.SetColumn(bar,1);bottom.Children.Add(bar);
        footer.Child=bottom;footer.BorderThickness=new(0,1,0,0);Put(footer,0,3,3);
        StyleLayout();
    }

    private void StyleLayout()
    {
        Resources["ButtonBackground"]=Brush.Parse(Dark?"#313A48":"#E8EDF4");
        Resources["ButtonBorderBrush"]=Brush.Parse(Dark?"#465368":"#C4CEDC");
        root.Background=tab.Background=Brush.Parse(Dark?"#20252D":"#F5F7FA");
        tabs.Background=Brush.Parse(Dark?"#171B22":"#E1E7EF");
        var line=Brush.Parse(Dark?"#414A57":"#C6D0DE");
        footer.BorderBrush=tabs.BorderBrush=tab.BorderBrush=line;
        foreach(var s in sections) s.BorderBrush=line;
        settingsPanel.Background=root.Background;
        StyleRows();
    }

    private static void CompactNumber(NumericUpDown input)
    {
        input.ShowButtonSpinner=false;
        input.Width=48;input.MinWidth=0;input.MinHeight=0;input.Height=24;
        input.Padding=new(5,1);
        input.VerticalContentAlignment=VerticalAlignment.Center;
    }

    private static Grid SettingRow(string label,Slider slider,NumericUpDown number)
    {
        CompactNumber(number);
        var row=new Grid {ColumnDefinitions=new("65,*,48"),Height=29};
        // Fluent's slider template has a 48 DIP track host. Center it in
        // the compact row and keep its pointer target within that row.
        slider.Height=48;slider.Margin=new(0,-10,6,-10);
        var track=new Border {ClipToBounds=true,Child=slider};
        row.Children.Add(new TextBlock {Text=label,VerticalAlignment=VerticalAlignment.Center});
        Grid.SetColumn(track,1);Grid.SetColumn(number,2);
        row.Children.Add(track);row.Children.Add(number);
        return row;
    }
}
