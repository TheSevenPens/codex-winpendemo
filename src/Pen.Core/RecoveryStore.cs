namespace Pen.Core;

public sealed class RecoveryStore:IDisposable
{
    private readonly string root,folder;
    private readonly FileStream owner;
    public RecoveryStore(string root)
    {
        this.root=root;
        folder=Path.Combine(root,Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        owner=new FileStream(Path.Combine(folder,"owner.lock"),FileMode.CreateNew,FileAccess.Write,FileShare.None);
    }

    public string Allocate(string title)
    {
        var safe=new string(title.Where(c=>!Path.GetInvalidFileNameChars().Contains(c)).Take(70).ToArray());
        return Path.Combine(folder,Guid.NewGuid().ToString("N")+"-"+safe+".ora");
    }

    public IEnumerable<string> Candidates()
    {
        foreach(var dir in Directory.EnumerateDirectories(root))
        {
            if(dir==folder || !Guid.TryParseExact(Path.GetFileName(dir),"N",out _) || (File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)continue;
            var file=Path.Combine(dir,"owner.lock");
            try {using var guard=new FileStream(file,FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);}
            catch(IOException){continue;}
            foreach(var p in Directory.EnumerateFiles(dir,"*.ora"))yield return p;
        }
    }
    public void Dispose()
    {
        owner.Dispose();
        if(!Directory.EnumerateFiles(folder).Any(f=>!f.EndsWith("owner.lock")))
        {
            File.Delete(Path.Combine(folder,"owner.lock"));Directory.Delete(folder);
        }
    }
}
