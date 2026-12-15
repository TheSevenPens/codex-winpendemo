namespace Pen.Core;

public sealed partial class Layer(string name, int length)
{
    public int Version { get; internal set; }
    public string Name { get; internal set; } = name;
    public uint[] Pixels { get; internal set; } = new uint[length];
    public double Opacity { get; internal set; } = 1;
    public bool Visible { get; internal set; } = true;
    public bool Locked { get; internal set; }
    public bool AlphaLock { get; internal set; }
}

public sealed partial class Document
{
    public const int Tile=64;
    public int Width { get; }
    public int Height { get; }
    public int Columns => (Width+Tile-1)/Tile;
    public long Budget { get; }
    public long Bytes { get; private set; }
    public int Dropped { get; private set; }
    public int Count => past.Count;
    public int RedoCount => future.Count;
    public int Revision { get; private set; }
    private readonly List<Layer> layers=[];
    public IReadOnlyList<Layer> Layers => layers;
    public Layer Current { get; private set; }
    public HashSet<int> Dirty { get; }=[];

    private readonly HashSet<int> touched=[];
    private readonly Stack<float[]> spare=[];
    private readonly Dictionary<int,float[]> masks=[];
    private Layer? target;
    private uint color;
    private bool erase;
    private float opacity;
    public bool Active => target!=null;
    private int serial=3;

    public Document(int width=4000,int height=3000,long budget=512L*1024*1024,int initialLayers=3,uint paper=uint.MaxValue)
    {
        if(width is <1 or >16384 || height is <1 or >16384 || initialLayers<1)throw new ArgumentOutOfRangeException();
        Width=width;Height=height;Budget=budget;Paper=paper;advanced=paper!=uint.MaxValue;
        for(int i=1;i<=initialLayers;i++) layers.Add(new($"Layer {i}",checked(width*height)));
        Current=layers[Math.Min(1,initialLayers-1)];

    }

    public (int X,int Y,int W,int H) Bounds(int id)
    {
        int x=id%Columns*Tile,y=id/Columns*Tile;
        return (x,y,Math.Min(Tile,Width-x),Math.Min(Tile,Height-y));
    }

    private void Invalidate(bool structural=true)
    {
        if(structural)
        {
            plan=null;
            backdrop=null;
        }
        for(int i=0;i<Columns*((Height+Tile-1)/Tile);i++) Dirty.Add(i);
    }

    public uint Paper {get;}
    public long StateId {get;private set;}
    private static long sequence;
    private sealed record Edit(Action Undo,Action Redo,long Cost,long Before=0,long After=0);
    public long Memory=>Bytes+layers.Sum(l=>4L*l.Pixels.Length+(l.Mask?.Length??0)+(l.Strokes?.Sum(s=>s.Cost)??0));
    public void RefreshAll()=>Invalidate();
    public void ReleaseDisplay(){cache=null;backdrop=null;spare.Clear();}
    public long Oldest=>past.First?.Value.After??long.MaxValue;
    public void Trim()
    {
        if(past.First is not {} first)return;
        Bytes-=first.Value.Cost;past.RemoveFirst();Dropped++;
    }
    private readonly LinkedList<Edit> past=[];
    private readonly Stack<Edit> future=[];

    private void Record(Edit edit)
    {
        while(future.TryPop(out var discarded)) Bytes-=discarded.Cost;
        edit=edit with {Before=StateId,After=Interlocked.Increment(ref sequence)};
        StateId=edit.After;
        past.AddLast(edit);
        Bytes+=edit.Cost;
        Revision++;
        while(Bytes>Budget && past.First!=null)
        {
            Bytes-=past.First.Value.Cost;
            past.RemoveFirst();
            Dropped++;
        }
    }

    public void Undo()
    {
        Cancel();
        if(past.Last is not { } last) return;
#if FAULTS
        if(Faults.Has("lost-undo")) { return; }
#endif
        backdrop=null;
        last.Value.Undo();
        StateId=last.Value.Before;
#if FAULTS
        if(Faults.Has("wrong-branch"))StateId=last.Value.After;
#endif
        future.Push(last.Value);
        past.RemoveLast();
        Revision++;
    }

    public void Redo()
    {
        Cancel();
        if(!future.TryPeek(out var edit)) return;
        backdrop=null;
        edit.Redo();
        StateId=edit.After;
        past.AddLast(future.Pop());
        Revision++;
    }

    public void Select(Layer layer)
    {
        if(layers.Contains(layer)) { Cancel();if(Current!=layer)backdrop=null;Current=layer;maskTarget=null; }
    }

