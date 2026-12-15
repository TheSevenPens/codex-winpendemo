using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;

namespace Pen.App.Stage2B;

public sealed class PainterApp : Application
{
    [STAThread]
    public static int Main(string[] args)
    {
#if STAGE4B
        if(args is ["--recovery-probe",var token])return PainterWindow.Probe(token);
#endif
        return AppBuilder.Configure<PainterApp>()
        .UseWin32().With(new Win32PlatformOptions
        {
            RenderingMode = args.Contains("--renderer=angle")
                ? [Win32RenderingMode.AngleEgl, Win32RenderingMode.Software]
                : [Win32RenderingMode.Wgl, Win32RenderingMode.AngleEgl, Win32RenderingMode.Software],
            CompositionMode=[Win32CompositionMode.LowLatencyDxgiSwapChain,Win32CompositionMode.DirectComposition,Win32CompositionMode.RedirectionSurface]
        })
        // Keep 4000 x 3000 canvas textures, filtering levels and window surfaces
        // resident together. The default cache is smaller than one full canvas.
        .With(new SkiaOptions { MaxGpuResourceSizeBytes = 128L * 1024 * 1024 })
        .UseSkia().UseHarfBuzz().StartWithClassicDesktopLifetime(args);
    }

    public override void Initialize() => Styles.Add(new FluentTheme { DensityStyle=DensityStyle.Compact });

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var args=desktop.Args??[];
            var window=new PainterWindow(args.Any(a => !a.StartsWith("--renderer=")));
            desktop.MainWindow=window;
            if(args.Contains("--selftest") || args.Contains("--replay"))
                window.Opened+=async (_,_)=>desktop.Shutdown(await window.Check(args));
        }
        base.OnFrameworkInitializationCompleted();
    }
}
