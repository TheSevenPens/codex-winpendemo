using System.Numerics;

namespace Pen.Core;

// Color math uses straight sRGB. The tile compositor exchanges premultiplied values.
public enum BlendMode
{
    Normal, Multiply, Darken, ColorBurn, Screen, Lighten, ColorDodge, Add,
    Overlay, SoftLight, HardLight, Difference, Exclusion, Hue, Saturation, Color, Luminosity
}

public enum LayerKind { Paint, Group, Invert, HueSaturation, Levels }

public readonly record struct Adjustment(float Hue=0, float Saturation=0, float Lightness=0,
    float Black=0, float White=1, float Gamma=1, float OutBlack=0, float OutWhite=1)
{
    public static Adjustment Identity => new(Gamma:1);

    private float Level(float c)
    {
        float t=Math.Clamp((c-Black)/Math.Max(White-Black,.0001f),0,1);
        return OutBlack+(OutWhite-OutBlack)*(Gamma==1?t:MathF.Pow(t,1/Math.Max(.01f,Gamma)));
    }

    public Vector3 Apply(LayerKind kind,Vector3 c)
    {
        if(kind==LayerKind.Invert) return Vector3.One-c;
        if(kind==LayerKind.Levels) return new(Level(c.X),Level(c.Y),Level(c.Z));
        float max=Math.Max(c.X,Math.Max(c.Y,c.Z)), min=Math.Min(c.X,Math.Min(c.Y,c.Z));
        float l=(min+max)/2, d=max-min;
        float h=d==0?0:max==c.X?(c.Y-c.Z)/d:max==c.Y?2+(c.Z-c.X)/d:4+(c.X-c.Y)/d;
        float s=d==0?0:Math.Clamp(d/(1-Math.Abs(2*l-1))*(1+Saturation),0,1);
        l+=Lightness*(Lightness>0?1-l:l);
        float a=s*Math.Min(l,1-l);
        h=(h+Hue/60+12)%6;
        float Channel(float offset)
        {
            float k=(offset+2*h)%12;
            return l-a*Math.Clamp(Math.Min(k-3,9-k),-1,1);
        }
        return new(Channel(0),Channel(8),Channel(4));
    }
}

public static class Blending
{
    public static int MultiplyByte(int a,int b)=>(a*b+127)/255;
    private static float Min(Vector3 v)=>Math.Min(v.X,Math.Min(v.Y,v.Z));
    private static float Max(Vector3 v)=>Math.Max(v.X,Math.Max(v.Y,v.Z));
    private static float Lum(Vector3 v)=>Vector3.Dot(v,new(.3f,.59f,.11f));
    private static Vector3 Saturate(Vector3 c,Vector3 reference)
    {
        float lo=Min(c),span=Max(c)-lo;
        return span==0?Vector3.Zero:(c-new Vector3(lo))*((Max(reference)-Min(reference))/span);
    }
    private static Vector3 SetLum(Vector3 c,float l)
    {
        c+=new Vector3(l-Lum(c));
        float lo=Min(c),hi=Max(c);
        if(lo<0) c=new Vector3(l)+(c-new Vector3(l))*(l/(l-lo));
        if(hi>1) c=new Vector3(l)+(c-new Vector3(l))*((1-l)/(hi-l));
        return c;
    }

    private static float Hard(float b,float s)=>s<=.5f?2*b*s:1-2*(1-b)*(1-s);
    private static float Channel(BlendMode mode,float b,float s)=>mode switch
    {
        BlendMode.Multiply=>b*s,
        BlendMode.Darken=>Math.Min(b,s),
        BlendMode.ColorBurn=>b>=1?1:s<=0?0:1-Math.Min(1,(1-b)/s),
        BlendMode.Screen=>b+s-b*s,
        BlendMode.Lighten=>Math.Max(b,s),
        BlendMode.ColorDodge=>b<=0?0:s>=1?1:Math.Min(1,b/(1-s)),
        BlendMode.Add=>Math.Min(1,b+s),
        BlendMode.Overlay=>Hard(s,b),
        BlendMode.SoftLight=>s<=.5f?b-(1-2*s)*b*(1-b):
            b+(2*s-1)*((b<=.25f?((16*b-12)*b+4)*b:MathF.Sqrt(b))-b),
        BlendMode.HardLight=>Hard(b,s),
        BlendMode.Difference=>Math.Abs(b-s),
        BlendMode.Exclusion=>b+s-2*b*s,
        _=>s
    };

    public static Vector3 Blend(BlendMode mode,Vector3 b,Vector3 s)=>
#if FAULTS
        Faults.Has("bad-multiply") && mode==BlendMode.Multiply?s:
#endif
        mode switch
    {
        BlendMode.Hue=>SetLum(Saturate(s,b),Lum(b)),
        BlendMode.Saturation=>SetLum(Saturate(b,s),Lum(b)),
        BlendMode.Color=>SetLum(s,Lum(b)),
        BlendMode.Luminosity=>SetLum(b,Lum(s)),
        _=>new(Channel(mode,b.X,s.X),Channel(mode,b.Y,s.Y),Channel(mode,b.Z,s.Z))
    };

    internal static Vector4 Read(uint p)=>new Vector4(p&255,(p>>8)&255,(p>>16)&255,p>>24)*(1f/255);
    internal static uint Write(Vector4 p)
    {
        var v=Vector4.Clamp(p,Vector4.Zero,Vector4.One)*255+new Vector4(.5f);
        return (uint)v.X | (uint)v.Y<<8 | (uint)v.Z<<16 | (uint)v.W<<24;
    }
    internal static Vector4 Over(Vector4 b,Vector4 s,float amount,BlendMode mode)
    {
        if(s.W==0 || amount==0) return b;
        s*=amount;
        var result=b*(1-s.W)+s;
        if(mode==BlendMode.Normal || b.W==0 || s.W==0) return result;
        // For Multiply the alpha divisions cancel. The W correction is zero.
        if(mode==BlendMode.Multiply)return result+s*(b-new Vector4(b.W));
        var src=new Vector3(s.X,s.Y,s.Z)/s.W;
        var dst=new Vector3(b.X,b.Y,b.Z)/b.W;
        return result+new Vector4((Blend(mode,dst,src)-src)*(s.W*b.W),0);
    }
}
