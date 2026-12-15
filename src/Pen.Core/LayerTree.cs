namespace Pen.Core;

public sealed partial class Layer
{
    public LayerKind Kind { get; internal set; }
    public Layer? Parent { get; internal set; }
    public BlendMode Mode { get; internal set; }
    public Adjustment Settings { get; internal set; }=Adjustment.Identity;
    public byte[]? Mask { get; internal set; }
    public bool MaskDisabled { get; internal set; }
    public bool PassThrough { get; internal set; }
    public bool Clipped { get; internal set; }
    public bool IsAdjustment => Kind is not (LayerKind.Group or LayerKind.Paint);
    public bool CanBlend => !IsAdjustment && !PassThrough;
    public int Depth => Parent==null?0:Parent.Depth+1;
    internal long Cost => Pixels.LongLength*4+(Mask?.LongLength??0)+128;
    public bool Inside(Layer group) => Parent!=null && (Parent==group || Parent.Inside(group));
    public bool IsLocked => Locked || Parent?.IsLocked==true;
    public bool IsVisible => Visible && Parent?.IsVisible!=false;
}

public sealed partial class Document
{
    // Postorder, bottom to top. Each subtree occupies one contiguous run.
    private bool advanced;
    private Layer? maskTarget;
    public bool PaintingMask => maskTarget==Current && Current.Mask!=null;
    private static bool Editable(Layer l)=>l.IsVisible && !l.IsLocked && l.Unknown==null;
    private Layer[] Branch(Layer root)=>layers.Where(l=>l==root || l.Inside(root)).ToArray();

    public void PaintOnMask(bool mask)
    {
        Cancel();
        maskTarget=mask && Current.Mask!=null?Current:null;
    }

    public void Wrap()
    {
        advanced=true;
        var child=Current;
        var group=new Layer("Group",0){ Kind=LayerKind.Group, Parent=child.Parent };
        int i=layers.IndexOf(child)+1;
        Change(()=>{layers.Remove(group);child.Parent=group.Parent;Current=child;},
            ()=>{layers.Insert(i,group);child.Parent=group;Current=group;});
    }

    public void AddAdjustment(LayerKind kind)
    {
        if(kind is LayerKind.Group or LayerKind.Paint) throw new ArgumentException(nameof(kind));
        advanced=true;
        Add(new Layer(kind==LayerKind.HueSaturation?"Hue / Sat":kind.ToString(),0){Kind=kind});
    }

    private void DuplicateTree()
    {
        var original=Current;
        var copies=new Dictionary<Layer,Layer>();
        foreach(var l in Branch(original).Reverse())
        {
            copies[l]=new(l.Name+(l==original?" copy":""),0){
                Pixels=l.Pixels.ToArray(),Parent=l==original?l.Parent:copies[l.Parent!],
                Kind=l.Kind,Strokes=l.Strokes,Reference=l.Reference,Locked=l.Locked,Visible=l.Visible,AlphaLock=l.AlphaLock,
                Mask=l.Mask?.ToArray(),MaskDisabled=l.MaskDisabled,PassThrough=l.PassThrough,
                Mode=l.Mode,Settings=l.Settings,Opacity=l.Opacity,Clipped=l.Clipped };
        }
        int index=layers.IndexOf(original)+1;
        var branch=copies.Values.Reverse().ToArray();
        Change(()=>{layers.RemoveRange(index,branch.Length);Current=original;},
            ()=>{layers.InsertRange(index,branch);Current=copies[original];},branch.Sum(l=>l.Cost));
    }

    private void DeleteTree()
    {
        var old=Current;
        var branch=Branch(old);
        if(branch.Length==layers.Count)return;
        int index=layers.IndexOf(branch[0]);
        Change(()=>{layers.InsertRange(index,branch);Current=old;},
            ()=>{layers.RemoveRange(index,branch.Length);Current=layers[Math.Max(0,index-1)];},
            branch.Sum(l=>l.Cost));
    }

    public void MoveTree(Layer item,Layer destination,bool intoGroup=true)
    {
        if(item==destination || destination.Inside(item) || !layers.Contains(item) || !layers.Contains(destination)) return;
        var oldParent=item.Parent;
        var branch=Branch(item);
        var old=layers.ToArray();
        var next=old.Except(branch).ToList();
        var parent=intoGroup && destination.Kind==LayerKind.Group?destination:destination.Parent;
        int i=next.IndexOf(destination);
        if(parent!=destination)
        {
            if(layers.IndexOf(item)<layers.IndexOf(destination) || item.Inside(destination)) i++;
            else while(i>0 && next[i-1].Inside(destination)) i--;
        }
        next.InsertRange(i,branch);
        if(parent==oldParent && next.SequenceEqual(old))return;
        var selected=Current;
        void Place(IEnumerable<Layer> order,Layer? group,Layer selection)
        {
            layers.Clear(); layers.AddRange(order); item.Parent=group; Current=selection;
        }
        Change(()=>Place(old,oldParent,selected),()=>Place(next,parent,item));
    }

