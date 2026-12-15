using System.Text.Json;
using System.Xml.Linq;

namespace Pen.Core;

public enum EraseMode { WholeLine,Intersection,Touched }
public enum EraseScope { Current,References,All }

public readonly record struct InkPoint(double X,double Y,double Size,double Amount=1,bool Flow=false,
    double Hardness=1,double Aspect=1,double Angle=0,double Grain=0,Tip Tip=Tip.Round,bool Flip=false,double Scale=1,
    double Dx=0,double Dy=0,double Pressure=1)
{
    public double Distance(InkPoint b)=>double.Hypot(b.X-X,b.Y-Y);
    public InkPoint Lerp(InkPoint b,double t)=>t==1?b:this with {X=X+(b.X-X)*t,Y=Y+(b.Y-Y)*t,Size=Size+(b.Size-Size)*t,Pressure=Pressure+(b.Pressure-Pressure)*t};
    public InkPoint Map(Mapping m,bool scale)
    {
        var q=m.Map(X,Y);
        return this with{X=q.X,Y=q.Y,Size=scale?Size*Math.Sqrt(Math.Abs(m.A*m.D-m.B*m.C)):Size,
            Angle=Angle+Math.Atan2(m.B,m.A),Dx=m.A*Dx+m.C*Dy,Dy=m.B*Dx+m.D*Dy};
    }
}

public sealed record InkStroke(uint Color,double Opacity,InkPoint[] Points,string Brush="Round",bool TrimStart=false,bool TrimEnd=false,Knot[]? Anchors=null)
{
    public InkStroke Map(Mapping m,bool scale)=>this with{Anchors=Anchors?.Select(k=>k.Map(m,scale)).ToArray(),Points=Points.Select(p=>p.Map(m,scale)).ToArray()};
    [System.Text.Json.Serialization.JsonIgnore]
    public long Cost=>128L+Points.Length*128L+(Anchors?.Length??0)*168L;
}

public sealed partial class Layer
{
    public InkStroke[]? Strokes {get;internal set;}
    public bool Vector=>Strokes!=null;
    public bool Reference {get;internal set;}
}

public sealed partial class Document
{
    private readonly List<List<InkPoint>> pending=[];
    private string brushName="Round";
    private bool recording,vectorReplay;
    public void AddVector()
    {
        advanced=true;
        Add(new Layer($"Vector {++serial}",Width*Height){Strokes=[]});
    }
    public void ToggleReference()
    {
        var l=Current;bool was=l.Reference;
        Change(()=>l.Reference=was,()=>l.Reference=!was);
    }
    public void Rasterize()
    {
        var l=Current;
        if(l.Strokes is not {} old || l.IsLocked)return;
        Change(()=>l.Strokes=old,()=>l.Strokes=null,old.Sum(s=>s.Cost));
    }
    public void RecordBrush(string brush)
    {
        recording=Current.Vector && !PaintingMask;
        brushName=brush;pending.Clear();
    }
    public void Remember(int index,InkPoint p)
    {
        if(!recording)return;
        while(pending.Count<=index)pending.Add([]);
        pending[index].Add(p);
    }
    public void StampPoint(InkPoint p)=>Dab(p.X+p.Dx,p.Y+p.Dy,p.Size,p.Amount,p.Flow,p.Hardness,p.Aspect,p.Angle,p.Grain,p.Tip,p.Flip,p.Scale);

