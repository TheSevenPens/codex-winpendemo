using System.IO.Compression;
using System.Xml.Linq;
using System.Text.Json;

namespace Pen.Core;

public sealed partial class Layer
{
    internal XElement? Unknown;
    internal Dictionary<string,byte[]>? Payload;
    internal byte[]? Encoded;
    internal Layer Snapshot(Layer? previous)
    {
        var l=(Layer)MemberwiseClone();
        bool reuse=previous!=null && Pixels.AsSpan().SequenceEqual(previous.Pixels);
        l.Pixels=reuse?previous!.Pixels:Pixels.ToArray();
        l.Encoded=reuse?previous!.Encoded:null;
        l.Mask=Mask?.ToArray();
        return l;
    }
}

public sealed partial class Document
{
    private Document(int width,int height,uint paper,List<Layer> tree,Layer selected)
    {
        Width=width;Height=height;Budget=512L<<20;Paper=paper;layers=tree;Current=selected;
        serial=layers.Count;advanced=true;
    }
    public Document Snapshot(Document? prior=null)
    {
        if(Active)throw new InvalidOperationException("Finish painting first.");
        var copy=layers.Select((l,i)=>l.Snapshot(prior?.layers.ElementAtOrDefault(i))).ToList();
        for(int i=0;i<layers.Count;i++)
            if(layers[i].Parent is {} parent)copy[i].Parent=copy[layers.IndexOf(parent)];
        return new(Width,Height,Paper,copy,copy[layers.IndexOf(Current)]){advanced=advanced};
    }

    private static readonly XNamespace Pw="https://docs.sevenpens.com/ns/pen-web-app/1";
    private static readonly string[] Modes=["src-over","multiply","darken","color-burn","screen","lighten","color-dodge","plus","overlay","soft-light","hard-light","difference","exclusion","hue","saturation","color","luminosity"];
    private static readonly JsonSerializerOptions Format=new(){PropertyNamingPolicy=JsonNamingPolicy.CamelCase};
    private static string Checksum(byte[] bytes)=>Png.Crc(bytes).ToString("x8");