    public void UngroupLayer()
    {
        if(Current.Parent is {} parent) MoveTree(Current,parent,false);
    }

    public void SetPassThrough(bool value)
    {
        var l=Current;
        if(l.Kind!=LayerKind.Group || l.PassThrough==value)return;
        bool clip=l.Clipped;
        Change(()=>{l.PassThrough=!value;l.Clipped=clip;},()=>{l.PassThrough=value;if(value)l.Clipped=false;});
    }

    public bool CanClip => Current.Clipped || (!Current.PassThrough && layers.TakeWhile(l=>l!=Current)
        .LastOrDefault(l=>l.Parent==Current.Parent && !l.Clipped)?.CanBlend==true);

    public void ToggleClip()
    {
        if(!CanClip)return;
        advanced=true;
        var l=Current;
        bool old=l.Clipped;
        Change(()=>l.Clipped=old,()=>l.Clipped=!old);
    }

    public void SetBlend(BlendMode value)
    {
        PreviewBlend(null);
        var l=Current;
        if(!l.CanBlend || l.Mode==value)return;
        advanced=true;
        var old=l.Mode;
        Change(()=>l.Mode=old,()=>l.Mode=value);
    }

    public void SetAdjustment(Adjustment value)
    {
        PreviewAdjustment(null);
        var l=Current;
        if(!l.IsAdjustment || l.Settings==value)return;
        var old=l.Settings;
        Change(()=>l.Settings=old,()=>l.Settings=value);
    }

    public void AddMask()
    {
        var l=Current;
        if(l.Mask!=null || l.IsLocked)return;
        advanced=true;
        var mask=new byte[Width*Height];
        Array.Fill(mask,byte.MaxValue);
        Change(()=>{l.Mask=null;maskTarget=null;},()=>{l.Mask=mask;l.MaskDisabled=false;maskTarget=l;},mask.LongLength);
    }

    public void ToggleMask()
    {
        var l=Current;
        if(l.Mask==null || l.IsLocked)return;
        bool old=l.MaskDisabled;
        Change(()=>l.MaskDisabled=old,()=>l.MaskDisabled=!old);
    }

    public void RemoveMask(bool apply=false)
    {
        var l=Current;
        if(l.Mask is not {} mask || l.IsLocked || apply && l.Kind!=LayerKind.Paint)return;
        var old=l.Pixels;
        bool disabled=l.MaskDisabled,editing=PaintingMask;
        var pixels=old;
        if(apply)
        {
            pixels=new uint[old.Length];
            for(int i=0;i<old.Length;i++) pixels[i]=Blending.Write(Blending.Read(old[i])*(mask[i]/255f));
        }
        Change(()=>{l.Mask=mask;l.MaskDisabled=disabled;l.Pixels=old;l.Version++;maskTarget=editing?l:null;},
            ()=>{l.Mask=null;l.MaskDisabled=false;l.Pixels=pixels;l.Version++;maskTarget=null;},
            mask.LongLength+(apply?old.LongLength*4:0));
    }

    private void ClearMask(Layer l)
    {
        var mask=l.Mask!;
        var old=mask.ToArray();
        Change(()=>{old.CopyTo(mask,0);l.Version++;},()=>{Array.Fill(mask,byte.MaxValue);l.Version++;},old.LongLength);
    }

    private bool strokeMask;
    private float shade;
    private byte PaintMask(byte original,float coverage)=>
        (byte)Math.Clamp(original+(shade-original)*coverage*opacity+.5f,0,255);

    private void CommitMask(Layer layer,int[] ids)
    {
        byte[] mask=layer.Mask!, saved=new byte[ids.Length*Tile*Tile];
        void Update(bool first)
        {
            int n=0;
            foreach(int id in ids)
            {
                var (x,y,w,h)=Bounds(id);
                if(!first) Dirty.Add(id);
                var coverage=first?masks[id]:null;
                for(int j=0;j<h;j++)
                for(int i=0;i<w;i++)
                {
                    int p=(y+j)*Width+x+i;
                    byte old=mask[p];
                    mask[p]=first?PaintMask(old,coverage![j*Tile+i]):saved[n];
                    saved[n++]=old;
                }
            }
            layer.Version++;
            Current=maskTarget=layer;
        }
        Update(true);
        Record(new(()=>Update(false),()=>Update(false),saved.LongLength+ids.Length*4+128));
        Release();
    }
}