    private void Change(Action undo,Action redo,long bytes=128)
    {
        Cancel();
        void Apply(Action action) { action();Invalidate(); }
#if FAULTS
        if(Faults.Has("free-delete")) { bytes=0; }
#endif
        Apply(redo);
#if FAULTS
        if(Faults.Has("no-property-history")) { return; }
#endif
        Record(new(()=>Apply(undo),()=>Apply(redo),bytes));
    }

    public void Add(Layer? layer=null)
    {
        var old=Current;
        int index=layers.IndexOf(old)+1;
        var next=layer??new Layer($"Layer {++serial}",Width*Height);
        next.Parent=old.Parent;
        Change(()=>{ layers.Remove(next);Current=old; },
            ()=>{layers.Insert(index,next);Current=next;},next.Pixels.LongLength*4);
    }

    public void Duplicate()
    {
        if(advanced) { DuplicateTree();return; }
        var copy=new Layer(Current.Name+" copy",Width*Height) { Visible=Current.Visible,
            Opacity=Current.Opacity,Locked=Current.Locked,AlphaLock=Current.AlphaLock };
        Current.Pixels.CopyTo(copy.Pixels,0);
        Add(copy);
    }

    public void Move(Layer layer,int index)
    {
        if(advanced && index>=0 && index<layers.Count) { MoveTree(layer,layers[index]);return; }
        int old=layers.IndexOf(layer);
        if(old<0 || index<0 || index>=layers.Count || index==old) return;
        var selected=Current;
        void Place(int n,Layer selection)
        {
            layers.Remove(layer);
            layers.Insert(n,layer);
            Current=selection;
        }
        Change(()=>Place(old,selected),()=>Place(index,layer));
    }

    public void Rename(Layer layer,string name)
    {
        if(string.IsNullOrWhiteSpace(name) || layer.Name==name) return;
        var old=layer.Name;
        Change(()=>layer.Name=old,()=>layer.Name=name);
    }

    public void Lock(Layer layer,bool alpha=false)
    {
        if(layer.Unknown!=null)return;
        bool old=alpha?layer.AlphaLock:layer.Locked;
        void Set(bool value) { if(alpha) layer.AlphaLock=value; else layer.Locked=value; }
        Change(()=>Set(old),()=>Set(!old));
    }

    public bool Clear()
    {
        var layer=Current;
        if(!Editable(layer) || layer.Unknown!=null) return false;
        if(layer.Vector && !PaintingMask)
        {
            if(!CanMoveLines)return false;
            ReplaceLines(layer.Strokes!.Where(l=>Relation(l)==0).ToArray());return true;
        }
        if(Selection!=null && (PaintingMask || !layer.AlphaLock))return ApplyColor(null,0,true);
        if(PaintingMask) { ClearMask(layer);return true; }
        if(layer.Kind!=LayerKind.Paint || layer.AlphaLock) return false;
        var old=layer.Pixels.ToArray();
        Change(()=>{old.CopyTo(layer.Pixels,0);layer.Version++;},()=>{Array.Clear(layer.Pixels);layer.Version++;},old.LongLength*4);
        return true;
    }

    public void Delete()
    {
        if(advanced) { DeleteTree();return; }
        if(layers.Count==1) return;
        var old=Current;
        int index=layers.IndexOf(old);
        Change(()=>{layers.Insert(index,old);Current=old;},
            ()=>{layers.RemoveAt(index);Current=layers[Math.Max(0,index-1)];},old.Pixels.LongLength*4);
    }

    public void Visibility(Layer layer)
    {
        bool old=layer.Visible;
        Change(()=>layer.Visible=old,()=>layer.Visible=!old);
    }

    // Only display compositing sees the transient slider value. History, export
    // and layer properties stay at their committed values until release.
    private double? previewOpacity;

    public void PreviewOpacity(double? value)
    {
        if (value.HasValue && (!double.IsFinite(value.Value) || value.Value is < 0 or > 1))
            throw new ArgumentOutOfRangeException(nameof(value));
        if (value == previewOpacity) return;
        previewOpacity = value;
        Invalidate(false);
    }

    public void SetOpacity(Layer layer,double value)
    {
        double old=layer.Opacity;
        if(old!=value) Change(()=>layer.Opacity=old,()=>layer.Opacity=Math.Clamp(value,0,1));
    }

