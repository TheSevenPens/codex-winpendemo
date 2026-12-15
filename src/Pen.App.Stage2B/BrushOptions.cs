using Avalonia.Controls;
using Pen.Interaction;
using Pen.Controls;
using System.Text.Json;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    private static string Promotions=>Path.ChangeExtension(Preference,"promoted.json");
    private void LoadPromotions()
    {
        if(testing || !File.Exists(Promotions)) return;
        try
        {
            var sets=JsonSerializer.Deserialize<Dictionary<Tool,HashSet<string>>>(File.ReadAllText(Promotions));
            if(sets!=null) foreach(var (tool,set) in sets)
                if(set!=null && painter.Options.ContainsKey(tool)) painter.Options[tool].Promoted=set;
        }
        catch(JsonException) { }
    }

    private void Promote(string name,bool show)
    {
        if(show) painter.Current.Promoted.Add(name);else painter.Current.Promoted.Remove(name);
        if(!testing)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Promotions)!);
            File.WriteAllText(Promotions,JsonSerializer.Serialize(painter.Options.ToDictionary(p=>p.Key,p=>p.Value.Promoted)));
        }
        if (promotionToggles.TryGetValue(name, out var eye)) eye.IsChecked = show;
        Choose(painter.Tool);
    }

    private readonly Dictionary<string,PromotionToggle> promotionToggles=[];
    private readonly Dictionary<string,NumericSetting> dockNumbers=[], editorNumbers=[];

    private void DrawSettings(StackPanel panel,bool full)
    {
        var s=painter.Current;
        var numbers=full?editorNumbers:dockNumbers;
        var peers=full?dockNumbers:editorNumbers;
        numbers.Clear();
        if(full) promotionToggles.Clear();
        void Add(string key,Control field)
        {
            if(!full) {panel.Children.Add(field);return;}
            var line=new DockPanel();
            var eye=promotionToggles[key]=new PromotionToggle(key,s.Promoted.Contains(key));
            eye.Requested+=show=>{ if(s==painter.Current) Promote(key,show); };
            line.Children.Add(eye);line.Children.Add(field);panel.Children.Add(line);
        }
        void Number(string key,double max,double value,Action<double> change,double min=0)
        {
            if(!full && !s.Promoted.Contains(key)) return;
            string unit=key switch
            {
                "Size" or "Min width" or "Taper"=>"px",
                "Rate"=>"dabs per second",
                _=>"%"
            };
            var row=numbers[key]=new NumericSetting(key,min,max,value,unit:unit);
            void Apply(double n)
            {
                change(n);
                if(s!=painter.Current) return;
                if(peers.TryGetValue(key,out var peer)) peer.Value=n;
                UpdateStatus();
                if(settingsPanel.IsVisible) { curve?.InvalidateVisual(); Preview(); }
            }
            row.Preview+=Apply;
            row.Canceled+=Apply;
            Add(key,row);
        }
        void Toggle(string key,string label,bool initial,Action<bool> change)
        {
            if(!full && !s.Promoted.Contains(key)) return;
            var check=new CheckBox { Content=label,IsChecked=initial };
            check.Click+=(_,_)=>{change(check.IsChecked==true);ChangedSetting(full);};
            Add(key,check);
        }
        Number("Size",300,s.Size,x=>{s.Size=x;board.Radius=x/2;},1);
        Number("Opacity",100,s.Opacity*100,x=>s.Opacity=x/100);
        Number("Bend",100,s.Bend*100,x=>s.Bend=x/100,-100);
        Number("Position",99,s.Position*100,x=>s.Position=x/100);
        Number("Pressure",99,s.Pressure*100,x=>s.Pressure=x/100);
        Number("Taper",600,s.Taper,x=>s.Taper=x);
        Toggle("End taper","End taper",s.EndTaper,x=>s.EndTaper=x);
        Number("Min width",300,s.Minimum,x=>s.Minimum=x);
        if(painter.Tool==Tool.Airbrush)
        {
            Toggle("Spray","Spray while held still",s.Spray,x=>s.Spray=x);
            Number("Rate",180,s.Rate,x=>s.Rate=x,1);
            Number("Flow",100,s.Flow*100,x=>s.Flow=x/100,1);
        }
#if STAGE3B
        else if(painter.Tool!=Tool.Pencil) Number("Hardness",100,s.Hardness*100,x=>s.Hardness=x/100);
        if(painter.Tool is Tool.Smudge or Tool.Blender)
        {
            Number("Strength",100,s.Strength*100,x=>s.Strength=x/100);
            Number("Length",100,s.Carry*100,x=>s.Carry=x/100);
            if(painter.Tool==Tool.Blender)Number("Tint",100,s.Tint*100,x=>s.Tint=x/100);
            Toggle("All","Sample all visible layers",s.VisibleSample,x=>s.VisibleSample=x);
        }
        Number("Spacing",100,s.Spacing*100,x=>s.Spacing=x/100,1);
        bool pencil=painter.Tool==Tool.Pencil;
        Number("Texture",100,(pencil?s.Grain:s.Texture)*100,x=>{if(pencil)s.Grain=x/100;else s.Texture=x/100;});
        Number("Scale",800,s.Scale*100,x=>s.Scale=x/100,10);
        Number("Scatter",100,s.Scatter*100,x=>s.Scatter=x/100);
        if(full)BrushDynamics(panel,s);
#else
        else if(painter.Tool==Tool.Pencil) Number("Grain",100,s.Grain*100,x=>s.Grain=x/100);
        else Number("Hardness",100,s.Hardness*100,x=>s.Hardness=x/100);
#endif
    }

    private void ChangedSetting(bool full)
    {
        UpdateStatus();
        if(full) Choose(painter.Tool);
        if(settingsPanel.IsVisible) { curve?.InvalidateVisual(); Preview(); }
    }
}
