using System.Buffers.Binary;
using System.IO.Compression;

namespace Pen.Core;

public static partial class Png
{
    private static readonly uint[] Table=Enumerable.Range(0,256).Select(index=>
    {
        uint n=(uint)index;
        for(int bit=0;bit<8;bit++) n=(n>>1)^((n&1)==0?0:0xedb88320u);
        return n;
    }).ToArray();

    private static void Chunk(Stream output,ReadOnlySpan<byte> type,ReadOnlySpan<byte> data)
    {
        Span<byte> number=stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number,data.Length);
        output.Write(number);output.Write(type);output.Write(data);
        uint crc=uint.MaxValue;
        foreach(byte b in type) crc=Table[(crc^b)&255]^(crc>>8);
        foreach(byte b in data) crc=Table[(crc^b)&255]^(crc>>8);
        BinaryPrimitives.WriteUInt32BigEndian(number,~crc);
        output.Write(number);
    }

    public static void Write(Document d,Stream output,bool paper)
        =>WritePixels(d.Width,d.Height,output,(x,y)=>d.Composite(x,y,paper));

    public static void WritePixels(int width,int height,Stream output,Func<int,int,uint> pixel)
    {
        output.Write([137,80,78,71,13,10,26,10]);
        var header=new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header,width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4),height);
        header[8]=8;header[9]=6;
        Chunk(output,"IHDR"u8,header);
        var row=new byte[1+width*4];
        using var memory=new MemoryStream();
        using(var z=new ZLibStream(memory,CompressionLevel.Fastest,true))
        for(int y=0;y<height;y++)
        {
            for(int x=0;x<width;x++)
            {
                uint p=pixel(x,y),a=p>>24;
#if FAULTS
                if(Faults.Has("stale-png")) p=a=0;
#endif
                int k=1+4*x;
                row[k+3]=(byte)a;
                for(int i=0;i<3;i++)
                    row[k+i]=a==0?(byte)0:(byte)Math.Min(255,(((p>>(i*8))&255)*255+a/2)/a);
            }
            z.Write(row);
        }
        Chunk(output,"IDAT"u8,memory.GetBuffer().AsSpan(0,(int)memory.Length));
        Chunk(output,"IEND"u8,[]);
    }
}
