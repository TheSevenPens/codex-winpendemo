using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Pen.Interaction;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    private readonly Palette palette=new();
    private readonly TextBox hex=new() { Width=100 };
    private readonly Button[] favorites=new Button[8];
    private readonly NumericUpDown[] rgb=new NumericUpDown[3];
    private readonly Border front=new() {Width=28,Height=28};
    private readonly Border back=new() {Width=28,Height=28};
    private Wheel? wheel;
    private bool syncing;
    private static readonly string FavoritePath=Path.ChangeExtension(Preference,"colors.json");
    private static IBrush Swatch(uint n)=>new SolidColorBrush(Color.FromRgb((byte)n,(byte)(n>>8),(byte)(n>>16)));

    private void BuildColors()
    {
        palette.RGB=painter.Color;
        if(!testing && File.Exists(FavoritePath)) palette.Restore(File.ReadAllText(FavoritePath));
        var pair=Row();
        pair.Children.Add(front);pair.Children.Add(back);
        pair.Children.Add(ButtonFor("⇆","Swap colors (X)",Swap));
        pair.Children.Add(hex);
        hex.LostFocus+=(_,_)=>{palette.Parse(hex.Text??"");RefreshColors();};
        hex.KeyDown+=(_,e)=>{if(e.Key==Avalonia.Input.Key.Enter) board.Focus();};
        colors.Children.Add(pair);
        wheel=new Wheel(palette,RefreshColors);
        colors.Children.Add(wheel);
        for(int i=0;i<3;i++)
        {
            var row=Row();
            int shift=i*8;
            row.Children.Add(new TextBlock {Text="RGB"[i].ToString(),Width=22});
            var field=rgb[i]=new NumericUpDown { Width=110,Minimum=0,Maximum=255,Increment=1 };
            row.Children.Add(field);
            field.ValueChanged+=(_,_)=>{
                if(syncing || field.Value==null) return;
                palette.RGB=(palette.RGB&~(255u<<shift))|((uint)field.Value<<shift);
                RefreshColors();
            };
            colors.Children.Add(row);
        }
        var slots=Row();
        slots.Spacing=2;
        for(int i=0;i<8;i++)
        {
            int index=i;
            var slot=favorites[i]=new Button {Padding=new(0),Width=22,Height=25,MinWidth=0,HorizontalContentAlignment=Avalonia.Layout.HorizontalAlignment.Center};
            ToolTip.SetTip(slot,$"Favorite {i+1} · tap to save or pick, drag to swap");
            slot.ContextMenu=new ContextMenu { Items={ Item("Clear favorite",()=>{palette.Slots[index]=null;Persist();}) } };
            slot.AddHandler(PointerReleasedEvent,(_,e)=>{
                if(e.InitialPressMouseButton!=Avalonia.Input.MouseButton.Left) return;
                var p=e.GetPosition(slots);
                int dest=(int)(p.X/24);
                if(dest<0 || dest>=8) return;
                if(index==dest) palette.Favorite(index);
                else palette.Exchange(index,dest);
                Persist();
            },handledEventsToo:true);
            slots.Children.Add(slot);
        }
        colors.Children.Add(slots);
        RefreshColors();
    }

    private void Persist()
    {
        if(!testing)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FavoritePath)!);
            File.WriteAllText(FavoritePath,palette.Save());
        }
        RefreshColors();
    }
    private void Swap() { palette.Swap();RefreshColors(); }
    private void RefreshColors()
    {
        syncing=true;
        uint color=painter.Color=palette.RGB;
        front.Background=Swatch(color);
        back.Background=Swatch(palette.Background);
        hex.Text=palette.Hex;
        for(int i=0;i<3;i++) rgb[i].Value=(color>>(8*i))&255;
        for(int i=0;i<8;i++)
        {
            favorites[i].Background=palette.Slots[i] is uint n ? Swatch(n) : Brushes.Transparent;
            favorites[i].Content=palette.Slots[i]==null?"+":"";
        }
        wheel?.InvalidateVisual();
        syncing=false;
        UpdateStatus();
    }
}
