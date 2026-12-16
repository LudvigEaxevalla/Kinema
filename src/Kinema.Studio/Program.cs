using Avalonia;

namespace Kinema.Studio;

static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // on Linux one program is both the editor and the command line
        if (args is ["render" or "check" or "help" or "--help" or "-h", ..]) return Kinema.Scripting.CommandLine.Run(args);
        AppDomain.CurrentDomain.UnhandledException += (_, a) => { if (a.ExceptionObject is Exception ex) App.Log(ex); };
        TaskScheduler.UnobservedTaskException += (_, a) => { App.Log(a.Exception); a.SetObserved(); };
        try { return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args); }
        catch (Exception ex)
        {
            App.Log(ex);
            Console.Error.WriteLine("Kinema Studio could not start: " + ex.Message + "\nDetails were written to " + App.LogPath);
            return 1;
        }
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont();
}
