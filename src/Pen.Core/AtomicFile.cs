namespace Pen.Core;

public static class AtomicFile
{
    public readonly record struct Stamp(long Length,long Modified);
    public static Stamp? Version(string path)
    {
        var f=new FileInfo(path);
        return f.Exists?new(f.Length,f.LastWriteTimeUtc.Ticks):null;
    }
    public static void Write(string path,Stamp? expected,Action<Stream> write)
    {
        var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                write(stream);stream.Flush(true);
#if FAULTS
                if(Faults.Has("ignore-conflict"))expected=Version(path);
#endif
            }
            if(Version(path)!=expected)throw new IOException("File changed on disk. Use Save as to keep both versions.");
            if(expected==null)File.Move(temp,path);
            else File.Replace(temp,path,null);
        }
        finally {if(File.Exists(temp))File.Delete(temp);}
    }
}