    public bool Begin(uint rgb,double strength,bool removing)
    {
        Cancel();
        if(!Editable(Current) || (!PaintingMask && (Current.Kind!=LayerKind.Paint || removing && Current.AlphaLock))) return false;
        strokeMask=PaintingMask;
        if(strokeMask)
        {
            int r=(byte)rgb,g=(byte)(rgb>>8),b=(byte)(rgb>>16);
            shade=removing?0:(Math.Max(r,Math.Max(g,b))+Math.Min(r,Math.Min(g,b)))*.5f;
        }
        if(advanced) StartComposite();
        RedrawnTiles=TouchedTiles=0;
        target=Current;
        color=rgb;
        opacity=(float)strength;
#if FAULTS
        if(Faults.Has("paint-eraser")) { removing=false; }
#endif
        erase=removing;
        return true;
    }

    private HashSet<int>? redraw;
    public int RedrawnTiles { get; private set; }
    public int TouchedTiles { get; private set; }
    public void StartRedraw(double x,double y,double diameter)
    {
        redraw??=[];
        double pad=diameter/2+1;
        for(int j=Math.Max(0,(int)(y-pad))/Tile;j<=Math.Min(Height-1,(int)(y+pad))/Tile;j++)
        for(int i=Math.Max(0,(int)(x-pad))/Tile;i<=Math.Min(Width-1,(int)(x+pad))/Tile;i++)
        {
            int id=j*Columns+i;
            if(redraw.Add(id) && masks.TryGetValue(id,out var tile))
            {
                Array.Clear(tile);
                Dirty.Add(id);
            }
        }
    }

    public void FinishRedraw()
    {
        RedrawnTiles=redraw?.Count??0;
        redraw=null;
    }

    private static readonly float[] grainMap=Enumerable.Range(0,65536)
        .Select(i=>((uint)(i*2654435761u)>>16)/65535f).ToArray();

    private readonly float[] texture=new float[65536];
    private double cachedGrain=-1;

    public void Dab(double x,double y,double diameter,double amount=1,bool flow=false,
        double hardness=1,double aspect=1,double angle=0,double grain=0,Tip tip=Tip.Round,bool mirror=false,double scale=1)
    {
        if(target==null || diameter<=0) return;
#if FAULTS
        if(Faults.Has("full-dirty")) { Invalidate(); }
#endif
        double r=diameter/2,outer=r+.5,inner=Math.Max(0,r-.5);
        var (sin,cos)=Math.SinCos(angle);
        double ex=outer*Math.Sqrt(aspect*aspect*cos*cos+sin*sin);
        double ey=outer*Math.Sqrt(aspect*aspect*sin*sin+cos*cos);
        double inverse=1/(aspect*aspect);
        // Solve the inner ellipse per scanline. Full coverage uses fixed paper grain.
        bool fast=Selection==null && tip==Tip.Round && scale==1 && (grain>0 || vectorReplay) && hardness==1 && !flow && amount==1 && r>8;
        if(fast && grain!=cachedGrain)
        {
            cachedGrain=grain;
            for(int i=0;i<texture.Length;i++) texture[i]=(float)(1-grain*grainMap[i]);
        }
        double aa=cos*cos*inverse+sin*sin,bb=cos*sin*(inverse-1);
        int x0=Math.Max(0,(int)(x-ex)),y0=Math.Max(0,(int)(y-ey));
        int x1=Math.Min(Width,(int)Math.Ceiling(x+ex)),y1=Math.Min(Height,(int)Math.Ceiling(y+ey));
        if(x1<=x0 || y1<=y0) return;
        for(int ty=y0/Tile;ty<=(y1-1)/Tile;ty++)
        for(int tx=x0/Tile;tx<=(x1-1)/Tile;tx++)
        {
            int id=ty*Columns+tx;
            if(redraw!=null && !redraw.Contains(id)) continue;
            if(!masks.TryGetValue(id,out var coverage))
            {
                if(!spare.TryPop(out coverage)) coverage=new float[Tile*Tile];
                masks[id]=coverage;
                touched.Add(id);
            }
            Dirty.Add(id);
            for(int j=Math.Max(y0,ty*Tile);j<Math.Min(y1,(ty+1)*Tile);j++)
            {
                double dy=j+.5-y;
                int start=Math.Max(x0,tx*Tile),end=Math.Min(x1,(tx+1)*Tile);
                int k=(j-ty*Tile)*Tile+start-tx*Tile;
                if(fast)
                {
                    double span2=aa*inner*inner-inverse*dy*dy;
                    if(span2>0)
                    {
                        double half=Math.Sqrt(span2)/aa,mid=x-.5-bb*dy/aa;
                        int left=Math.Max(start,(int)Math.Ceiling(mid-half)),right=Math.Min(end,(int)Math.Floor(mid+half)+1);
                        if(right>left && (left==start || right==end))
                        {
                            int off=k+left-start,src=(j&255)*256+(left&255);
                            var dest=coverage.AsSpan(off,right-left);
                            var source=texture.AsSpan(src,right-left);
                            int n=0,width=System.Numerics.Vector<float>.Count;
                            for(;n+width<=dest.Length;n+=width)
                                System.Numerics.Vector.Max(new System.Numerics.Vector<float>(source[n..]),
                                    new System.Numerics.Vector<float>(dest[n..])).CopyTo(dest[n..]);
                            for(;n<dest.Length;n++) dest[n]=Math.Max(dest[n],source[n]);
                            if(left==start) {k+=right-start;start=right;}
                            else end=left;
                        }
                    }
                }
                for(int i=start;i<end;i++,k++)
                {
                    double dx=i+.5-x,d2=dx*dx+dy*dy;
                    double u=0,v=0;
                    if(aspect!=1)
                    {
                        u=cos*dx+sin*dy;v=cos*dy-sin*dx;
                        d2=u*u*inverse+v*v;
                    }
                    if(d2>=outer*outer) continue;
                    double weight=1;
                    if(hardness<1)
                    {
                        double t=Math.Clamp((r-Math.Sqrt(d2))/Math.Max(.001,r*(1-hardness)),0,1);
                        weight=t*t*(3-2*t);
                    }
                    else if(d2>inner*inner)
                    {
                        weight=aspect==1 ? outer-Math.Sqrt(d2) :
                            Math.Clamp(.5+(r*r-d2)/(2*Math.Sqrt(u*u*inverse*inverse+v*v)),0,1);
                    }
                    if(tip!=Tip.Round)
                        weight*=Shape(tip,(cos*dx+sin*dy)/(r*aspect),(cos*dy-sin*dx)/r,mirror);
                    if(grain>0) weight*=1-grain*grainMap[(((int)(j/scale)&255)<<8)|((int)(i/scale)&255)];
                    float f=(float)(amount*weight);
                    float selected=Selection==null?1:Selection[j*Width+i]/255f;
#if FAULTS
                    if(Selection!=null && Faults.Has("selection-bypass"))selected=1;
#endif
                    coverage[k]=flow ? f*selected+coverage[k]*(1-f) : Math.Max(coverage[k],f*selected);
                }
            }
        }
    }

