using System.Numerics;

namespace Pen.Core;

public enum SelectionMode { New, Add, Subtract, Intersect }
public enum SelectionShape { Rectangle, Ellipse, Lasso, Polygon, Wand }

public sealed partial class Document
{
    public byte[]? Selection {get;private set;}
    private byte[]? previousSelection;
    public sealed record Clip(int Width,int Height,uint[] Data);
    public Clip? Clipboard {get;set;}

    public void SelectNone()
    {
        Cancel();
        if(Selection!=null)previousSelection=Selection;
        Selection=null;
    }
    public void Reselect(){if(previousSelection!=null)ReplaceSelection(previousSelection);}
    public void SelectAll()
    {
        var data=new byte[Width*Height];Array.Fill(data,(byte)255);ReplaceSelection(data);
    }
    public void InvertSelection()
    {
        if(Selection is not {} current){SelectAll();return;}
        var data=new byte[current.Length];
        for(int i=0;i<data.Length;i++)data[i]=(byte)(255-current[i]);
        ReplaceSelection(data);
    }

    public void ReplaceSelection(byte[] data,SelectionMode mode=SelectionMode.New,int feather=0)
    {
        if(data.Length!=Width*Height)throw new ArgumentException("Selection dimensions differ.");
        Cancel();
        if(feather>0)data=Blur(data,feather);
        if(mode!=SelectionMode.New && Selection is {} old)
        {
            var result=new byte[data.Length];
            for(int i=0;i<result.Length;i++)result[i]=mode switch {
                SelectionMode.Add=>Math.Max(old[i],data[i]),
                SelectionMode.Subtract=>Math.Min(old[i],(byte)(255-data[i])),
                _=>Math.Min(old[i],data[i])};
            data=result;
        }
        Selection=data;
    }

    // Scan subpixel rows, accumulating signed winding between sorted crossings.
    public byte[] ShapeMask(SelectionShape shape,IReadOnlyList<(double X,double Y)> points,bool smooth=true)
    {
        var mask=new byte[Width*Height];
        if(points.Count<2)return mask;
        int samples=smooth?4:1;
        double left=points.Min(p=>p.X),right=points.Max(p=>p.X);
        double top=points.Min(p=>p.Y),bottom=points.Max(p=>p.Y);
        int y0=Math.Clamp((int)Math.Floor(top),0,Height),y1=Math.Clamp((int)Math.Ceiling(bottom),0,Height);
        if(y0>=y1 || left==right || top==bottom)return mask;
        Parallel.For(y0,y1,iy=>{
            var edges=new List<(double X,int Sign)>();
            void Span(double a,double b)
            {
                int lo=Math.Clamp((int)Math.Ceiling(a*samples-.5),0,Width*samples);
                int hi=Math.Clamp((int)Math.Ceiling(b*samples-.5),0,Width*samples);
                for(int x=lo;x<hi;)
                {
                    int end=Math.Min(hi,(x/samples+1)*samples);
                    mask[iy*Width+x/samples]+=(byte)(end-x);x=end;
                }
            }
            for(int j=0;j<samples;j++)
            {
                double y=iy+(j+.5)/samples;
                if(y<top || y>=bottom)continue;
                if(shape==SelectionShape.Rectangle){Span(left,right);continue;}
                if(shape==SelectionShape.Ellipse)
                {
                    double dy=2*(y-top)/(bottom-top)-1,mid=(left+right)/2;
                    double dx=(right-left)/2*Math.Sqrt(Math.Max(0,1-dy*dy));
                    Span(mid-dx,mid+dx);continue;
                }
                edges.Clear();
                var a=points[^1];
                foreach(var b in points)
                {
                    if((a.Y>y)!=(b.Y>y))
                        edges.Add((a.X+(y-a.Y)*(b.X-a.X)/(b.Y-a.Y),b.Y>a.Y?1:-1));
                    a=b;
                }
                edges.Sort();
                int winding=0;double start=0;
                foreach(var edge in edges)
                {
                    if(winding==0)start=edge.X;
                    winding+=edge.Sign;
#if FAULTS
                    if(Faults.Has("even-odd"))winding&=1;
#endif
                    if(winding==0)Span(start,edge.X);
                }
            }
            for(int k=iy*Width;k<(iy+1)*Width;k++)mask[k]=(byte)((mask[k]*255+samples*samples/2)/(samples*samples));
        });
        return mask;
    }

    public void GrowSelection(int radius)
    {
        if(Selection!=null)ReplaceSelection(Spread(Selection,Math.Abs(radius),radius<0,false));
    }
    public void FeatherSelection(int radius)
    {
        if(Selection!=null)ReplaceSelection(Blur(Selection,radius));
    }

