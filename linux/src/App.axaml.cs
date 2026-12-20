using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using Avalonia.Threading;
using SevilenMonitor.Platform;
using SevilenMonitor.UI;

namespace SevilenMonitor;

public partial class App : Application
{
    public static bool StartHidden;
    public static SingleInstance Instance;
    private static System.Runtime.InteropServices.PosixSignalRegistration _sigterm, _sigint;
    private MainWindow _main;
    private TrayIcon _tray;
    private NativeMenuItem _openItem, _exitItem;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desk)
        {
            desk.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            LinuxText.Install();
            var cfg = Settings.Load();
            bool hidden = StartHidden || cfg.StartInTray;
            _main = new MainWindow(cfg, hidden);
            CreateTray();
            if (!hidden) _main.Show();
            Instance?.Listen();
            if (Instance != null) Instance.ShowRequested += () => Dispatcher.UIThread.Post(() => _main.ShowFromOutside());
            desk.ShutdownRequested += (_, _) => _main.Shutdown();
            desk.Exit += (_, _) => { _main.Shutdown(); Instance?.Dispose(); };
            AppDomain.CurrentDomain.ProcessExit += (_, _) => _main.Shutdown();
            _sigterm = System.Runtime.InteropServices.PosixSignalRegistration.Create(System.Runtime.InteropServices.PosixSignal.SIGTERM, ctx => { ctx.Cancel = true; Dispatcher.UIThread.Post(Quit); });
            _sigint = System.Runtime.InteropServices.PosixSignalRegistration.Create(System.Runtime.InteropServices.PosixSignal.SIGINT, ctx => { ctx.Cancel = true; Dispatcher.UIThread.Post(Quit); });
        }
        base.OnFrameworkInitializationCompleted();
    }

    private void CreateTray()
    {
        _openItem = new NativeMenuItem(); _openItem.Click += (_, _) => _main.ShowFromOutside();
        _exitItem = new NativeMenuItem(); _exitItem.Click += (_, _) => Quit();
        var menu = new NativeMenu(); menu.Items.Add(_openItem); menu.Items.Add(new NativeMenuItemSeparator()); menu.Items.Add(_exitItem);
        _tray = new TrayIcon
        {
            Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://sevilen-monitor/Assets/icon-256.png"))),
            ToolTipText = "Sevilen Monitor", Menu = menu, IsVisible = true,
        };
        _tray.Clicked += (_, _) => { if (_main.IsVisible) _main.HideToTray(); else _main.ShowFromOutside(); };
        TrayIcon.SetIcons(this, new TrayIcons { _tray });
        RefreshTrayTexts();
    }

    public void RefreshTrayTexts()
    {
        if (_openItem == null) return;
        _openItem.Header = Loc.I["tray_open"];
        _exitItem.Header = Loc.I["tray_exit"];
    }

    public void Quit()
    {
        if (_main != null) { _main.ReallyExit = true; _main.Shutdown(); }
        if (_tray != null) _tray.IsVisible = false;
        Instance?.Dispose();
        (ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();
    }
}