    private static uint Pack(float r,float g,float b,float a) =>
        (uint)(r+.5f)|((uint)(g+.5f)<<8)|((uint)(b+.5f)<<16)|((uint)(a+.5f)<<24);

    private uint Paint(uint pixel,float coverage)
    {
        if(coverage<=0) return pixel;
        float a=coverage*opacity,k=1-a;
        float alpha=pixel>>24;
        bool locked=target!.AlphaLock;
#if FAULTS
        if(Faults.Has("unlock")) locked=false;
#endif
        float weight=erase ? 0 : locked ? a*alpha/255 : a;
        return Pack((pixel&255)*k+(color&255)*weight,((pixel>>8)&255)*k+((color>>8)&255)*weight,
            ((pixel>>16)&255)*k+((color>>16)&255)*weight,locked ? alpha : alpha*k+255*weight);
    }

    // Resolve the live mask once per tile and composite directly into the upload buffer.
    public bool RenderTile(int id,int[] bgra)
    {
        if(advanced) return RenderTree(id,bgra);
        var (x,y,w,h)=Bounds(id);
        masks.TryGetValue(id,out var coverage);
        Array.Fill(bgra,-1,0,w*h);
        bool blank=true;
        foreach(var layer in layers)
        {
            double layerOpacity = layer == Current ? previewOpacity ?? layer.Opacity : layer.Opacity;
            if(!layer.Visible || layerOpacity<=0) continue;
            float f=(float)layerOpacity;
            bool live=target==layer && coverage!=null;
            for(int j=0;j<h;j++)
            {
                int offset=(j+y)*Width+x;
                for(int i=0;i<w;i++)
                {
                    uint p=layer.Pixels[offset+i];
                    if(live) p=Paint(p,coverage![j*Tile+i]);
                    if(p==0) continue;
                    blank=false;
                    int k=j*w+i;
                    uint below=(uint)bgra[k];
                    float inv=1-(p>>24)*f/255;
                    bgra[k]=(int)Pack(((p>>16)&255)*f+(below&255)*inv,
                        ((p>>8)&255)*f+((below>>8)&255)*inv,(p&255)*f+((below>>16)&255)*inv,255);
                }
            }
        }
        return !blank;
    }

