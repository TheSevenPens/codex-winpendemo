using System.Numerics;

namespace Pen.Core;

public enum Tip { Round, Chisel, Bristle, TexturedRound }

public sealed partial class Document
{
    // Reproducible grayscale tip images in tip-local coordinates.
    private static readonly byte[][] tips=Enum.GetValues<Tip>().Select(kind=>
        Enumerable.Range(0,128*128).Select(i=>{
            double x=(i%128-63.5)/64,y=(i/128-63.5)/64;
            double r=x*x+y*y;
            return (byte)(kind switch {
                Tip.Chisel when Math.Abs(y)<.28 && Math.Abs(x+.22*y)<.91=>255,
                Tip.Bristle when r<.93 && (i/128)%7<4=>y<0?255:112,
                Tip.TexturedRound when r<1=>64+191*((uint)(i*2654435761u)>>16)/65535d,
                _=>0 });
        }).ToArray()).ToArray();

    private static double Shape(Tip tip,double u,double v,bool mirror)
    {
        int x=(int)Math.Floor(u*64+64),y=(int)Math.Floor((mirror?-v:v)*64+64);
        return (uint)x>=128 || (uint)y>=128?0:tips[(int)tip][y*128+x]/255d;
    }

    private sealed class Pickup(int side)
    {
        public readonly int Side=side;
        public readonly Vector4[] Colors=new Vector4[side*side];
        public readonly bool[] Valid=new bool[side*side];
        public void CopyTo(Pickup destination)
        {
            int offset=(destination.Side-Side)/2;
            for(int row=0;row<Side;row++)
            {
                int index=(row+offset)*destination.Side+offset;
                Array.Copy(Colors,row*Side,destination.Colors,index,Side);
                Array.Copy(Valid,row*Side,destination.Valid,index,Side);
            }
        }
    }
    private sealed record Checkpoint(int Index,double Distance,Dictionary<int,Pickup> Paint)
    {
        public Dictionary<int,uint[]> Tiles {get;}=new();
    }
    private readonly List<Checkpoint> checkpoints=[];
    private Dictionary<int,Pickup> carried=[];
    private Dictionary<int,uint[]>? original;

    // Limit the end-taper replay to the last string of dabs, including pickup state.
    public void SavePickup(int index,double distance,double taper)
    {
        if(checkpoints.Count>0 && distance-checkpoints[^1].Distance<180)return;
        Dictionary<int,Pickup> snapshot=[];
        while(checkpoints.Count>1 && checkpoints[1].Distance<distance-taper-40)
        {
            snapshot=checkpoints[0].Paint;
            checkpoints.RemoveAt(0);
        }
        foreach(var (id,patch) in carried)
        {
            if(!snapshot.TryGetValue(id,out var saved) || saved.Side!=patch.Side)
                snapshot[id]=saved=new(patch.Side);
            patch.CopyTo(saved);
        }
        checkpoints.Add(new(index,distance,snapshot));
    }

    public int RestorePickup(int start)
    {
        int first=checkpoints.FindLastIndex(c=>c.Index<=start);
        if(first<0 || target==null)return 0;
        var restored=new HashSet<int>();
        for(int i=checkpoints.Count-1;i>=first;i--)
        {
            SwapPaint(target,strokeMask,checkpoints[i].Tiles);
            restored.UnionWith(checkpoints[i].Tiles.Keys);
        }
        RedrawnTiles=restored.Count;
        var state=checkpoints[first];
        carried=state.Paint;
        checkpoints.Clear();
        return state.Index;
    }

    private void SaveTile(Dictionary<int,uint[]> tiles,int id)
    {
        if(tiles.ContainsKey(id))return;
        var (x,y,w,h)=Bounds(id);
        var data=tiles[id]=new uint[w*h];
        for(int j=0;j<h;j++)
        {
            int pos=(y+j)*Width+x;
            if(strokeMask)for(int i=0;i<w;i++)data[j*w+i]=target!.Mask![pos+i];
            else Array.Copy(target!.Pixels,pos,data,j*w,w);
        }
    }

    private void SwapPaint(Layer layer,bool mask,Dictionary<int,uint[]> tiles)
    {
        foreach(var (id,data) in tiles)
        {
            var (x,y,w,h)=Bounds(id);
            Dirty.Add(id);
            for(int j=0;j<h;j++)
            for(int i=0;i<w;i++)
            {
                int p=(y+j)*Width+x+i,k=j*w+i;
                if(mask)(data[k],layer.Mask![p])=(layer.Mask[p],(byte)data[k]);
                else (data[k],layer.Pixels[p])=(layer.Pixels[p],data[k]);
            }
        }
    }

