using System.Numerics;

namespace Pen.Core;

public enum Sampling { Auto, Nearest, Bilinear, Bicubic }
public readonly record struct Box(int Left,int Top,int Right,int Bottom)
{
    public double X=>(Left+Right)*.5;
    public double Y=>(Top+Bottom)*.5;
}
public readonly record struct PixelTransform(double X=0,double Y=0,double ScaleX=1,double ScaleY=1,
    double Angle=0,bool FlipX=false,bool FlipY=false,Sampling Filter=Sampling.Auto)
{
    public PixelTransform():this(ScaleX:1){}
    public static PixelTransform Identity=>new(ScaleX:1);
    public Sampling Method=>Filter!=Sampling.Auto?Filter:
        ScaleX==1 && ScaleY==1 && X==Math.Round(X) && Y==Math.Round(Y) && Angle%90==0?
            Sampling.Nearest:Sampling.Bilinear;
    public Mapping Matrix(Box box)
    {
        var (s,c)=Math.SinCos(Angle*Math.PI/180);
        if(Angle%90==0){s=Math.Round(s);c=Math.Round(c);}
        double a=c*ScaleX,b=s*ScaleX,d=c*ScaleY,e=-s*ScaleY;
        double x=Math.Round(box.X),y=Math.Round(box.Y);
        double tx=x+X-a*x-e*y,ty=y+Y-b*x-d*y;
        // Reflect about the exact box centre before rotating about a pixel corner.
        if(FlipX){tx+=2*box.X*a;ty+=2*box.X*b;a=-a;b=-b;}
        if(FlipY){tx+=2*box.Y*e;ty+=2*box.Y*d;e=-e;d=-d;}
        return new(a,b,e,d,tx,ty);
    }
}
public readonly record struct Mapping(double A,double B,double C,double D,double X,double Y)
{
    public (double X,double Y) Map(double x,double y)=>(A*x+C*y+X,B*x+D*y+Y);
    public Mapping Inverse()
    {
        double k=A*D-B*C;
        if(!double.IsFinite(k)||k==0)throw new ArgumentOutOfRangeException(nameof(k));
        return new(D/k,-B/k,-C/k,A/k,(C*Y-D*X)/k,(B*X-A*Y)/k);
    }
}

public sealed partial class Document
{
    public Floating? Lift()
    {
        Cancel();
        if(!PaintingMask && !CanMoveLines || !CanEditPixels || !PaintingMask && Current.AlphaLock)return null;
        int left=Width,top=Height,right=0,bottom=0;
        for(int y=0;y<Height;y++)
        for(int x=0;x<Width;x++)
        {
            int p=y*Width+x;
            if(Selection!=null?Selection[p]==0:!PaintingMask && Current.Pixels[p]==0)continue;
            left=Math.Min(left,x);top=Math.Min(top,y);right=Math.Max(right,x+1);bottom=y+1;
        }
        return left>=right?null:new Floating(this,new(left,top,right,bottom));
    }

    public sealed class Floating
    {
        private readonly Document doc;
        private readonly Layer layer;
        private readonly int revision;
        private readonly bool mask;
        private readonly byte[]? selection;
        public Box Bounds {get;}
        public uint[] Pixels {get;}
        private readonly uint[] hole;
        private readonly int w,h;
        public bool Valid=>doc.Current==layer && doc.PaintingMask==mask && doc.Selection==selection && doc.Revision==revision;
        internal Floating(Document d,Box bounds)
        {
            Bounds=bounds;doc=d;layer=d.Current;mask=d.PaintingMask;selection=d.Selection;
            w=d.Width;h=d.Height;revision=d.Revision;
            Pixels=new uint[w*h];hole=new uint[w*h];
            Parallel.For(0,h,y=>{
                for(int i=y*w;i<(y+1)*w;i++)
                {
                    uint pixel=d.ReadTarget(i);
                    float a=(selection?[i]??255)/255f;
                    Pixels[i]=a==1?pixel:Blending.Write(Blending.Read(pixel)*a);
                    hole[i]=pixel-Pixels[i];
                }
            });
        }

        public bool Outside(PixelTransform transform)
        {
            var m=transform.Matrix(Bounds);
            foreach(int x in new[]{Bounds.Left,Bounds.Right})
            foreach(int y in new[]{Bounds.Top,Bounds.Bottom})
            {
                var q=m.Map(x,y);
                if(q.X<0 || q.Y<0 || q.X>w || q.Y>h)return true;
            }
            return false;
        }

        public double ClippedFraction(PixelTransform transform)
        {
            if(!Outside(transform))return 0;
            var m=transform.Matrix(Bounds);
            long total=0,clipped=0;
            Parallel.For(Bounds.Top,Bounds.Bottom,y=>{
                long count=0,lost=0;
                for(int x=Bounds.Left;x<Bounds.Right;x++)
                {
                    int p=y*w+x;
                    int weight=selection?[p]??(mask?255:(int)(Pixels[p]>>24));
                    if(weight==0)continue;
                    count+=weight;
                    var q=m.Map(x+.5,y+.5);
                    if(q.X<0 || q.Y<0 || q.X>=w || q.Y>=h)lost+=weight;
                }
                Interlocked.Add(ref total,count);Interlocked.Add(ref clipped,lost);
            });
            return total==0?0:(double)clipped/total;
        }

