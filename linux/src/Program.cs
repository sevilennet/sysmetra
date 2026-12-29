using Avalonia;
using SysMetra.Platform;

namespace SysMetra;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Contains("--headless") || args.Contains("--dump")) return Headless.Run(args);

        MigrateOldName();
        var single = new SingleInstance();
        if (single.SignalExisting()) return 0;   // zaten çalışıyor: pencereyi öne getirdik
        App.Instance = single;
        App.StartHidden = args.Contains("--tray");
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    /// <summary>Programın eski adı "Sevilen Monitor" altında kalan dosyaları bir kez taşır.</summary>
    private static void MigrateOldName()
    {
        try
        {
            string Base(string env, params string[] rel) =>
                Environment.GetEnvironmentVariable(env) is { Length: > 0 } x ? x
                    : Path.Combine(rel.Prepend(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)).ToArray());
            var config = Base("XDG_CONFIG_HOME", ".config");
            var state = Base("XDG_STATE_HOME", ".local", "state");
            foreach (var (root, file) in new[] { (config, "settings.json"), (state, "fan-restore.json") })
            {
                var old = Path.Combine(root, "sevilen-monitor", file);
                var now = Path.Combine(root, "sysmetra", file);
                if (!File.Exists(old) || File.Exists(now)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(now)!);
                File.Copy(old, now);
            }
            var oldStart = Path.Combine(config, "autostart", "sevilen-monitor.desktop");
            if (File.Exists(oldStart) && AutoStart.Set(true, out _)) File.Delete(oldStart);
        }
        catch { /* taşıma olmazsa program varsayılan ayarlarla açılır */ }
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace();
}
