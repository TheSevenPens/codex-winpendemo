using System.Numerics;
using System.Runtime.CompilerServices;

namespace Pen.Core;

public sealed partial class Document
{
    private sealed record Node(Layer Layer,Node[] Children);
    private volatile Node[]? plan;
    private RootBackdrop? backdrop;
    private sealed class RootBackdrop(Node[] nodes, int prefix, int count)
    {
        public readonly Node[] Nodes=nodes;
        public readonly int Prefix=prefix;
        public readonly State[]?[] Tiles=new State[count][];
        // Committed screen pixels let sparse pen dabs skip untouched pixels,
        // even within a dirty tile. Never populate from a hover or live stroke.
        public readonly int[]?[] Screen=new int[count][];
    }

    private RootBackdrop Backdrop()
    {
        lock(layers)
        {
            if(backdrop!=null)return backdrop;
            var nodes=Plan;
            int prefix=Array.FindIndex(nodes,n=>n.Layer==Current || Current.Inside(n.Layer));
            return backdrop=new(nodes,prefix>=4?prefix:0,Columns*((Height+Tile-1)/Tile));
        }
    }
    private BlendMode? previewMode;
    private Adjustment? previewSettings;
    public void PreviewBlend(BlendMode? mode)
    {
        if(previewMode==mode)return;
        advanced=true;previewMode=mode;Invalidate(false);
    }
    public void PreviewAdjustment(Adjustment? value)
    {
        if(previewSettings==value)return;
        previewSettings=value;Invalidate(false);
    }

    private Node[] Compile(Layer? parent) => layers.Where(l=>l.Parent==parent)
        .Select(l=>new Node(l,l.Kind==LayerKind.Group?Compile(l):[])).ToArray();
    private Node[] Plan => plan??=Compile(null);

    // A stroke reuses the prefix of each sibling list along its ancestor path.
    // The clipping base travels with the backdrop. Pass-through mask strokes
    // enter before the first child and must replay that entire group.
    private readonly record struct State(Vector4 Pixel,float Base);
    private sealed class CachedTile
    {
        public readonly State[] Entries=new State[Tile*Tile];
        public readonly bool[] Ready=new bool[Tile*Tile];
    }
    private sealed class StrokeCache(int tileCount)
    {
        // A lift can reuse the most recent rendered tile only if the stroke
        // made no further edits to it after that frame.
        public readonly int[]?[] Presented=new int[tileCount][];
        public readonly Dictionary<Node[],int> Prefix=[];
        public readonly System.Collections.Concurrent.ConcurrentDictionary<(Node[],int),CachedTile> Tiles=new();
    }
    private StrokeCache? cache;
    public int CachedTileCount => cache==null?0:cache.Tiles.Count+(backdrop?.Tiles.Count(t=>t!=null)??0);
    public int CachedLayerCount => cache?.Prefix.Values.Sum()??0;
    private void StartComposite()
    {
        var nodes=Plan;
        cache=new(Columns*((Height+Tile-1)/Tile));
#if FAULTS
        if(Faults.Has("no-prefix"))return;
#endif
        while(nodes.Length>0)
        {
            int index=Array.FindIndex(nodes,n=>n.Layer==Current || Current.Inside(n.Layer));
            if(index<0) break;
            if(index>0)cache.Prefix[nodes]=index;
            if(nodes[index].Layer==Current) break;
            nodes=nodes[index].Children;
        }
    }

