using System.Drawing;
using System.Drawing.Imaging;
using System.Text.Json;
using Avalonia;
using WinPenKit;
using WinPenKit.Diagnostics;

namespace Pen.App.Stage1;

public sealed partial class TesterWindow
{
    private byte[] Capture()
    {
        var origin = this.PointToScreen(default);
        var size = PixelSize.FromSize(ClientSize, RenderScaling);
        using var bitmap = new Bitmap(size.Width, size.Height);
        using (var g = Graphics.FromImage(bitmap))
            g.CopyFromScreen(origin.X, origin.Y, 0, 0, bitmap.Size);
        using var bytes = new MemoryStream();
        bitmap.Save(bytes, ImageFormat.Png);
        return bytes.ToArray();
    }

    internal async Task<int> CheckAsync(bool inject,bool speed,bool sustain = false)
    {
        var test = new SelfTest { AppName = "Pen.App.Stage1" };
        var handle = TryGetPlatformHandle()?.Handle ?? 0;
        Topmost=true;
        Activate();
        await Task.Delay(400);
        byte[] last = Capture();
        bool settled = false;
        for (int i = 0; i < 25 && !settled; i++)
        {
            await Task.Delay(100);
            var next = Capture();
            settled = last.AsSpan().SequenceEqual(next);
            last = next;
        }
        if (!settled || !IsActive)
        {
            test.Skip("L0.window", "Window inactive or still changing");
            WriteReport(test, 2);
            return 2;
        }
        test.CheckDpiAwareness();
        test.CheckWindowPlacement(handle);
        test.CheckGestureQuery(handle);
        test.ReportScale(RenderScaling);
        test.Check("L0.session", session.IsRunning && session.Api == InputApi.AvaloniaPointer &&
            api.Value == "Avalonia Pointer", error ?? $"{session.Api}, max {session.MaxPressure}");
        test.Check("L0.layout", canvas.Bounds.Width > 0 && chart.Bounds.Height > 0 &&
            fields.Values.All(v => v.Bounds.Width > 0), $"{canvas.Bounds.Size}, {fields.Count} fields");
        var original = canvas.Bounds;
        var inputBox = api.Children.OfType<Avalonia.Controls.ComboBox>().Single();
        var brushBox = brush.Children.OfType<Avalonia.Controls.ComboBox>().Single();
        bool mapped = true;
        foreach (var kind in Enum.GetValues<Pen.Core.BrushKind>().Reverse())
        {
            brushBox.SelectedItem = kind;
            UpdateLayout();
            mapped &= selected.Kind == kind && canvas.Bounds == original;
        }
        // Each edge snaps independently at fractional display scales.
        bool Fits(double actual, double expected) => Math.Abs(actual - expected) * RenderScaling <= 1.000001;
        test.Check("L0.selectors", mapped && inputBox.ItemCount == 1 && brushBox.ItemCount == 5
            && Fits(inputBox.Bounds.Width, 154) && Fits(brushBox.Bounds.Width, 138)
            && Fits(inputBox.Bounds.Height, 27) && Fits(brushBox.Bounds.Height, 27),
            $"API {inputBox.Bounds.Size}, brush {brushBox.Bounds.Size}, mapped {mapped}");
        string message = status.Text;
        var brushPosition = brush.Bounds;
        status.Text = new string('W', 300);
        UpdateLayout();
        test.Check("L0.status", canvas.Bounds == original && brush.Bounds == brushPosition &&
            status.Bounds.Width > 0 && Fits(status.Bounds.Height, 34), $"inline status {status.Bounds}");
        status.Text = message;
        UpdateLayout();
        bool stable = true;
        foreach (var section in sections)
        {
            section.Toggle();
            UpdateLayout();
            stable &= canvas.Bounds == original;
            section.Toggle();
            UpdateLayout();
        }
        var end = panel.TranslatePoint(new Avalonia.Point(panel.Bounds.Width, panel.Bounds.Height), this);
        test.Check("L0.compact", stable && Math.Abs(api.Bounds.Center.Y - brush.Bounds.Center.Y) < 1
            && Math.Abs(api.Bounds.Center.Y - 20) < 1 && fields.Count == 13 && original.Width >= ClientSize.Width - 265
            && original.Top <= 41 && end is { } corner && corner.Y <= ClientSize.Height,
            $"canvas {original}, dock ends {end}");
        await SurfaceChecks(test, handle);
        // Exercise the presentation with a known packet, independently of hardware.
        var origin = canvas.PointToScreen(default);
        var packet = new PenPoint
        {
            Source = session.Api, DesktopX = origin.X + 17.25, DesktopY = origin.Y + 22.75,
            Pressure = 512, TiltX = 30, Altitude = 60, Twist = 27, Buttons = 1,
            Cursor = PenCursorType.PenTip
        };
        var bounds = canvas.Bounds;
        Accept(packet, Environment.TickCount64);
        ShowPoint(packet);
        UpdateLayout();
        var groups = fields.Values.GroupBy(v => v.Parent).ToArray();
        test.Check("L0.readoutColumns", groups.Length == 3 && groups.All(g =>
            g.Key is Pen.Controls.ReadoutGrid grid && g.All(v =>
                Math.Abs(v.Bounds.Left - g.First().Bounds.Left) <= 1 / RenderScaling &&
                Math.Abs(v.Bounds.Right - grid.Bounds.Width) <= 1 / RenderScaling)),
            $"{fields.Count} fields across {groups.Length} grids");
        test.Check("L0.chart", chart.Samples == data.History && chart.Samples.Last() == .5 &&
            chart.Bounds.Width > 180 && Math.Abs(chart.Bounds.Height - 84) < 1, chart.Bounds.ToString());
        test.Check("L0.readouts", fields["Pressure"].Text == $"{0.5:F4}" &&
            fields["Canvas px"].Text == $"{17.25:F2}, {22.75:F2}" &&
            fields["Buttons"].Text == "1 · tip, barrel 1" &&
            fields["Twist"].Text == $"{27:F1}° · seen" &&
            data.History.Last() == 0.5 && canvas.Bounds == bounds,
            $"constructed packet, canvas {fields["Canvas px"].Text}, pressure {fields["Pressure"].Text}, {fields["Buttons"].Text}");
        await ContactChecks(test,handle);
        Topmost=false;
        if (speed || sustain) Pen.Replay.SustainedInput.EnvironmentInfo(test, RenderScaling);
        if (speed) await SpeedChecks(test);
        if (sustain) await Sustain(test);
        if (inject && test.AllPassed && !await InjectAsync(test, handle))
        {
            WriteReport(test,2);
            return 2;
        }
        int code = test.AllPassed ? 0 : 1;
        WriteReport(test, code);
        return code;
    }

    private static void WriteReport(SelfTest test, int code, string name = "selftest")
    {
        var report = new { exitCode = code, results = test.Format().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries) };
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, name+".json"), JsonSerializer.Serialize(report));
        test.Emit();
    }
}
