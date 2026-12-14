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
    private static string FavoritePath=>Path.ChangeExtension(Preference,"colors.json");
    private static IBrush Swatch(uint n)=>new SolidColorBrush(Color.FromRgb((byte)n,(byte)(n>>8),(byte)(n>>16)));

    private void BuildColors()
    {
        palette.RGB=painter.Color;
        if(!testing && File.Exists(FavoritePath)) palette.Restore(File.ReadAllText(FavoritePath));
        colors.Spacing=6;
        var pair=Row();pair.Spacing=5;
        front.CornerRadius=back.CornerRadius=new(4);
        front.BorderThickness=back.BorderThickness=new(1);
        front.BorderBrush=back.BorderBrush=Brushes.SlateGray;
        hex.MinHeight=0;hex.Height=26;hex.Padding=new(6,1);
        hex.VerticalContentAlignment=Avalonia.Layout.VerticalAlignment.Center;
        pair.Children.Add(front);pair.Children.Add(back);
        pair.Children.Add(ButtonFor("⇆","Swap colors (X)",Swap));
        pair.Children.Add(hex);
        hex.LostFocus+=(_,_)=>{palette.Parse(hex.Text??"");RefreshColors();};
        hex.KeyDown+=(_,e)=>{if(e.Key==Avalonia.Input.Key.Enter) board.Focus();};
        colors.Children.Add(pair);
        wheel=new Wheel(palette,RefreshColors);
        colors.Children.Add(wheel);
        var row=Row();
        for(int i=0;i<3;i++)
        {
            int shift=i*8;
            row.Children.Add(new TextBlock {Text="RGB"[i].ToString(),Width=17,VerticalAlignment=Avalonia.Layout.VerticalAlignment.Center});
            var field=rgb[i]=new NumericUpDown { Width=110,Minimum=0,Maximum=255,Increment=1 };
            CompactNumber(field);
            row.Children.Add(field);
            field.ValueChanged+=(_,_)=>{
                if(syncing || field.Value==null) return;
                palette.RGB=(palette.RGB&~(255u<<shift))|((uint)field.Value<<shift);
                RefreshColors();
            };
        }
        colors.Children.Add(row);
        colors.Children.Add(new TextBlock {Text="Favorites",FontSize=11,Opacity=.8});
        var slots=Row();
        slots.Spacing=3;
        for(int i=0;i<8;i++)
        {
            int index=i;
            var slot=favorites[i]=new Button {Padding=new(0),Width=24.5,Height=25,MinHeight=0,MinWidth=0,HorizontalContentAlignment=Avalonia.Layout.HorizontalAlignment.Center};
            slot.BorderThickness=new(1);slot.BorderBrush=Brush.Parse("#909DAF");slot.CornerRadius=new(3);
            ToolTip.SetTip(slot,$"Favorite {i+1} · tap to save or pick, drag to swap");
            slot.ContextMenu=new ContextMenu { Items={ Item("Clear favorite",()=>{palette.Slots[index]=null;Persist();}) } };
            slot.AddHandler(PointerReleasedEvent,(_,e)=>{
                if(e.InitialPressMouseButton!=Avalonia.Input.MouseButton.Left) return;
                var p=e.GetPosition(slots);
                int dest=(int)Math.Floor(p.X/(slot.Width+slots.Spacing));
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
        lightness.Text=$"L  {palette.Lightness():P1}";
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
