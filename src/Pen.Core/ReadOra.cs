using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;
using System.Text.Json;
using System.Globalization;

namespace Pen.Core;

public sealed partial class Document
{
    public static Document ReadOra(Stream input,long budget,ICollection<string> warnings,bool vectors=true)
    {
        using var zip=new ZipArchive(input,ZipArchiveMode.Read,true);
        var files=new Dictionary<string,ZipArchiveEntry>(StringComparer.Ordinal);
        foreach(var e in zip.Entries)
        {
            if(files.Count>=8192 || e.FullName.Contains("..") || e.FullName.Contains('\\') || e.FullName.StartsWith('/') || !files.TryAdd(e.FullName,e))
                throw new InvalidDataException("Unsafe or duplicate archive entry.");
        }
        byte[] Read(string name,long max=536870912)
        {
            if(!files.TryGetValue(name,out var e) || e.Length>max)throw new InvalidDataException("Missing or oversized "+name);
            using var stream=e.Open();var bytes=new byte[e.Length];stream.ReadExactly(bytes);
            if(stream.ReadByte()!=-1 || Png.Crc(bytes)!=e.Crc32)throw new InvalidDataException("Damaged "+name);
            return bytes;
        }
        if(!Read("mimetype",64).AsSpan().SequenceEqual("image/openraster"u8))throw new InvalidDataException("Not OpenRaster.");
        using var reader=XmlReader.Create(new MemoryStream(Read("stack.xml",4<<20)),new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=4<<20});
        var xml=XElement.Load(reader);
        int w=(int?)xml.Attribute("w")??0,h=(int?)xml.Attribute("h")??0;
        if(xml.Name!="image" || w is <1 or >16384 || h is <1 or >16384 || 4L*w*h>budget)throw new InvalidDataException("Invalid image size or insufficient memory.");
        uint paper=0;
        var tree=new List<Layer>();
        void Reserve(long bytes){if((budget-=bytes)<0)throw new IOException("File exceeds memory budget.");}
        uint[] Place(byte[] bytes,int x,int y)
        {
            var (width,height,pixels)=Png.Read(bytes,Math.Min(134217728,Math.Max(w*(long)h,budget/4)));
            if(width==w && height==h && x==0 && y==0)return pixels;
            var result=new uint[w*h];
            if(x<0 || y<0 || (long)x+width>w || (long)y+height>h)warnings.Add("Pixels outside the canvas were cropped.");
            if(x<=-width || x>=w || y<=-height || y>=h)return result;
            for(int j=Math.Max(0,-y);j<Math.Min(height,h-y);j++)
                Array.Copy(pixels,j*width+Math.Max(0,-x),result,(y+j)*w+Math.Max(0,x),Math.Min(w,x+width)-Math.Max(0,x));
            return result;
        }
        void Walk(XElement group,Layer? parent,int left,int top,int depth)
        {
            if(depth>64)throw new InvalidDataException("Layer tree too deep.");
            foreach(var n in group.Elements().Reverse())
            {
                if(tree.Count>=2048)throw new InvalidDataException("Too many layers.");
                if(n.Name!="layer" && n.Name!="stack")throw new InvalidDataException("Unsupported layer element.");
                string? Attr(XName a)=>(string?)n.Attribute(a);
                var type=Attr(Pw+"type");
                if(type=="paper")
                {
                    var hex=Attr(Pw+"color")??"#ffffff";
                    if(Attr("visibility")!="hidden")paper=0xff000000u|uint.Parse(hex.AsSpan(1,2),NumberStyles.HexNumber)|uint.Parse(hex.AsSpan(3,2),NumberStyles.HexNumber)<<8|uint.Parse(hex.AsSpan(5,2),NumberStyles.HexNumber)<<16;
                    Read(Attr("src")??"");continue;
                }
                int x=checked(left+((int?)n.Attribute("x")??0)),y=checked(top+((int?)n.Attribute("y")??0));
                var l=new Layer(Attr("name")??"Layer",0){Parent=parent,Opacity=(double?)n.Attribute("opacity")??1,
                    Reference=Attr(Pw+"reference")=="true",Visible=Attr("visibility")!="hidden",Locked=Attr(Pw+"locked")=="true",AlphaLock=Attr(Pw+"alpha-lock")=="true",Clipped=Attr(Pw+"clip")=="true"};
                if(!double.IsFinite(l.Opacity) || l.Opacity is <0 or >1)throw new InvalidDataException("Invalid opacity.");
                string op=Attr("composite-op")??"svg:src-over";
                int mode=Array.IndexOf(Modes,op.Split(':').Last());
                if(mode<0)warnings.Add(op+" displayed as Normal.");
                l.Mode=(BlendMode)Math.Max(0,mode);
                if(Attr(Pw+"blend")=="exclusion")l.Mode=BlendMode.Exclusion;
                bool stale=false;
                Layer? external=null;
                if(n.Name=="stack")
                {
                    l.Kind=LayerKind.Group;l.PassThrough=Attr("isolation")!="isolate";
                    Walk(n,l,x,y,depth+1);
                }
                else if(type=="adjustment")
                {
                    using var json=JsonDocument.Parse(Attr(Pw+"adjust")??"");
                    var a=json.RootElement;
                    l.Kind=a.GetProperty("kind").GetString() switch{"hsl"=>LayerKind.HueSaturation,"invert"=>LayerKind.Invert,"levels"=>LayerKind.Levels,_=>throw new InvalidDataException("Unsupported adjustment.")};
                    l.Settings=a.Deserialize<Adjustment>(Format);
                    Read(Attr("src")??"");
                }
                else
                {
                    Reserve(4L*w*h);
                    string path=Attr("src")??"";
                    var bytes=Read(path);
                    stale=Attr(Pw+"src-crc") is {} check && !string.Equals(Checksum(bytes),check,StringComparison.OrdinalIgnoreCase);
                    if(stale)warnings.Add(l.Name+" was edited externally.");
                    l.Pixels=Place(!stale && Attr(Pw+"pixels") is {} raw?Read(raw):bytes,x,y);
                    if(type!=null)
                    {
                        if(stale)
                        {
                            Reserve(4L*w*h);
                            external=new(l.Name+" (external edit)",0){Pixels=l.Pixels.ToArray(),Visible=false,Parent=parent};
                        }
                        bool known=false;
                        if(vectors)ReadExtension(l,n,w,h,key=>Read(key,64<<20),ref known);
                        if(!known)
                        {
                            l.Unknown=new(n);l.Locked=true;l.Payload=new();
                            l.Unknown.SetAttributeValue(Pw+"src-crc",Checksum(bytes));
                            foreach(string key in n.Attributes().Where(a=>a.Name.Namespace==Pw || a.Name=="src").Select(a=>a.Value).Distinct().Where(files.ContainsKey))
                            {
                                Reserve(files[key].Length);l.Payload.Add(key,Read(key));
                            }
                            warnings.Add(l.Name+" opened locked. Original "+type+" data retained.");
                        }
                        stale=false;
                    }
                }
                if(stale)l.Clipped=false;
                else
                {
                    if(Attr(Pw+"visible") is {} visible)l.Visible=visible=="true";
                    if(Attr(Pw+"mask") is {} mask)
                    {
                        Reserve((long)w*h);
                        l.Mask=Place(Read(mask),0,0).Select(p=>(byte)p).ToArray();
                        l.MaskDisabled=Attr(Pw+"mask-enabled")=="false";
                    }
                }
                tree.Add(l);if(external!=null)tree.Add(external);
            }
        }
        Walk(xml.Element("stack")??throw new InvalidDataException("No layer stack."),null,0,0,0);
        if(tree.Count==0)throw new InvalidDataException("No editable layers.");
        int selected=(int?)xml.Attribute(Pw+"active")??tree.Count-1;
        return new(w,h,paper,tree,tree[Math.Clamp(selected,0,tree.Count-1)]);
    }
    static partial void ReadExtension(Layer layer,XElement node,int w,int h,Func<string,byte[]> read,ref bool known);
}