    public uint Composite(int x,int y,bool paper=true)
    {
        if(advanced) return CompositeTree(x,y,paper);
        float r=paper?255:0,g=r,b=r,a=r;
        int offset=y*Width+x;
        for(int i=0;i<layers.Count;i++)
        {
            var l=layers[i];
            if(!l.Visible || l.Opacity<=0) continue;
            uint p=l.Pixels[offset];
            if(l==target && masks.TryGetValue(y/Tile*Columns+x/Tile,out var coverage))
                p=Paint(p,coverage[y%Tile*Tile+x%Tile]);
            if(p==0) continue;
#if FAULTS
        if(Faults.Has("no-layer-alpha")) { l.Opacity=1; }
#endif
            float f=(float)l.Opacity, k=1-(p>>24)*f/255;
            r=r*k+(p&255)*f;g=g*k+((p>>8)&255)*f;b=b*k+((p>>16)&255)*f;a=a*k+(p>>24)*f;
        }
        return Pack(r,g,b,a);
    }

    private void Release()
    {
        foreach(var tile in masks.Values) { Array.Clear(tile);spare.Push(tile); }
        recording=false;pending.Clear();
        original=null;carried.Clear();checkpoints.Clear();
        masks.Clear();touched.Clear();target=null;
        strokeMask=false;
        cache=null;
    }

    public void Cancel()
    {
        PreviewOpacity(null);
        PreviewBlend(null);
        PreviewAdjustment(null);
        if(!Active) return;
        if(original!=null)
        {
            SwapPaint(target!,strokeMask,original);
            if(backdrop!=null)foreach(int id in touched)backdrop.Screen[id]=null;
        }
        Dirty.UnionWith(touched);
        Release();
    }

    public void Commit()
    {
        if(target is not { } layer) return;
        if(touched.Count==0) { Release();return; }
        TouchedTiles=touched.Count;
#if FAULTS
        if(Faults.Has("double-alpha")) { opacity*=opacity; }
#endif
        var ids=touched.ToArray();
        if(backdrop!=null)
            foreach(int id in ids)
                backdrop.Screen[id]=Dirty.Contains(id)?null:cache?.Presented[id];
        if(original!=null) { CommitMoving(layer,original);return; }
        if(strokeMask) { CommitMask(layer,ids);return; }
        var lines=layer.Strokes;
        long added=0;
        if(recording && lines!=null)
        {
            var strokes=pending.Where(p=>p.Count>0).Select(p=>new InkStroke(color,opacity,p.ToArray(),brushName)).ToArray();
            layer.Strokes=[..lines,..strokes];added=strokes.Sum(s=>s.Cost);
        }
        var old=new uint[ids.Length*Tile*Tile];
        void Swap()
        {
            (lines,layer.Strokes)=(layer.Strokes,lines);
            for(int t=0;t<ids.Length;t++)
            {
                int id=ids[t];
                var (x,y,w,h)=Bounds(id);
                Dirty.Add(id);
                for(int j=0;j<h;j++)
                {
                    int pos=(y+j)*Width+x, saved=t*Tile*Tile+j*Tile;
                    for(int i=0;i<w;i++)
                        (old[saved+i],layer.Pixels[pos+i])=(layer.Pixels[pos+i],old[saved+i]);
                }
            }
            layer.Version++;
            Current=layer;maskTarget=null;
        }
        void CommitTile(int t)
        {
            var (x,y,w,h)=Bounds(ids[t]);
            var coverage=masks[ids[t]];
            for(int j=0;j<h;j++)
            {
                int pos=(y+j)*Width+x;
                Array.Copy(layer.Pixels,pos,old,t*Tile*Tile+j*Tile,w);
                for(int i=0;i<w;i++) layer.Pixels[pos+i]=Paint(layer.Pixels[pos+i],coverage[j*Tile+i]);
            }
        }
        if(ids.Length>=48) Parallel.For(0,ids.Length,CommitTile);
        else for(int t=0;t<ids.Length;t++) CommitTile(t);
#if FAULTS
        if(Faults.Has("whole-layer")) { Bytes+=layer.Pixels.LongLength*4; }
#endif
#if FAULTS
        if(Faults.Has("redisplay")) { Invalidate(); }
#endif
        layer.Version++;
        Record(new(Swap,Swap,added+old.LongLength*4+ids.Length*4+128));
        Release();
    }
}
