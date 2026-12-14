using Avalonia;
using Pen.Interaction;
using Pen.Replay;
using Pen.Core;
using System.Diagnostics;
using System.Runtime.InteropServices;
using WinPenKit;
using WinPenKit.Diagnostics;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    [DllImport("user32")] private static extern nint GetForegroundWindow();
    [DllImport("user32")] private static extern nint WindowFromPoint(long xy);
    [DllImport("user32")] private static extern int GetSystemMetrics(int index);
    [DllImport("user32")] private static extern nint SendMessageW(nint hwnd,uint message,nint w,nint l);
    [DllImport("user32",SetLastError=true)] private static extern nint CreateSyntheticPointerDevice(uint type,uint count,uint mode);
    [DllImport("user32",SetLastError=true)] private static extern bool InjectSyntheticPointerInput(nint device,ref PointerPacket packet,uint count);
    [DllImport("user32")] private static extern void DestroySyntheticPointerDevice(nint device);

    [StructLayout(LayoutKind.Explicit,Size=152)]
    private struct PointerPacket
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public uint Kind;
        [FieldOffset(20)] public uint Flags;
        [FieldOffset(40)] public int X;
        [FieldOffset(44)] public int Y;
        [FieldOffset(104)] public uint PenFlags;
        [FieldOffset(108)] public uint Mask;
        [FieldOffset(112)] public uint Pressure;
        [FieldOffset(116)] public uint Rotation;
        [FieldOffset(120)] public int TiltX;
    }


    private List<Sample>? packets;

    private async Task<bool> Inject(SelfTest test,nint hwnd)
    {
        Activate();
        notice.Text="Synthetic pen test";
        Console.WriteLine("Starting foreground-only synthetic input");
        await Task.Delay(350);
        if(GetForegroundWindow()!=hwnd || !Environment.Is64BitProcess) return false;
        nint device=CreateSyntheticPointerDevice(3,1,3);
        if(device==0) return false;
        try
        {
            Navigate("fit");
            board.View.Set(board.W/2,board.H/2,2.5,30,true);
            board.Refresh();
            var origin=board.PointToScreen(default);
            int vx=GetSystemMetrics(76),vy=GetSystemMetrics(77);
            packets=[];
            stream.Reset();
            int x0=origin.X+(int)(board.W/2)-110,y=origin.Y+(int)(board.H/2);
            for(int i=0;i<110;i++)
            {
                int x=x0+2*Math.Min(i,108);
                var packet=new PointerPacket { Type=3,Kind=3,X=x-vx,Y=y-vy,Mask=15,TiltX=45,
                    Pressure=i==109?0u:850u,Flags=0x2002u|(i==0?0x10004u:i==109?0x40000u:0x20004u) };
                if(GetForegroundWindow()!=hwnd || !IsActive || board.PointToScreen(default)!=origin ||
                    WindowFromPoint(((long)y<<32)|(uint)x)!=hwnd || !InjectSyntheticPointerInput(device,ref packet,1)) return false;
                await Task.Delay(17);
            }
            await Task.Delay(150);
            if(GetForegroundWindow()!=hwnd) return false;
            var actual=packets.Where(s=>s.Phase!=Phase.Hover).ToArray();
            double error=actual.Select((s,i)=>{
                var p=board.View.Map(s.X,s.Y);
                return double.Hypot(p.X+origin.X-x0-2*Math.Min(i,108),p.Y+origin.Y-y);
            }).DefaultIfEmpty(999).Max();
            test.Check("V7.inject",actual.Length==110 && error<.1 && !Doc.Active,
                $"{actual.Length} samples through 250%, 30 degrees, horizontal mirror, screen error {error:F4} px");
            return true;
        }
        finally { packets=null;DestroySyntheticPointerDevice(device); }
    }

    private async Task Playback(SelfTest test,string? file)
    {
        var directory=Path.Combine(AppContext.BaseDirectory,"recordings");
        string[] paths=file==null ? Directory.GetFiles(directory).Where(f=>f.EndsWith(".csv") || f.EndsWith(".json")).ToArray() : [file];
        var direct=new Painter(new Document());
        var origin=board.PointToScreen(default);
        Navigate("fit");
        foreach(var path in paths)
        {
            var trace=Recording.Load(path);
            var points=trace.Fit((int)board.W,(int)board.H);
            var other=new PenStream();
            stream.Reset();
            int i=0;
            var clock=Stopwatch.StartNew();
            while(i<points.Length)
            {
                long wait=points[i].TimestampMicroseconds-clock.Elapsed.Ticks/10;
                if(wait>0) await Task.Delay((int)Math.Ceiling(wait/1000d));
                await NextFrame();
                long now=clock.Elapsed.Ticks/10;
                while(i<points.Length && points[i].TimestampMicroseconds<=now)
                {
                    var p=points[i++];
                    var desktop=p with {DesktopX=origin.X+p.DesktopX,DesktopY=origin.Y+p.DesktopY};
                    Receive(desktop,trace.Maximum);
                    direct.Feed(board.View.Transform(other.Convert(p,trace.Maximum,desktop.DesktopX-origin.X,desktop.DesktopY-origin.Y)));
                }
                Flush();
            }
            test.Check("WA3."+Path.GetFileName(path),Doc.Current.Pixels.AsSpan().SequenceEqual(direct.Document.Current.Pixels)
                && Doc.Current.Pixels.Any(p=>p!=0),$"{i} packets, {Doc.Count} edits");
        }
        SaveImage(Path.Combine(AppContext.BaseDirectory,"replay.png"),true);
    }

    private void SaveImage(string file,bool paper)
    {
        using var image=new System.Drawing.Bitmap(Doc.Width,Doc.Height);
        var data=image.LockBits(new(0,0,Doc.Width,Doc.Height),System.Drawing.Imaging.ImageLockMode.WriteOnly,
            System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        var row=new int[Doc.Width];
        for(int y=0;y<Doc.Height;y++)
        {
            for(int x=0;x<Doc.Width;x++)
            {
                uint p=Doc.Composite(x,y,paper);
                row[x]=(int)((p&0xff00ff00)|((p&255)<<16)|((p>>16)&255));
            }
            Marshal.Copy(row,0,data.Scan0+y*data.Stride,row.Length);
        }
        image.UnlockBits(data);
        image.Save(file,System.Drawing.Imaging.ImageFormat.Png);
    }
}
