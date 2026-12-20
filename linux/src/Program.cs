using Avalonia;
using SevilenMonitor.Platform;

namespace SevilenMonitor;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Contains("--headless") || args.Contains("--dump")) return Headless.Run(args);

        var single = new SingleInstance();
        if (single.SignalExisting()) return 0;   // zaten çalışıyor: pencereyi öne getirdik
        App.Instance = single;
        App.StartHidden = args.Contains("--tray");
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace();
}