    // The first stroke can arrive before tiered compilation optimizes the tile loop.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private State Stack(Node[] nodes,State state,int pos,float coverage,float inherited,bool preview,
        int tile=-1,int slot=0,int start=0,int limit=int.MaxValue)
    {
        if(start==0 && tile>=0 && cache!=null && cache.Prefix.TryGetValue(nodes,out int prefix))
        {
            // A tile belongs to one worker during a flush. Publish the array once
            // and fill entries lazily, including partial right and bottom tiles.
            var key=(nodes,tile);
            if(!cache.Tiles.TryGetValue(key,out var entries))
                entries=cache.Tiles.GetOrAdd(key,_=>new CachedTile());
            if(!entries.Ready[slot])
            {
                var initial=Stack(nodes,state,pos,0,inherited,preview,-1,0,0,prefix);
                entries.Entries[slot]=initial;
                entries.Ready[slot]=true;
            }
            state=entries.Entries[slot];
            start=prefix;
        }
        Vector4 dst=state.Pixel;
        float clip=state.Base;
        for(int i=start;i<nodes.Length && i<limit;i++)
        {
            var node=nodes[i];
            var l=node.Layer;
            if(!l.Clipped)clip=0;
            if(!l.Visible || l.Clipped && clip==0)continue;
            bool selected=preview && l==Current;
            float mask=1;
            if(!l.MaskDisabled && l.Mask is {} data)
            {
                byte m=data[pos];
                if(l==target && strokeMask)m=PaintMask(m,coverage);
                mask=m*(1f/255);
            }
            float strength=inherited*mask*(float)(selected?previewOpacity??l.Opacity:l.Opacity);
            #if FAULTS
            if(Faults.Has("no-mask"))strength=inherited*(float)l.Opacity;
            if(Faults.Has("no-clip"))clip=1;
#endif
            if(l.Clipped)strength*=clip;
            if(l.PassThrough)
            {
                dst=Stack(node.Children,new(dst,0),pos,coverage,strength,preview,tile,slot).Pixel;
                continue;
            }
            if(l.IsAdjustment)
            {
                #if FAULTS
                if(Faults.Has("ignore-adjustment"))continue;
#endif
                if(dst.W==0 || strength==0)continue;
                if(l.Kind==LayerKind.Invert)
                {
                    // In premultiplied space the inverse is alpha minus color.
                    var inverse=new Vector4(dst.W)-dst;
                    inverse.W=dst.W;
                    dst=Vector4.Lerp(dst,inverse,strength);
                    continue;
                }
                var settings=selected?previewSettings??l.Settings:l.Settings;
                var straight=new Vector3(dst.X,dst.Y,dst.Z)/dst.W;
                var adjusted=settings.Apply(l.Kind,straight);
                dst=new Vector4(Vector3.Lerp(straight,adjusted,strength)*dst.W,dst.W);
                continue;
            }
            Vector4 src;
            if(l.Kind==LayerKind.Group)
                src=Stack(node.Children,default,pos,coverage,1,preview,tile,slot).Pixel;
            else
            {
                uint p=l.Pixels[pos];
                if(l==target && !strokeMask)p=Paint(p,coverage);
                if(p==0) continue;
                src=Blending.Read(p);
            }
            if(!l.Clipped) clip=src.W*mask;
            dst=Blending.Over(dst,src,strength,selected?previewMode??l.Mode:l.Mode);
        }
        return new(dst,clip);
    }

    private uint CompositeTree(int x,int y,bool paper)
    {
        masks.TryGetValue(y/Tile*Columns+x/Tile,out var values);
        return Blending.Write(Stack(Plan,new(paper?Blending.Read(Paper):default,0),y*Width+x,
            values?[y%Tile*Tile+x%Tile]??0,1,false).Pixel);
    }

    public uint LayerPixel(Layer layer,int index)
    {
        if(layer.Kind==LayerKind.Paint)return layer.Pixels[index];
        if(layer.IsAdjustment)return 0;
        var nodes=Plan;
        while(true)
        {
            var found=Array.Find(nodes,n=>n.Layer==layer || layer.Inside(n.Layer));
            if(found==null)return 0;
            nodes=found.Children;
            if(found.Layer==layer)return Blending.Write(Stack(nodes,default,index,0,1,false).Pixel);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private bool RenderTree(int id,int[] bgra)
    {
        var (x,y,w,h)=Bounds(id);
        var root=Backdrop();
        var nodes=root.Nodes;
        var saved=root.Tiles[id];
        bool build=saved==null && root.Prefix>0;
        if(build) root.Tiles[id]=saved=new State[w*h];
        masks.TryGetValue(id,out var live);
        bool committed=previewMode==null && previewOpacity==null && previewSettings==null;
        var screen=committed?root.Screen[id]:null;
        bool remember=committed && live==null && root.Prefix>0;
        if(remember && screen==null)root.Screen[id]=screen=new int[w*h];
        bool ink=Paper!=uint.MaxValue;
        for(int j=0;j<h;j++)
        for(int i=0;i<w;i++)
        {
            int k=j*Tile+i;
            int slot=j*w+i;
            if(live!=null && live[k]==0 && screen!=null)
            {
                bgra[slot]=screen[slot];
                ink|=screen[slot]!=-1;
                continue;
            }
            int pos=(y+j)*Width+x+i;
            var initial=new State(Paper==uint.MaxValue?Vector4.One:Paper==0?
                new Vector4(((x+i)/12+(y+j)/12)%2==0?.88f:.76f,((x+i)/12+(y+j)/12)%2==0?.88f:.76f,((x+i)/12+(y+j)/12)%2==0?.88f:.76f,1):Blending.Read(Paper),0);
            if(build)saved![j*w+i]=Stack(nodes,initial,pos,0,1,false,limit:root.Prefix);
            if(saved!=null)initial=saved[j*w+i];
            uint p=Blending.Write(Stack(nodes,initial,pos,live?[k]??0,1,true,
                live==null?-1:id,k,root.Prefix).Pixel);
            ink|=p!=uint.MaxValue;
            bgra[slot]=(int)((p&0xff00ff00)|((p&255)<<16)|((p>>16)&255));
            if(remember)screen![slot]=bgra[slot];
        }
        if(committed && live!=null && root.Prefix>0 && cache!=null)
        {
            var rendered=cache.Presented[id]??=new int[w*h];
            Array.Copy(bgra,rendered,w*h);
        }
        return ink;
    }

    public string? MergeDown()
    {
        var upper=Current;
        if(upper.Kind==LayerKind.Group)return "Cannot merge a group.";
        var lower=layers.TakeWhile(l=>l!=upper).LastOrDefault(l=>l.Parent==upper.Parent);
        if(lower==null)return "Nothing below in this group.";
        if(lower.Kind!=LayerKind.Paint)return "The layer below must be a paint layer.";
        if(!lower.IsVisible || !upper.IsVisible)return "Both layers must be visible.";
        if(lower.IsLocked || upper.IsLocked)return "Unlock both layers and their groups first.";
        Cancel();
        int index=layers.IndexOf(upper);
        var pair=new Node[]{new(lower,[]),new(upper,[])};
        // A non-normal mode can see through a translucent lower layer. Bake
        // its visible contribution against the current backdrop, retaining
        // the pair's coverage wherever a normal paint pixel can express it.
        bool dependent=!upper.IsAdjustment;
        var siblings=dependent?Compile(lower.Parent):[];
        int below=Array.FindIndex(siblings,n=>n.Layer==lower);
        var paper=lower.Parent==null?new State(Blending.Read(Paper),0):default;
        var merged=new uint[Width*Height];
        Parallel.For(0,Height,y=>{
            for(int i=y*Width;i<(y+1)*Width;i++)
            {
                if(!dependent)
                {
                    merged[i]=Blending.Write(Stack(pair,default,i,0,1,false).Pixel);
                    continue;
                }
                var background=Stack(siblings,paper,i,0,1,false,limit:below);
                var flat=Stack(pair,new(default,background.Base),i,0,1,false).Pixel;
                var shown=Stack(pair,background,i,0,1,false).Pixel;
                float alpha=MathF.Round(flat.W*255)/255;
                var color=Blending.Read(Blending.Write(shown))-
                    Blending.Read(Blending.Write(background.Pixel*(1-alpha)));
                color.W=alpha;
                merged[i]=Blending.Write(Vector4.Clamp(color,Vector4.Zero,new Vector4(alpha)));
            }
        });
        #if FAULTS
        if(Faults.Has("blank-merge"))Array.Clear(merged);
#endif
        var lowerLines=lower.Strokes;
        InkStroke[]? combined=lowerLines!=null && upper.Strokes!=null && upper.Mode==BlendMode.Normal && upper.Opacity==1 &&
            !upper.Clipped && upper.Mask==null && lower.Mode==BlendMode.Normal && lower.Opacity==1 && lower.Mask==null && !lower.Clipped
            ?[..lowerLines,..upper.Strokes]:null;
        var old=lower.Pixels;
        var mask=lower.Mask;
        var mode=lower.Mode;
        var strength=lower.Opacity;
        bool disabled=lower.MaskDisabled, clipped=lower.Clipped;
        Change(()=>{
            layers.Insert(index,upper);Current=upper;lower.Strokes=lowerLines;lower.Pixels=old;lower.Mask=mask;
            lower.Clipped=clipped;lower.Mode=mode;lower.Opacity=strength;lower.MaskDisabled=disabled;lower.Version++;
        },()=>{
            layers.Remove(upper);Current=lower;maskTarget=null;lower.Strokes=combined;lower.Pixels=merged;lower.Mask=null;
            if(dependent)lower.Clipped=false;
            lower.Mode=BlendMode.Normal;lower.Opacity=1;lower.MaskDisabled=false;lower.Version++;
        },upper.Cost+lower.Cost);
        return (lowerLines!=null || upper.Vector) && combined==null?"Merged as pixels. Undo to restore vector data.":null;
    }
}