        private static float Cubic(float x)
        {
            x=Math.Abs(x);
            return x<=1?1+x*x*(1.5f*x-2.5f):x<2?2+x*(-4+x*(2.5f-.5f*x)):0;
        }

        public (uint[] Pixels,byte[]? Selection) Render(PixelTransform transform)
        {
#if FAULTS
            if(Faults.Has("ignore-turn"))transform=transform with {Angle=0};
            if(Faults.Has("ignore-flip"))transform=transform with {FlipX=false,FlipY=false};
#endif
            var inv=transform.Matrix(Bounds).Inverse();
            var method=transform.Method;
            var output=hole.ToArray();
            byte[]? moved=selection==null?null:new byte[w*h];
            Parallel.For(0,h,y=>{
                for(int x=0;x<w;x++)
                {
                    var q=inv.Map(x+.5,y+.5);
                    if(q.X<Bounds.Left-2 || q.X>Bounds.Right+2 || q.Y<Bounds.Top-2 || q.Y>Bounds.Bottom+2)continue;
                    int p=y*w+x;
                    int sx=(int)Math.Floor(q.X-.5),sy=(int)Math.Floor(q.Y-.5);
                    float fx=(float)(q.X-.5-sx),fy=(float)(q.Y-.5-sy);
                    var src=Vector4.Zero;float selected=0;
                    if(method==Sampling.Nearest || fx==0 && fy==0)
                    {
                        int u=(int)Math.Floor(q.X),v=(int)Math.Floor(q.Y);
                        if((uint)u>=w || (uint)v>=h)continue;
                        int index=v*w+u;
                        src=Blending.Read(Pixels[index]);selected=selection?[index]??255;
                        if(index==p)
                        {
                            output[p]=Pixels[p]+hole[p];
                            if(moved!=null)moved[p]=(byte)selected;
                            continue;
                        }
                    }
                    else
                    {
                        int pad=method==Sampling.Bicubic?1:0;
                        for(int j=-pad;j<=1+pad;j++)
                        for(int i=-pad;i<=1+pad;i++)
                        {
                            if((uint)(sx+i)>=w || (uint)(sy+j)>=h)continue;
                            float weight=pad==0?(i==0?1-fx:fx)*(j==0?1-fy:fy):Cubic(i-fx)*Cubic(j-fy);
                            int k=(sy+j)*w+sx+i;
                            src+=Blending.Read(Pixels[k])*weight;
                            selected+=(selection?[k]??255)*weight;
                        }
                        src=Vector4.Clamp(src,Vector4.Zero,new Vector4(Math.Clamp(src.W,0,1)));
                    }
                    selected=Math.Clamp(selected,0,255);
                    if(moved!=null)moved[p]=(byte)(selected+.5f);
                    var dst=Blending.Read(hole[p]);
                    output[p]=Blending.Write(src+dst*(1-(mask?selected/255:src.W)));
                }
            });
#if FAULTS
            if(Faults.Has("static-selection"))moved=selection;
#endif
            return(output,moved);
        }

        // The UI renders the cutout or exact preview synchronously and restores
        // the backing layer before returning to the input loop.
        public void Preview(PixelTransform? transform,Action flush)
        {
            if(!Valid)return;
            var pixels=transform==null?hole:Render(transform.Value).Pixels;
            var before=layer.Pixels;var oldMask=layer.Mask;
            try
            {
                if(mask)layer.Mask=Array.ConvertAll(pixels,c=>(byte)c);
                else layer.Pixels=pixels;
                doc.Invalidate();flush();
            }
            finally
            {
                layer.Pixels=before;layer.Mask=oldMask;doc.backdrop=null;
            }
        }

        public void Cancel(){doc.Invalidate();}

        public bool Apply(PixelTransform transform)
        {
            if(!Valid)return false;
            var (pixels,moved)=Render(transform);
            if(!mask && layer.Vector){doc.MoveLines(transform.Matrix(Bounds),moved);return true;}
            // Capture only the edit. Retaining the floating object would pin
            // two more full-size buffers for the lifetime of this undo entry.
            var owner=doc;var edited=layer;var oldRegion=selection;bool onMask=mask;
            var before=layer.Pixels;var oldMask=layer.Mask;
            var after=mask?before:pixels;
            var nextMask=mask?Array.ConvertAll(pixels,c=>(byte)c):oldMask;
            void Set(uint[] paint,byte[]? values,byte[]? region)
            {
                edited.Pixels=paint;edited.Mask=values;edited.Version++;
                owner.Current=edited;owner.maskTarget=onMask?edited:null;owner.Selection=region;
            }
            doc.Change(()=>Set(before,oldMask,oldRegion),()=>Set(after,nextMask,moved),
                (long)w*h*((mask?1:4)+(selection!=null?1:0)));
            return true;
        }
    }
}