    private byte[] Blur(byte[] data,int radius)
    {
        if(radius<=0)return data;
        var src=data.ToArray();var dst=new byte[data.Length];
        int r=Math.Max(1,(radius+1)/2);
        for(int pass=0;pass<6;pass++)
        {
            int w=pass%2==0?Width:Height,h=pass%2==0?Height:Width;
            Parallel.For(0,h,y=>{
                int sum=0;
                for(int i=-r;i<w;i++)
                {
                    if(i+r<w)sum+=src[y*w+i+r];
                    if(i-r-1>=0)sum-=src[y*w+i-r-1];
                    if(i>=0)dst[i*h+y]=(byte)((sum+r)/(2*r+1));
                }
            });
            (src,dst)=(dst,src);
        }
        return src;
    }

    private byte[] Spread(byte[] src,int radius,bool shrink,bool square)
    {
        if(radius==0)return src;
        var result=new byte[src.Length];
        // Only a band around a boundary needs the exact circular search.
        var candidate=radius>=3?BoxExtrema(src,radius,shrink):null;
        Parallel.For(0,Height,y=>{
            for(int x=0;x<Width;x++)
            {
                int p=y*Width+x;
                byte value=src[p],stop=shrink?(byte)0:(byte)255;
                if(candidate!=null && candidate[p]==value && (!shrink ||
                    x>=radius && x+radius<Width && y>=radius && y+radius<Height))
                {
                    result[p]=value;continue;
                }
                for(int dy=-radius;dy<=radius && value!=stop;dy++)
                {
                    int half=square?radius:(int)Math.Sqrt(radius*radius-dy*dy);
                    if((uint)(y+dy)>=Height)
                    {
                        if(shrink && !square)value=0;
                        continue;
                    }
                    if(shrink && !square && (x<half || x+half>=Width)){value=0;break;}
                    int start=(y+dy)*Width+Math.Max(0,x-half),end=(y+dy)*Width+Math.Min(Width-1,x+half);
                    for(int k=start;k<=end && value!=stop;k++)
                        value=shrink?Math.Min(value,src[k]):Math.Max(value,src[k]);
                }
                result[p]=value;
            }
        });
        return result;
    }

    private uint ReadTarget(int i)=>PaintingMask?Current.Mask![i]*0x01010101u:Current.Pixels[i];
    public bool CanEditPixels=>Editable(Current) && (PaintingMask || Current.Kind==LayerKind.Paint);
    public bool CopySelection(bool cut=false)
    {
        if(!PaintingMask && Current.Kind!=LayerKind.Paint)return false;
        if(cut && (!CanEditPixels || !PaintingMask && Current.AlphaLock))return false;
        var clipboard=new uint[Width*Height];
        Clipboard=new(Width,Height,clipboard);
        for(int i=0;i<clipboard.Length;i++)
        {
            uint pixel=ReadTarget(i);
            if(PaintingMask)pixel|=0xff000000;
            clipboard[i]=Selection==null?pixel:Blending.Write(Blending.Read(pixel)*(Selection[i]/255f));
        }
        return !cut || Clear();
    }
    public bool Paste()
    {
        if(Clipboard is not {} c)return false;
        var layer=new Layer("Pasted",Width*Height);
        for(int y=0;y<Math.Min(Height,c.Height);y++)
            Array.Copy(c.Data,y*c.Width,layer.Pixels,y*Width,Math.Min(Width,c.Width));
        SelectNone();Add(layer);
        return true;
    }

    private bool ApplyColor(byte[]? region,uint rgb,bool clear)
    {
        if(!CanEditPixels)return false;
        var l=Current;
        bool mask=PaintingMask;
        var original=l.Pixels;var old=l.Mask;
        var next=mask?original:new uint[original.Length];
        var nextMask=mask?new byte[Width*Height]:old;
        var selection=Selection;
        var color=Blending.Read(rgb|0xff000000);
        float light=clear?255:127.5f*(Math.Max(color.X,Math.Max(color.Y,color.Z))+Math.Min(color.X,Math.Min(color.Y,color.Z)));
        if(clear)color=Vector4.Zero;
        Parallel.For(0,Height,y=>{
            for(int i=y*Width;i<(y+1)*Width;i++)
            {
                float amount=(region?[i]??255)*(selection?[i]??255)/65025f;
                if(mask)nextMask![i]=(byte)(old![i]+(light-old[i])*amount+.5f);
                else if(amount==0)next[i]=original[i];
                else
                {
                    var p=Blending.Read(original[i]);
                    next[i]=Blending.Write(Vector4.Lerp(p,l.AlphaLock?color*p.W:color,amount));
                }
            }
        });
        void Set(uint[] pixels,byte[]? values)
        {
            Current=l;maskTarget=mask?l:null;l.Pixels=pixels;l.Mask=values;l.Version++;
        }
        Change(()=>Set(original,old),()=>Set(next,nextMask),Width*(long)Height*(mask?1:4));
        return true;
    }
}
