using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;

namespace Pen.App.Stage1;

public sealed class TesterApp : Application
{
    [STAThread]
    public static int Main(string[] args) => AppBuilder.Configure<TesterApp>()
        .UseWin32().With(new Win32PlatformOptions
        {
            // Stage 1 at 225% showed intermittent two-refresh gaps on ANGLE/DXGI.
            // Prefer native OpenGL, retaining the previous path on machines without WGL.
            RenderingMode = args.Contains("--renderer=angle")
                ? [Win32RenderingMode.AngleEgl, Win32RenderingMode.Software]
                : [Win32RenderingMode.Wgl, Win32RenderingMode.AngleEgl, Win32RenderingMode.Software],
            CompositionMode = [Win32CompositionMode.LowLatencyDxgiSwapChain,
                Win32CompositionMode.DirectComposition,Win32CompositionMode.RedirectionSurface]
        }).UseSkia().UseHarfBuzz().StartWithClassicDesktopLifetime(args);

    public override void Initialize() => Styles.Add(new FluentTheme { DensityStyle = DensityStyle.Compact });

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new TesterWindow();
            desktop.MainWindow = window;
            var args = desktop.Args ?? [];
            int replay = Array.IndexOf(args,"--replay");
            if (replay >= 0)
                window.Opened += async (_, _) => desktop.Shutdown(await window.ReplayAsync(args.ElementAtOrDefault(replay+1)));
            else if (args.Contains("--selftest"))
                window.Opened += async (_, _) => desktop.Shutdown(await window.CheckAsync(args.Contains("--inject"),args.Contains("--speed"),args.Contains("--sustain")));
        }
        base.OnFrameworkInitializationCompleted();
    }
}
