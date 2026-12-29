using System.Threading;
using System.Windows;

namespace SysMetra;

public partial class App : Application
{
    private Mutex _single;
    private EventWaitHandle _show;

    /// <summary>
    /// Tek örnek: iki kopya aynı anda ekranlara yazarsa çakışır (ör. otomatik başlatma + elle açış).
    /// Geliştirme/test için "--multi" parametresi bu denetimi atlar.
    /// </summary>
    protected override void OnStartup(StartupEventArgs e)
    {
        bool multi = e.Args.Contains("--multi");
        if (!multi)
        {
            _single = new Mutex(true, @"Global\SysMetra.SingleInstance", out bool created);
            if (!created)
            {
                // Zaten çalışıyor: ikinci kopya açılmaz, çalışan kopyadan pencereyi göstermesi istenir (tepsiden çıkar).
                try { using var ev = EventWaitHandle.OpenExisting(@"Global\SysMetra.Show"); ev.Set(); } catch { }
                Shutdown(); return;
            }
            _show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Global\SysMetra.Show");
            var th = new Thread(() =>
            {
                while (_show.WaitOne())
                    Dispatcher.BeginInvoke(new Action(() => (MainWindow as MainWindow)?.ShowFromOutside()));
            }) { IsBackground = true, Name = "show-signal" };
            th.Start();
        }
        // Eski ad (Sevilen Monitor) altındaki ayarlar bir kez taşınır
        try
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string old = System.IO.Path.Combine(appData, "SevilenMonitor", "settings.json");
            string now = System.IO.Path.Combine(appData, "SysMetra", "settings.json");
            if (System.IO.File.Exists(old) && !System.IO.File.Exists(now))
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(now));
                System.IO.File.Copy(old, now);
            }
        }
        catch { }
        // Arka plan animasyonları 15 kare/sn ile sınırlı (çok yavaş sürüklenen ışıklar için yeterli): GPU/CPU yükünü düşük tutar
        System.Windows.Media.Animation.Timeline.DesiredFrameRateProperty.OverrideMetadata(
            typeof(System.Windows.Media.Animation.Timeline), new FrameworkPropertyMetadata(15));
        // Beklenmeyen hata programı sessizce düşürmesin: günlüğe yaz, çalışmaya devam et
        DispatcherUnhandledException += (_, ex) =>
        {
            try
            {
                var dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SysMetra");
                System.IO.Directory.CreateDirectory(dir);
                System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "error.log"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex.Exception}\r\n\r\n");
            }
            catch { }
            ex.Handled = true;
        };
        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { _single?.ReleaseMutex(); _single?.Dispose(); } catch { }
        base.OnExit(e);
    }
}