    private static bool InCap(InkPoint p,double x,double y)
    {
        double dx=x-p.X,dy=y-p.Y,r=p.Size*.5+1;
        return dx*dx+dy*dy<=r*r;
    }
    private static bool OutsideEnd(InkPoint p,InkPoint next,double x,double y)=>(x-p.X)*(next.X-p.X)+(y-p.Y)*(next.Y-p.Y)<0;
    private HashSet<int> LineTiles(IEnumerable<InkStroke> strokes)
    {
        var ids=new HashSet<int>();
        foreach(var s in strokes)foreach(var p in s.Points)
        {
            double r=(p.Size/2+1)*Math.Max(1,p.Aspect);
            int x0=Math.Max(0,(int)(p.X+p.Dx-r))/Tile,y0=Math.Max(0,(int)(p.Y+p.Dy-r))/Tile;
            int x1=Math.Min(Width-1,(int)(p.X+p.Dx+r))/Tile,y1=Math.Min(Height-1,(int)(p.Y+p.Dy+r))/Tile;
            for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++)ids.Add(y*Columns+x);
        }
        return ids;
    }

    private uint[] PaintLines(IEnumerable<InkStroke> strokes,HashSet<int>? tiles=null)
    {
        var scratch=new Document(Width,Height,initialLayers:1){vectorReplay=true};
        foreach(var s in strokes)
        {
            scratch.Begin(s.Color,s.Opacity,false);
            scratch.redraw=tiles;
            foreach(var point in s.Points)scratch.StampPoint(point);
            foreach(int id in scratch.touched)
            {
                var (x,y,w,h)=Bounds(id);var tile=scratch.masks[id];
                var pts=s.Points;
                for(int j=0;j<h;j++)for(int i=0;i<w;i++)
                {
                    int pos=(y+j)*Width+x+i;
                    double px=x+i+.5,py=y+j+.5;
                    if(pts.Length>1 && (s.TrimStart && InCap(pts[0],px,py) && OutsideEnd(pts[0],pts[1],px,py)
                        || s.TrimEnd && InCap(pts[^1],px,py) && OutsideEnd(pts[^1],pts[^2],px,py)))continue;
                    ref var pixel=ref scratch.Current.Pixels[pos];
                    pixel=scratch.Paint(pixel,tile[j*Tile+i]);
                }
            }
            scratch.Release();
        }
        return scratch.Current.Pixels;
    }

    public void ReplaceLines(InkStroke[] lines,byte[]? moved=null)=>ReplaceLines(lines,moved,null);
    private void ReplaceLines(InkStroke[] lines,byte[]? moved,HashSet<int>? damaged)
    {
        var l=Current;if(l.Strokes is not {} old || !Editable(l) || PaintingMask)return;
        var changed=new HashSet<InkStroke>(old,ReferenceEqualityComparer.Instance);
        changed.SymmetricExceptWith(lines);
        if(changed.Count==0)return;
        var tiles=damaged??LineTiles(changed);
        var next=PaintLines(lines,tiles);
        var prior=Selection;
        var delta=new uint[tiles.Count*Tile*Tile];
        int offset=0;
        foreach(int id in tiles)
        {
            var (x,y,w,h)=Bounds(id);
            for(int j=0;j<h;j++)Array.Copy(next,(y+j)*Width+x,delta,offset+j*Tile,w);
            offset+=Tile*Tile;
        }
        void Swap(InkStroke[] strokes,byte[]? selection)
        {
            Current=l;l.Strokes=strokes;l.Version++;Selection=selection;
            backdrop=null;
            int off=0;
            foreach(int id in tiles)
            {
                Dirty.Add(id);
                var (x,y,w,h)=Bounds(id);
                for(int j=0;j<h;j++)for(int i=0;i<w;i++)
                {
                    int a=(y+j)*Width+x+i,b=off+j*Tile+i;
                    (l.Pixels[a],delta[b])=(delta[b],l.Pixels[a]);
                }
                off+=Tile*Tile;
            }
        }
        void UndoLines()=>Swap(old,prior);
        void RedoLines()=>Swap(lines,moved??prior);
        Cancel();RedoLines();
        Record(new(UndoLines,RedoLines,delta.Length*4L+changed.Sum(s=>s.Cost)));
    }

    private int Relation(InkStroke line)
    {
        if(Selection==null)return 1;
        int n=line.Points.Count(p=>p.X>=0 && p.Y>=0 && p.X<Width && p.Y<Height && Selection[(int)p.Y*Width+(int)p.X]!=0);
        return n==0?0:n==line.Points.Length?1:-1;
    }
    public bool CanMoveLines=>Current.Strokes==null || Current.Strokes.All(l=>Relation(l)!=-1);
    private void MoveLines(Mapping map,byte[]? moved)
        =>ReplaceLines(Current.Strokes!.Select(s=>Relation(s)==1?s.Map(map,false):s).ToArray(),moved);

    static partial void WriteExtension(Layer layer,XElement node,byte[] picture,Func<string,byte[],string,string> store)
    {
        if(layer.Strokes==null)return;
        node.SetAttributeValue(Pw+"type","vector");
        node.SetAttributeValue(Pw+"data",store("vector",JsonSerializer.SerializeToUtf8Bytes(layer.Strokes,Format),"json"));
        node.SetAttributeValue(Pw+"src-crc",Checksum(picture));
    }
    static partial void ReadExtension(Layer layer,XElement node,int w,int h,Func<string,byte[]> read,ref bool known)
    {
        if((string?)node.Attribute(Pw+"type")!="vector")return;
        var data=read((string?)node.Attribute(Pw+"data")??"");
        if(data.Length==0 || data[0]!='[')return;
        var lines=JsonSerializer.Deserialize<InkStroke[]>(data,Format)??throw new InvalidDataException("Missing vector strokes.");
        foreach(var s in lines)
            if(s?.Points==null || s.Points.Length==0 || s.Opacity is <0 or >1 ||
                s.Points.Any(p=>Math.Abs(p.X)>1e7 || Math.Abs(p.Y)>1e7 || p.Size is <0 or >16384 || p.Scale<=0 || p.Aspect<=0))
                throw new InvalidDataException("Invalid vector geometry.");
        layer.Strokes=lines;known=true;
        if((string?)node.Attribute(Pw+"src-crc")!=Checksum(read((string)node.Attribute("src")!)))
            layer.Pixels=new Document(w,h,initialLayers:1).PaintLines(lines);
    }
}
