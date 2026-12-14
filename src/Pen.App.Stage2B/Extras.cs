using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Pen.Core;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    private readonly Button zoom=new();
    private bool canvasOnly,confirmed,asking;
    private Window? shortcuts;
    private TextBox? search;

    private void BuildExtras(MenuItem view,MenuItem help,StackPanel bar)
    {
        Register("keys","Keyboard shortcuts","Shift+OemQuestion",Shortcuts);
        Register("notes","Notes and known limitations","",Notes);
        Register("settings","Brush settings","",ShowSettings);
        Register("canvas","Canvas only","Tab",ToggleCanvas);
        help.Items.Add(CommandItem("keys"));help.Items.Add(CommandItem("notes"));
        view.Items.Add(CommandItem("canvas"));
        var levels=new ContextMenu();
        foreach(int n in new[]{25,33,50,67,100,150,200,300,400,800})
        {
            Register("zoom"+n,"Zoom to "+n+"%","",()=>{board.View.Set(board.W/2,board.H/2,n/100d);board.Refresh();});
            levels.Items.Add(CommandItem("zoom"+n));
        }
        zoom.ContextMenu=levels;zoom.Click+=(_,_)=>levels.Open(zoom);
        angle.DoubleTapped+=(_,e)=>{Navigate("reset");angle.Text="0";e.Handled=true;};
        AddHandler(PointerPressedEvent,(_,e)=>{
            if(e.Source is Visual source && Avalonia.VisualTree.VisualExtensions.FindAncestorOfType<Pen.Controls.NumericSetting>(source) is { } row
                && dockNumbers.ContainsValue(row)) return;
            if(!settingsPanel.IsVisible || new Rect(settingsPanel.Bounds.Size).Contains(e.GetPosition(settingsPanel))) return;
            if(e.Pointer.Type==PointerType.Pen && new Rect(board.Bounds.Size).Contains(e.GetPosition(board))) suppress=true;
            HideSettings();e.Handled=true;
        },RoutingStrategies.Tunnel);
        Closed+=(_,_)=>{preview.Dispose();foreach(var t in thumbnails.Values) t.Bitmap.Dispose();};
    }

    private void ToggleCanvas()
    {
        HideSettings();
        canvasOnly=!canvasOnly;
        foreach(var c in root.Children) if(c!=board && c!=settingsPanel) c.IsVisible=!canvasOnly;
        root.ColumnDefinitions[0].Width=root.ColumnDefinitions[2].Width=new(canvasOnly?0:240);
        root.RowDefinitions[1].Height=new(canvasOnly?0:28);
        root.RowDefinitions[3].Height=new(canvasOnly?0:34);
    }

    private void Shortcuts()
    {
        var field=search=new TextBox { PlaceholderText="Search commands or keys" };
        var list=new StackPanel {Spacing=8};
        void Filter()
        {
            list.Children.Clear();
            foreach(var cmd in registry.All)
            {
                string line=(cmd.Label+"    "+cmd.Gesture.Replace("Shift+OemQuestion","?").Replace("|"," / ")).Trim();
                if(line.Contains(field.Text??"",StringComparison.OrdinalIgnoreCase))
                    list.Children.Add(new TextBlock { Text=line });
            }
        }
        field.TextChanged+=(_,_)=>Filter();Filter();
        var panel=new DockPanel { Margin=new(16) };
        DockPanel.SetDock(field,Dock.Top);panel.Children.Add(field);
        panel.Children.Add(new ScrollViewer {Content=list,Margin=new(0,12)});
        var window=shortcuts=new Window {Title="Keyboard shortcuts",Content=panel,Width=420,Height=460,
            WindowStartupLocation=WindowStartupLocation.CenterOwner};
        window.AddHandler(KeyDownEvent,(_,e)=>{if(e.Key==Key.Escape) {e.Handled=true;window.Close();}},RoutingStrategies.Tunnel);
        window.Opened+=(_,_)=>field.Focus();
        window.Closed+=(_,_)=>{shortcuts=null;search=null;board.Focus();};
        _=window.ShowDialog(this);
    }

    private async void ConfirmClose(object? sender,WindowClosingEventArgs e)
    {
        if(testing || confirmed || (Doc.Revision==0 && !Doc.Active)) return;
        e.Cancel=true;
        if(asking) return;
        asking=true;
        var panel=new StackPanel { Margin=new(16),Spacing=10 };
        var dialog=new Window {Title="Discard painting?",Width=410,Height=155,Content=panel,
            WindowStartupLocation=WindowStartupLocation.CenterOwner};
        panel.Children.Add(new TextBlock {Text="Closing loses layers and undo history.\nA PNG only keeps the flattened image."});
        var buttons=Row();
        buttons.Children.Add(ButtonFor("Keep painting","Cancel close",()=>dialog.Close(false)));
        buttons.Children.Add(ButtonFor("Discard","Discard painting",()=>dialog.Close(true)));
        panel.Children.Add(buttons);
        confirmed=await dialog.ShowDialog<bool>(this);
        asking=false;
        if(confirmed) Close();
    }
}
