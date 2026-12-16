using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;

namespace Kinema.Studio;

public partial class App : Application
{
    public static string LogPath => Path.Combine(Settings.Folder, "error.log");

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var w = new MainWindow(desktop.Args is { Length: > 0 } a ? a[0] : null);
            desktop.MainWindow = w;
            Dispatcher.UIThread.UnhandledException += (_, e) =>
            {
                Log(e.Exception);
                e.Handled = true;
                _ = Dialogs.Tell(w, "Something went wrong", e.Exception.Message + "\n\nDetails were written to " + LogPath);
            };
        }
        base.OnFrameworkInitializationCompleted();
    }

    public static void Log(Exception ex)
    {
        try { Directory.CreateDirectory(Settings.Folder); File.AppendAllText(LogPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\n\n"); } catch { }
    }
}
