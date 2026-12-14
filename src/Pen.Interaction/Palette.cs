using System.Text.Json;

namespace Pen.Interaction;

public sealed class Palette
{
    public double Hue,Saturation,Value;
    public uint Background=0xffffff;
    public uint?[] Slots { get; private set; }=new uint?[8];
    public uint RGB
    {
        get
        {
            double h=Hue/60;
            double Channel(double n)
            {
                double k=(n+h)%6;
                return Value*(1-Saturation*Math.Clamp(Math.Min(k,4-k),0,1));
            }
            return (uint)Math.Round(Channel(5)*255) | (uint)Math.Round(Channel(3)*255)<<8 | (uint)Math.Round(Channel(1)*255)<<16;
        }
        set
        {
            double r=(value&255)/255d,g=((value>>8)&255)/255d,b=(value>>16)/255d;
            Value=Math.Max(r,Math.Max(g,b));
            double delta=Value-Math.Min(r,Math.Min(g,b));
            Saturation=Value==0?0:delta/Value;
#if FAULTS
            if(Faults.Has("lose-hue")) Hue=0;
#endif
            if(delta>0) Hue=(360+60*(Value==r ? (g-b)/delta : Value==g ? 2+(b-r)/delta : 4+(r-g)/delta))%360;
        }
    }

    public string Hex=>$"#{RGB&255:X2}{(RGB>>8)&255:X2}{RGB>>16:X2}";
    public bool Parse(string text)
    {
#if FAULTS
        if(Faults.Has("short-hex")) return false;
#endif
        if(!text.StartsWith('#') || text.Length is not (4 or 7)) return false;
        var s=text[1..];
        if(s.Length==3) s=string.Concat(s.Select(c=>new string(c,2)));
        if(!s.All(Uri.IsHexDigit)) return false;
        uint n=Convert.ToUInt32(s,16);
        RGB=(n>>16)|(n&0xff00)|((n&255)<<16);
        return true;
    }

    public void Swap() => (Background,RGB)=(RGB,Background);
    public void Favorite(int i)
    {
#if FAULTS
        if(Faults.Has("forget")) return;
#endif
        if(Slots[i] is uint value) RGB=value;
        else Slots[i]=RGB;
    }
    public void Exchange(int i,int j)=>(Slots[i],Slots[j])=(Slots[j],Slots[i]);
    public string Save()=>JsonSerializer.Serialize(Slots);
    public void Restore(string text)
    {
        Slots=new uint?[8];
        try
        {
            if(JsonSerializer.Deserialize<uint?[]>(text) is { Length:8 } slots && slots.All(v=>v is null or <=0xffffff)) Slots=slots;
        }
        catch(JsonException) { }
    }

    public void Wheel(double x,double y,bool ring)
    {
#if FAULTS
        if(Faults.Has("flip-wheel")) y=-y;
#endif
        if(ring) Hue=(Math.Atan2(y,x)*180/Math.PI+510)%360;
        else
        {
            double c=Math.Clamp((x+.5)/1.5,0,1);
            double w=Math.Clamp((1-c)/2-y/Math.Sqrt(3),0,1-c);
            Value=c+w;
            if(Value>0) Saturation=c/Value;
        }
    }

    public double Lightness()
    {
        static double Linear(double c)=>c<=.04045?c/12.92:Math.Pow((c+.055)/1.055,2.4);
#if FAULTS
        if(Faults.Has("gray")) return Value;
#endif
        var rgb=RGB;
        double r=Linear((rgb&255)/255d),g=Linear((rgb>>8&255)/255d),b=Linear((rgb>>16)/255d);
        return .2104542553*Math.Cbrt(.4122214708*r+.5363325363*g+.0514459929*b)
             + .793617785*Math.Cbrt(.2119034982*r+.6806995451*g+.1073969566*b)
             - .0040720468*Math.Cbrt(.0883024619*r+.2817188376*g+.6299787005*b);
    }
}

public sealed record Command(string Id,string Label,string Gesture,Action Run,Func<bool>? Available=null);
public sealed class Registry
{
    private readonly Dictionary<string,Command> commands=[];
    private readonly Dictionary<string,Command> shortcuts=new(StringComparer.OrdinalIgnoreCase);
    public IEnumerable<Command> All=>commands.Values;
    public Command this[string id]=>commands[id];
    public void Add(Command command)
    {
        foreach(var key in command.Gesture.Split('|',StringSplitOptions.RemoveEmptyEntries))
            if(!shortcuts.TryAdd(key,command)) throw new InvalidOperationException("Duplicate shortcut "+key);
        commands.Add(command.Id,command);
    }
    public bool Execute(string key)
    {
        if(!shortcuts.TryGetValue(key,out var command) || command.Available?.Invoke()==false) return false;
        command.Run();
        return true;
    }
}
