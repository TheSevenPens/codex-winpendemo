using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;

namespace Pen.ControlGallery;

public sealed class GalleryApp : Application
{
    [STAThread]
    public static int Main(string[] args) => AppBuilder.Configure<GalleryApp>()
        .UseWin32().UseSkia().UseHarfBuzz().StartWithClassicDesktopLifetime(args);

    public override void Initialize() => Styles.Add(new FluentTheme { DensityStyle = DensityStyle.Compact });

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new GalleryWindow();
            desktop.MainWindow = window;
            if (desktop.Args?.Contains("--selftest") == true)
                window.Opened += async (_, _) =>
                {
                    try
                    {
                        await Task.Delay(100);
                        int failures = 0, count = 0;
                        foreach (var result in window.CheckLayouts())
                        {
                            count++;
                            if (result.Error != null)
                            {
                                failures++;
                                Console.WriteLine($"FAIL {result.Page} {result.Width} {result.Theme}: {result.Error}");
                            }
                        }
                        Console.WriteLine($"RESULT {count - failures}/{count} gallery layouts passed at {window.RenderScaling:P0}");
                        desktop.Shutdown(failures == 0 && count > 0 ? 0 : 1);
                    }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine(ex);
                        desktop.Shutdown(1);
                    }
                };
        }
        base.OnFrameworkInitializationCompleted();
    }
}
