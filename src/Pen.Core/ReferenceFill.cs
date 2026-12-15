namespace Pen.Core;

public sealed partial class Document
{
    public bool ReferenceFill(int x,int y,uint color,int tolerance,bool visible,bool references,bool paths,bool include,int gaps,int expand,bool smooth)
    {
        if(!CanEditPixels || Current.Vector && !PaintingMask || (uint)x>=Width || (uint)y>=Height)return false;
        if(!references && !paths)return Fill(x,y,color,tolerance,visible,gaps,expand,smooth);
        var list=layers.Where(l=>l.IsVisible && (references?l.Reference:visible || l==Current)).ToArray();
        if(list.Length==0)return false;
        var source=new Document(Width,Height,initialLayers:1);
        var image=source.Current.Pixels;
        var wall=new bool[image.Length];
        foreach(var l in list)
        {
            if(paths && l.Strokes is {} lines)
            {
                foreach(var s in lines)
                {
                    var pts=s.Points;
                    for(int i=0;i<pts.Length;i++)
                    {
                        var a=pts[Math.Max(0,i-1)];var b=pts[i];
                        int count=Math.Clamp((int)Math.Ceiling(a.Distance(b)*2),1,65536);
                        for(int j=0;j<=count;j++)
                        {
                            var p=a.Lerp(b,(double)j/count);
                            if(p.X>=0 && p.Y>=0 && p.X<Width && p.Y<Height)wall[(int)p.Y*Width+(int)p.X]=true;
                        }
                    }
                }
            }
            else if(!l.IsAdjustment)
            {
                Parallel.For(0,Height,row=>{
                    for(int i=row*Width;i<(row+1)*Width;i++)
                    {
                        float strength=(float)l.Opacity*(l.MaskDisabled?1:(l.Mask?[i]??255)/255f);
                        image[i]=Blending.Write(Blending.Over(Blending.Read(image[i]),Blending.Read(LayerPixel(l,i)),strength,l.Mode));
                    }
                });
            }
        }
        if(wall[y*Width+x])return false;
        #if FAULTS
        if(Faults.Has("no-path-wall"))Array.Clear(wall);
#endif
        var area=source.Flood(x,y,tolerance,true,false,gaps,paths?0:expand,smooth && !paths,wall);
        if(include && paths)
        {
            var copy=area.ToArray();
            for(int i=0;i<wall.Length;i++)
                if(wall[i] && (i%Width>0 && copy[i-1]>0 || i%Width<Width-1 && copy[i+1]>0 || i>=Width && copy[i-Width]>0 || i+Width<wall.Length && copy[i+Width]>0))area[i]=255;
        }
        return ApplyColor(area,color,false);
    }
}
