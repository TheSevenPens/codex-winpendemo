using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;

namespace Pen.App.Stage1;

public sealed class TesterApp : Application
{
    [STAThread]
    public static int Main(string[] args) => AppBuilder.Configure<TesterApp>()
        .UseWin32().UseSkia().UseHarfBuzz().StartWithClassicDesktopLifetime(args);

    public override void Initialize() => Styles.Add(new FluentTheme());

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new TesterWindow();
            desktop.MainWindow = window;
            if (desktop.Args?.Contains("--selftest") == true)
                window.Opened += async (_, _) => desktop.Shutdown(await window.CheckAsync());
        }
        base.OnFrameworkInitializationCompleted();
    }
}
