using System.Runtime.InteropServices;
using Avalonia;
using Pen.Core;
using WinPenKit;
using WinPenKit.Diagnostics;

namespace Pen.App.Stage1;

public sealed partial class TesterWindow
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

    private async Task ContactChecks(SelfTest test,nint hwnd)
    {
        replaying = true;
        ClearInk();
        stream.Reset();
        Sample Feed(double x, uint pressure, uint button = 0)
        {
            var origin = canvas.PointToScreen(default);
            Accept(new PenPoint { DesktopX = origin.X+x, DesktopY = origin.Y+70.25, Pressure = pressure,
                Buttons = button, Source = session.Api, Cursor = PenCursorType.PenTip },Environment.TickCount64);
            return data.Latest;
        }
        var old = Position;
        var pixel = Feed(43.75,0);
        Position = new(old.X+37,old.Y+23);
        await Task.Delay(160);
        test.Check("WI3", Position == new PixelPoint(old.X+37,old.Y+23) && Feed(43.75,0)==pixel,"move by 37,23 device px");
        Position = old;
        await Task.Delay(160);
        int dock = canvas.Paper.Width+10;
        Feed(dock,512);
        Feed(10,512);
        bool ignored = !canvas.Ink.Active;
        Feed(10,0);
        Feed(10,512);
        Feed(dock,512);
        Feed(dock,0);
        test.Check("WI4",ignored && !canvas.Ink.Active && canvas.Paper[canvas.Paper.Width-1,70].W>0,
            "dock start ignored, canvas stroke reaches last column");
        foreach (int x in new[] {20,dock})
        {
            var origin = canvas.PointToScreen(default);
            int xy = ((origin.Y+70)<<16) | ((origin.X+x)&65535);
            test.Check("WI6."+x,SendMessageW(hwnd,TabletGestures.QueryMessage,0,xy)==TabletGestures.Default,"gesture suppression");
        }
        ClearInk();
        Feed(20,512);
        Present();
        CancelInk();
        test.Check("I6",canvas.Paper[20,70].W==0 && !canvas.Ink.Active,"discard preview");
        stream.Reset();
        Feed(30,512);
        Feed(30,0);
        test.Check("I7",canvas.Paper[30,70].W>0,"draw after reset");
        selected = new(BrushKind.Rotation);
        Feed(20,0);
        bool visible = canvas.Outline!=null;
        HideOutline();
        test.Check("I11",visible && canvas.Outline==null,"hover outline removed");
        selected = new();
        ClearInk();
        Present();
        replaying = false;
    }

    private async Task<bool> InjectAsync(SelfTest test,nint hwnd)
    {
        Activate();
        status.Text = "Synthetic pen test";
        Console.WriteLine("Starting synthetic pen test in the foreground tester");
        await Task.Delay(350);
        var origin = canvas.PointToScreen(default);
        int vx = GetSystemMetrics(76), vy = GetSystemMetrics(77);
        if (!Environment.Is64BitProcess || GetForegroundWindow()!=hwnd)
        {
            test.Skip("injection","requires foreground x64 tester");
            return false;
        }
        nint device = CreateSyntheticPointerDevice(3,1,3);
        if (device==0) { test.Skip("injection",$"device error {Marshal.GetLastWin32Error()}"); return false; }
        try
        {
            stream.Reset();
            received = [];
            // Windows maps integer injection coordinates through a HIMETRIC grid.
            // Probe hover axes first, then test a different path of representable targets.
            bool Send(int localX,int localY,int i)
            {
                int x = origin.X+localX, y = origin.Y+localY;
                var packet = new PointerPacket
                {
                    Type=3, Kind=3, X=x-vx, Y=y-vy, Mask=15, Rotation=30, TiltX=25,
                    Pressure=i<0 || i==109 ? 0u : (uint)(120+7*i),
                    Flags = 0x2002u | (i<0 ? 0x20000u : i==0 ? 0x10004u : i==109 ? 0x40000u : 0x20004u)
                };
                if (GetForegroundWindow()!=hwnd || WindowFromPoint(((long)y<<32)|(uint)x)!=hwnd ||
                    canvas.PointToScreen(default)!=origin || !IsActive)
                {
                    test.Skip("injection",$"foreground or target changed before packet {i}");
                    return false;
                }
                if (!InjectSyntheticPointerInput(device,ref packet,1))
                {
                    test.Skip("injection",$"packet {i}, error {Marshal.GetLastWin32Error()}");
                    return false;
                }
                return true;
            }
            for (int i=0; i<160; i++)
            {
                if (!Send(80+i*2,100+i,-1)) return false;
                await Task.Delay(9);
            }
            await Task.Delay(100);
            int[] GridAxis(IEnumerable<double> values) => values.Where(v=>Math.Abs(v-Math.Round(v))<.007)
                .Select(v=>(int)Math.Round(v)).Distinct().Order().ToArray();
            int[] xs = GridAxis(received.Select(p=>p.X)), ys = GridAxis(received.Select(p=>p.Y));
            if (xs.Length<11 || ys.Length<10)
            {
                test.Skip("I1",$"insufficient representable axes {xs.Length} x {ys.Length} from {received.Count}");
                return false;
            }
            var targets = Enumerable.Range(0,110).Select(k=>
            {
                int i = Math.Min(108,k);
                return (X:xs[i/11%2==0 ? i%11 : 10-i%11], Y:ys[i/11]);
            }).ToArray();
            received.Clear();
            for (int i=0; i<110; i++)
            {
                if (!Send(targets[i].X,targets[i].Y,i)) return false;
                await Task.Delay(16);
            }
            await Task.Delay(160);
            if (GetForegroundWindow()!=hwnd) { test.Skip("injection","lost focus"); return false; }
            var contact = received.SkipWhile(p=>p.Phase==Phase.Hover).Where(p=>p.Phase!=Phase.Hover).ToArray();
            File.WriteAllLines(Path.Combine(AppContext.BaseDirectory,"injected.csv"),contact.Select(p=>$"{p.X:R},{p.Y:R},{p.Pressure:R}"));
            double error = contact.Zip(targets,(p,t)=>double.Hypot(p.X-t.X,p.Y-t.Y)).DefaultIfEmpty(999).Max();
            test.Check("I1",contact.Length==110 && error<=.01,$"{contact.Length} packets on calibrated integer grid, max error {error:F5}, first {contact.FirstOrDefault()} last {contact.LastOrDefault()}");
            var expected = new Ink(new(canvas.Paper.Width,canvas.Paper.Height));
            foreach (var sample in contact) expected.Feed(sample);
            test.Check("I2",contact.Length>0 && canvas.Paper.Pixels.Any(p=>p.W>0) &&
                expected.Display.Pixels.AsSpan().SequenceEqual(canvas.Paper.Pixels),"live versus core");
            return true;
        }
        finally
        {
            DestroySyntheticPointerDevice(device);
            received = null;
        }
    }
}
