namespace Pen.Core;

public sealed partial class Document
{
    // A separable max/min filter. Outside pixels do not create a barrier
    // along the page edge when closing gaps.
    private byte[] BoxExtrema(byte[] data,int r,bool min)
    {
        var temp=new byte[data.Length];
        for(int pass=0;pass<2;pass++)
        {
            int w=pass==0?Width:Height,h=pass==0?Height:Width;
            var output=pass==0?temp:new byte[data.Length];
            Parallel.For(0,h,y=>{
                var queue=new int[w];
                int head=0,tail=0,row=y*w;
                for(int x=0;x<w+r;x++)
                {
                    if(x<w)
                    {
                        while(head<tail && (min?data[queue[tail-1]]>=data[row+x]:data[queue[tail-1]]<=data[row+x]))tail--;
                        queue[tail++]=row+x;
                    }
                    if(queue[head]<row+x-2*r)head++;
                    if(x>=r)output[(x-r)*h+y]=data[queue[head]];
                }
            });
            data=output;
        }
        return data;
    }

    public byte[] Flood(int x,int y,int tolerance=0,bool contiguous=true,bool visible=false,int gaps=0,int expand=0,bool smooth=false,bool[]? walls=null)
    {
        var match=new byte[Width*Height];
        if((uint)x>=Width || (uint)y>=Height)return match;
        int seed=y*Width+x;
        uint Source(int i)=>visible?Composite(i%Width,i/Width):PaintingMask?ReadTarget(i):LayerPixel(Current,i);
        uint sample=Source(seed);
        int barrier=0;
        Parallel.For(0,Height,row=>{
            bool blocked=false;
            for(int i=row*Width;i<(row+1)*Width;i++)
            {
                uint pixel=Source(i);
                bool same=pixel==sample;
                if(!same && tolerance>0)
                {
                    same=true;
                    for(int n=0;n<32;n+=8)
                        if(Math.Abs((int)(byte)(sample>>n)-(byte)(pixel>>n))>tolerance){same=false;break;}
                }
                if(same && walls?[i]!=true)match[i]=255;else blocked=true;
            }
            if(blocked)Interlocked.Exchange(ref barrier,1);
        });
        if(barrier==0)return match;
        byte[] result=match;
        if(contiguous)
        {
#if FAULTS
            if(Faults.Has("leaky-fill"))gaps=0;
#endif
            int r=(gaps+1)/2;
            var open=r==0?match:BoxExtrema(match,r,true);
            if(open[seed]==0)
            {
                int best=int.MaxValue;
                for(int j=Math.Max(0,y-r);j<=Math.Min(Height-1,y+r);j++)
                for(int i=Math.Max(0,x-r);i<=Math.Min(Width-1,x+r);i++)
                {
                    int d=(i-x)*(i-x)+(j-y)*(j-y);
                    if(open[j*Width+i]!=0 && d<best){seed=j*Width+i;best=d;}
                }
                if(best==int.MaxValue){open=match;r=0;}
            }
            result=new byte[match.Length];
            var pending=new Stack<int>();pending.Push(seed);
            bool Available(int i)=>open[i]!=0 && result[i]==0;
            while(pending.TryPop(out int p))
            {
                if(!Available(p))continue;
                int row=p/Width*Width;
                while(p>row && Available(p-1))p--;
                bool above=false,below=false;
                for(;p<row+Width && Available(p);p++)
                {
                    result[p]=255;
                    bool up=p>=Width && Available(p-Width),down=p+Width<match.Length && Available(p+Width);
                    if(up && !above)pending.Push(p-Width);
                    if(down && !below)pending.Push(p+Width);
                    above=up;below=down;
                }
            }
            if(r>0)
            {
                result=BoxExtrema(result,r,false);
                for(int i=0;i<result.Length;i++)result[i]&=match[i];
            }
        }
        if(expand>0)result=expand==1?BoxExtrema(result,1,false):Spread(result,Math.Min(expand,4),false,false);
        if(!smooth)return result;
        var edge=result.ToArray();
        Parallel.For(1,Math.Max(1,Height-1),j=>{
            for(int i=j*Width+1;i<(j+1)*Width-1;i++)
            {
                int sum=result[i-1]+result[i+1]+result[i-Width]+result[i+Width];
                if(sum==510)edge[i]=result[i]==0?(byte)64:(byte)191;
            }
        });
        return edge;
    }

    public bool Fill(int x,int y,uint rgb,int tolerance=0,bool visible=false,int gaps=4,int expand=0,bool smooth=true)
    {
        if(Current.Vector && !PaintingMask || !CanEditPixels || (uint)x>=Width || (uint)y>=Height)return false;
        Cancel();
        return ApplyColor(Flood(x,y,tolerance,true,visible,gaps,expand,smooth),rgb,false);
    }
}
