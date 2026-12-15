using Pen.Controls;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Pen.Interaction;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    private readonly List<CollapsibleSection> sections=[];
    private ToolGroup brushTypes=null!, modes=null!;
    private readonly TextBlock lightness=new() { VerticalAlignment=VerticalAlignment.Center,FontSize=11 };
    private readonly Border tab=new(),tabs=new();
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

    private ToolButton Choice(string id,string glyph,double width)
    {
        var cmd=registry[id];
        var b=new ToolButton(id,(cmd.Label+" "+cmd.Gesture).Trim(),glyph,width);
        if(glyph[0]>=0xe000) Symbol(b,glyph);
        if(id=="brush") b.Content=new PathIcon {Width=15,Height=15,Data=Geometry.Parse("M2 16C3 12 6 12 8 14C10 16 8 20 1 20Q2 19 2 16Z M7 12L18 1Q21 -1 20 3L10 15Z")};
        if(id=="air") b.Content=new PathIcon {Width=16,Height=16,Data=Geometry.Parse("M1 17L8 10L11 13L4 20Z M9 5h3v3h-3Z M14 8h3v3h-3Z M14 2h2v2h-2Z M19 5h2v2h-2Z M19 0h2v2h-2Z")};
        if(id=="round") b.FontSize=17;
        return b;
    }

    private void UpdateSelection()
    {
        tools.SelectedId=picker || alt ? "pick" : "brush";
#if STAGE3C
        if(regionTool is "select" or "bucket" or "transform")tools.SelectedId=regionTool;
#if STAGE5B
        if(objectTools!=null)
        {
            if(ObjectTool)objectTools.SelectedId=regionTool!;
            tools.ShowSelection(!ObjectTool);objectTools.ShowSelection(ObjectTool);
        }
#endif
#endif
        modes.SelectedId=painter.Current.Erase ? "erase" : "paint";
        brushTypes.SelectedId=painter.Tool switch
        {
            Tool.Smudge=>"smudge",Tool.Blender=>"blender",
            Tool.Round=>"round", Tool.Airbrush=>"air",
            Tool.Pencil=>"pencil", Tool.Eraser=>"eraser",
            _=>throw new InvalidOperationException("Unknown brush type.")
        };
    }

    private CollapsibleSection Section(string name,Control body,Control? action=null)
    {
        var section=new CollapsibleSection(name,body,action);
        sections.Add(section);
        return section;
    }

    private void BuildLayout()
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
#if STAGE3C
        brushPanel=dock.Children[^1];dock.Children.Add(regionPanel);
#endif
        dock.Children.Add(Section("Color",colors,lightness));
        Put(new ScrollViewer {Content=dock},0,2);
        Put(board,1,2);Put(notice,1,2);
        foreach(var (id,glyph) in new[]{("add","\uE710"),("copy","\uE8C8"),("clear","\uE894"),("delete","\uE74D")})
            layerActions.Children.Add(Symbol(Icon(glyph,id),glyph));
        var right=Section("Layers",layers,layerActions);
        right.Margin=new(Compact.Gutter,0);right.VerticalAlignment=VerticalAlignment.Top;
        Put(new ScrollViewer {Content=right},2,2);
        Put(status,0,3,3);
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
        tabs.BorderBrush=tab.BorderBrush=line;
    }

    private static void CompactNumber(NumericUpDown input)
    {
        input.ShowButtonSpinner=false;
        input.Width=48;input.MinWidth=0;input.MinHeight=0;input.Height=24;
        input.Padding=new(5,1);
        input.VerticalContentAlignment=VerticalAlignment.Center;
    }

}
