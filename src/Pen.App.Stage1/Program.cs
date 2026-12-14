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
            var args = desktop.Args ?? [];
            int replay = Array.IndexOf(args,"--replay");
            if (replay >= 0)
                window.Opened += async (_, _) => desktop.Shutdown(await window.ReplayAsync(args.ElementAtOrDefault(replay+1)));
            else if (args.Contains("--selftest"))
                window.Opened += async (_, _) => desktop.Shutdown(await window.CheckAsync(args.Contains("--inject")));
        }
        base.OnFrameworkInitializationCompleted();
    }
}