    private void CommitMoving(Layer layer,Dictionary<int,uint[]> tiles)
    {
        bool mask=strokeMask;
        void Swap()
        {
            SwapPaint(layer,mask,tiles);
            layer.Version++;
            Current=layer;
            maskTarget=mask?layer:null;
        }
        layer.Version++;
        Record(new(Swap,Swap,tiles.Sum(t=>t.Value.LongLength*4+64)));
        Release();
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    public void Smear(int copy,double x,double y,double diameter,double strength,double keep,
        double tint,bool visible,Tip tip=Tip.Round,double angle=0,bool mirror=false,
        double grain=0,double scale=1,double hardness=1,double maxSize=0)
    {
        if(target is not {} l || diameter<=0 || strength<=0 || opacity<=0)return;
        int side=2*(int)Math.Ceiling(Math.Min(300,Math.Max(diameter,maxSize))/2+.5)+2;
        if(!carried.TryGetValue(copy,out var pickup) || pickup.Side<side)
        {
            var larger=new Pickup(side);
            pickup?.CopyTo(larger);
            carried[copy]=pickup=larger;
        }
        side=pickup.Side;
        var (sin,cos)=Math.SinCos(angle);
        int cx=(int)Math.Floor(x),cy=(int)Math.Floor(y);
        double r=Math.Min(150,diameter/2),outer=r+.5;
        int pad=(int)Math.Ceiling(outer);
        int x0=Math.Max(0,cx-pad),x1=Math.Min(Width,cx+pad+1);
        int y0=Math.Max(0,cy-pad),y1=Math.Min(Height,cy+pad+1);
        var pigment=Blending.Read(color|0xff000000);
        if(strokeMask)pigment=new Vector4(shade/255);
        int prior=-1;
        for(int j=y0;j<y1;j++)
        for(int i=x0;i<x1;i++)
        {
            double dx=i+.5-x,dy=j+.5-y,d2=dx*dx+dy*dy;
            if(d2>=outer*outer)continue;
            double weight=hardness==1?(r>=.5 && d2<=(r-.5)*(r-.5)?1:Math.Min(1,outer-Math.Sqrt(d2))):
                Math.Clamp((r-Math.Sqrt(d2))/Math.Max(.001,r*(1-hardness)),0,1);
            if(tip!=Tip.Round)weight*=Shape(tip,(cos*dx+sin*dy)/r,(cos*dy-sin*dx)/r,mirror);
            if(grain>0)weight*=1-grain*grainMap[(((int)(j/scale)&255)<<8)|((int)(i/scale)&255)];
            if(weight<=0)continue;
            int k=(j-cy+side/2)*side+i-cx+side/2,p=j*Width+i;
            uint pixel=strokeMask?l.Mask![p]*0x01010101u:l.Pixels[p];
            var old=Blending.Read(pixel);
#if FAULTS
            if(Faults.Has("local-pickup"))visible=false;
#endif
            var fresh=visible?Blending.Read(Composite(i,j)):old;
            if(visible && strokeMask)fresh=new Vector4((Math.Max(fresh.X,Math.Max(fresh.Y,fresh.Z))+Math.Min(fresh.X,Math.Min(fresh.Y,fresh.Z)))/2);
            bool loaded=pickup.Valid[k];
            var paint=loaded?pickup.Colors[k]:fresh;
#if FAULTS
            if(Faults.Has("endless-carry"))keep=1;
            if(Faults.Has("no-tint"))tint=0;
#endif
            if(loaded && tint==0 && !visible && paint==old)continue;
            var next=Vector4.Lerp(fresh,paint,(float)keep);
            if(tint>0)next=Vector4.Lerp(next,pigment,(float)tint);
            pickup.Colors[k]=next;
            pickup.Valid[k]=true;
            if(!loaded)continue;
            if(Selection!=null)weight*=Selection[p]/255d;
            var result=Vector4.Lerp(old,paint,(float)(strength*weight*opacity));
            if(!strokeMask && l.AlphaLock)
            {
                if(result.W==0 || old.W==0)continue;
                result*=old.W/result.W;
            }
            var bytes=Vector4.Round(Vector4.Clamp(result,Vector4.Zero,Vector4.One)*255);
            uint value=(uint)bytes.X | (uint)bytes.Y<<8 | (uint)bytes.Z<<16 | (uint)bytes.W<<24;
            if(pixel==value)continue;
            int id=j/Tile*Columns+i/Tile;
            if(prior!=id)
            {
                if(touched.Add(id))SaveTile(original??=[],id);
                if(checkpoints.Count>0)SaveTile(checkpoints[^1].Tiles,id);
                Dirty.Add(id);
                prior=id;
            }
            if(strokeMask)l.Mask![p]=(byte)value;
            else l.Pixels[p]=value;
        }
    }
}
