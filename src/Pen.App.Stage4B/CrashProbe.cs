using System.Diagnostics;
using Pen.Core;
using WinPenKit.Diagnostics;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    private static string ProbeFolder(string token)=>Path.Combine(Path.GetTempPath(),"PenRecovery-"+Guid.ParseExact(token,"N").ToString("N"));

    internal static int Probe(string token)
    {
        var root=ProbeFolder(token);
        using var writer=new RecoveryStore(root);
        var file=writer.Allocate("first");
        var d=new Document(31,37);
        d.Begin(0x112233,1,false);d.Dab(5,5,4);d.Commit();
        AtomicFile.Write(file,null,s=>d.WriteOra(s));
        AtomicFile.Write(file,AtomicFile.Version(file),s=>{
            s.WriteByte(0x50);s.Flush();
            File.WriteAllText(Path.Combine(root,"ready"),"");
            Thread.Sleep(30000);
            throw new IOException("Crash test timed out.");
        });
        return 1;
    }

    private static async Task CheckCrash(SelfTest test)
    {
        string token=Guid.NewGuid().ToString("N"),root=ProbeFolder(token);
        using var child=System.Diagnostics.Process.Start(new ProcessStartInfo(Environment.ProcessPath!){
            UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,
            ArgumentList={"--recovery-probe",token}
        })!;
        try
        {
            var ready=Path.Combine(root,"ready");
            for(int i=0;i<200 && !child.HasExited && !File.Exists(ready);i++)await Task.Delay(50);
            using var reader=new RecoveryStore(root);
            bool live=File.Exists(ready) && !reader.Candidates().Any();
            if(!child.HasExited)child.Kill(true);
            await child.WaitForExitAsync();
            bool intact=false;
            if(reader.Candidates().SingleOrDefault() is {} file)
            {
                using var input=File.OpenRead(file);
                intact=Document.ReadOra(input,1<<20,[]).Composite(5,5)==0xff112233;
            }
            test.Check("ORA.Crash",live && intact,"only the complete snapshot survives a terminated writer");
        }
        finally
        {
            if(!child.HasExited){child.Kill(true);await child.WaitForExitAsync();}
            if(Directory.Exists(root))Directory.Delete(root,true);
        }
    }
}
