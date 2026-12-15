using System.Buffers.Binary;
using System.IO.Compression;

namespace Pen.Core;

public static partial class Png
{
    internal static uint Crc(ReadOnlySpan<byte> data)
    {
        uint crc=uint.MaxValue;
        foreach(byte b in data)crc=Table[(crc^b)&255]^(crc>>8);
        return ~crc;
    }

    public static (int W,int H,uint[] Pixels) Read(byte[] png,long maxPixels)
    {
        var bytes=png.AsSpan();
        if(!bytes.StartsWith((ReadOnlySpan<byte>)[137,80,78,71,13,10,26,10]))throw new InvalidDataException("Bad PNG signature.");
        int w=0,h=0,n=0;
        using var data=new MemoryStream();
        for(int i=8;;)
        {
            if(i>bytes.Length-12)throw new InvalidDataException("Truncated PNG.");
            int len=BinaryPrimitives.ReadInt32BigEndian(bytes[i..]);
            if(len<0 || len>bytes.Length-i-12)throw new InvalidDataException("Invalid PNG length.");
            var type=bytes.Slice(i+4,4);var payload=bytes.Slice(i+8,len);
            if(Crc(bytes.Slice(i+4,len+4))!=BinaryPrimitives.ReadUInt32BigEndian(bytes[(i+8+len)..]))
                throw new InvalidDataException("Damaged PNG chunk.");
            if(type.SequenceEqual("IHDR"u8))
            {
                if(i!=8 || len!=13 || payload[8]!=8 || payload[10]!=0 || payload[11]!=0 || payload[12]!=0)
                    throw new InvalidDataException("Only noninterlaced 8-bit PNG layers are supported.");
                n=payload[9] switch{0=>1,2=>3,4=>2,6=>4,_=>throw new InvalidDataException("Convert palette layers to RGBA first.")};
                w=BinaryPrimitives.ReadInt32BigEndian(payload);h=BinaryPrimitives.ReadInt32BigEndian(payload[4..]);
                if(w is <1 or >16384 || h is <1 or >16384 || (long)w*h>maxPixels)throw new InvalidDataException("PNG exceeds memory limit.");
            }
            else if(type.SequenceEqual("IDAT"u8))data.Write(payload);
            else if(type.SequenceEqual("IEND"u8))break;
            else if(type.SequenceEqual("tRNS"u8) || (type[0]&32)==0)throw new InvalidDataException("Unsupported PNG chunk.");
            i+=len+12;
        }
        if(n==0)throw new InvalidDataException("Missing PNG header.");
        data.Position=0;
        using var z=new ZLibStream(data,CompressionMode.Decompress);
        var pixels=new uint[w*h];
        byte[] row=new byte[w*n+n],prior=new byte[row.Length];
        static int Paeth(int a,int b,int c)
        {
            var x=Math.Abs(b-c);var y=Math.Abs(a-c);var d=Math.Abs(a+b-2*c);
            return x<=y && x<=d?a:y<=d?b:c;
        }
        for(int y=0;y<h;y++)
        {
            int filter=z.ReadByte();
            z.ReadExactly(row.AsSpan(n));
            for(int j=n;j<row.Length;j++)
            {
                int a=row[j-n],b=prior[j],c=prior[j-n];
                row[j]+=(byte)(filter switch{0=>0,1=>a,2=>b,3=>(a+b)/2,4=>Paeth(a,b,c),_=>throw new InvalidDataException("Bad PNG filter.")});
            }
            for(int x=0;x<w;x++)
            {
                int j=(x+1)*n;
                uint alpha=n is 2 or 4?row[j+n-1]:255u;
                uint Channel(int k)=>(row[n<3?j:j+k]*alpha+127)/255;
                pixels[y*w+x]=Channel(0)|(Channel(1)<<8)|(Channel(2)<<16)|(alpha<<24);
            }
            (prior,row)=(row,prior);
        }
        if(z.ReadByte()!=-1)throw new InvalidDataException("Long PNG stream.");
        return(w,h,pixels);
    }
}