    public void WriteOra(Stream output,Action<int>? progress=null)
    {
        using var zip=new ZipArchive(output,ZipArchiveMode.Create,true);
        var used=new HashSet<string>();
        var reserved=layers.SelectMany(l=>l.Payload?.Keys.AsEnumerable()??[]).ToHashSet();
        void Put(string name,byte[] bytes)
        {
            if(!used.Add(name))throw new InvalidDataException("Duplicate archive path.");
            var entry=zip.CreateEntry(name,CompressionLevel.NoCompression);
            entry.LastWriteTime=new DateTimeOffset(2000,1,1,0,0,0,TimeSpan.Zero);
            using var stream=entry.Open();stream.Write(bytes);
        }
        Put("mimetype","image/openraster"u8.ToArray());
        int serial=0,done=0;
        string FileFor(string kind,byte[] bytes,string ext="png")
        {
            string name;
            do name=$"data/{kind}-{++serial}.{ext}";while(reserved.Contains(name));
            Put(name,bytes);return name;
        }
        byte[] Encode(Func<int,uint> pixel,int w=0,int h=0)
        {
            if(w==0){w=Width;h=Height;}
            using var stream=new MemoryStream();
            Png.WritePixels(w,h,stream,(x,y)=>pixel(y*w+x));
            return stream.ToArray();
        }
        XElement StackXml(Layer? parent)
        {
            var stack=new XElement("stack");
            foreach(var l in layers.Where(l=>l.Parent==parent).Reverse())
            {
                var node=l.Kind==LayerKind.Group?StackXml(l):new XElement("layer");
                stack.Add(node);
                if(l.Unknown!=null)
                {
                    foreach(var attr in l.Unknown.Attributes())node.SetAttributeValue(attr.Name,attr.Value);
                    foreach(var file in l.Payload!)if(!used.Contains(file.Key))Put(file.Key,file.Value);
                }
                node.SetAttributeValue("name",l.Name);
                node.SetAttributeValue("visibility",l.Visible?"visible":"hidden");
                node.SetAttributeValue("opacity",l.Opacity);
                node.SetAttributeValue("composite-op","svg:"+(l.Mode==BlendMode.Exclusion?"difference":Modes[(int)l.Mode]));
                if(l.Unknown!=null)continue;
                if(l.Mode is BlendMode.Add or BlendMode.Exclusion)node.SetAttributeValue(Pw+"blend",l.Mode.ToString().ToLowerInvariant());
                if(l.Reference)node.SetAttributeValue(Pw+"reference",true);
                if(l.Locked)node.SetAttributeValue(Pw+"locked",true);
                if(l.AlphaLock)node.SetAttributeValue(Pw+"alpha-lock",true);
                if(l.Clipped)node.SetAttributeValue(Pw+"clip",true);
                if(l.Mask is {} m)
                {
                    node.SetAttributeValue(Pw+"mask",FileFor("mask",Encode(i=>0xff000000u|m[i]*0x10101u)));
                    if(l.MaskDisabled)node.SetAttributeValue(Pw+"mask-enabled",false);
                }
                if(l.Kind==LayerKind.Group)node.SetAttributeValue("isolation",l.PassThrough?"auto":"isolate");
                else if(l.IsAdjustment)
                {
                    node.SetAttributeValue("src",FileFor("empty",Encode(_=>0,1,1)));
                    node.SetAttributeValue(Pw+"type","adjustment");
                    string kind=l.Kind==LayerKind.HueSaturation?"hsl":l.Kind.ToString().ToLowerInvariant();
                    var json=JsonSerializer.SerializeToNode(l.Settings,Format)!.AsObject();
                    json["kind"]=kind;
                    node.SetAttributeValue(Pw+"adjust",json.ToJsonString());
                }
                else
                {
                    var raw=l.Encoded??=Encode(i=>l.Pixels[i]);
                    var picture=raw;
                    if(l.Clipped || l.Mask!=null && !l.MaskDisabled)
                    {
                        var basis=layers.TakeWhile(x=>x!=l).LastOrDefault(x=>x.Parent==parent && !x.Clipped && !x.IsAdjustment);
                        if(l.Clipped && basis?.Visible!=true)
                        {
                            node.SetAttributeValue("visibility","hidden");node.SetAttributeValue(Pw+"visible",l.Visible);
                        }
                        picture=Encode(i=>{
                            float factor=l.MaskDisabled?1:(l.Mask?[i]??255)/255f;
                            if(l.Clipped)factor*=basis==null?0:(LayerPixel(basis,i)>>24)/255f*(basis.MaskDisabled?1:(basis.Mask?[i]??255)/255f);
                            return Blending.Write(Blending.Read(l.Pixels[i])*factor);
                        });
                        node.SetAttributeValue(Pw+"pixels",FileFor("pixels",raw));
                        node.SetAttributeValue(Pw+"src-crc",Checksum(picture));
                    }
                    node.SetAttributeValue("src",FileFor("layer",picture));
                    WriteExtension(l,node,picture,FileFor);
                }
                progress?.Invoke(++done*70/layers.Count);
            }
            return stack;
        }
        var xml=new XElement("image",new XAttribute("version","0.0.6"),new XAttribute("w",Width),new XAttribute("h",Height),
            new XAttribute(XNamespace.Xmlns+"pw",Pw),new XAttribute(Pw+"version",1),new XAttribute(Pw+"active",layers.IndexOf(Current)));
        var root=StackXml(null);xml.Add(root);
        if(Paper!=0)root.Add(new XElement("layer",new XAttribute("name","Paper"),new XAttribute(Pw+"type","paper"),
            new XAttribute(Pw+"color",$"#{Paper&255:x2}{(Paper>>8)&255:x2}{(Paper>>16)&255:x2}"),new XAttribute("src",FileFor("paper",Encode(_=>Paper)))));
        Put("stack.xml",System.Text.Encoding.UTF8.GetBytes(xml.ToString(SaveOptions.DisableFormatting)));
        using var merged=new MemoryStream();Png.Write(this,merged,true);Put("mergedimage.png",merged.ToArray());
        double f=Math.Min(1,256d/Math.Max(Width,Height));
        int tw=Math.Max(1,(int)Math.Round(Width*f)),th=Math.Max(1,(int)Math.Round(Height*f));
        Put("Thumbnails/thumbnail.png",Encode(i=>Composite(i%tw*Width/tw,i/tw*Height/th),tw,th));progress?.Invoke(100);
    }

    static partial void WriteExtension(Layer layer,XElement node,byte[] picture,Func<string,byte[],string,string> store);
}
