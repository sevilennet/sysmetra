using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using SevilenMonitor.Devices;
using SevilenMonitor.Sensors;

namespace SevilenMonitor;

public class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler PropertyChanged;
    protected bool Set<T>(ref T field, T value, [CallerMemberName] string name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        return true;
    }
    protected void Raise([CallerMemberName] string name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class TileVm : Observable
{
    private string _value = "–", _sub = "";
    private double _fraction;
    public string TitleKey { get; init; }
    public string Unit { get; init; }
    public Brush Accent { get; init; }
    public string Title => Loc.I[TitleKey];
    public void RefreshTitle() => Raise(nameof(Title));
    public string Value { get => _value; set => Set(ref _value, value); }
    public double Fraction { get => _fraction; set => Set(ref _fraction, value); }
    public string Sub { get => _sub; set => Set(ref _sub, value); }
    public System.Collections.ObjectModel.ObservableCollection<SevilenMonitor.Sensors.TopApp> Top { get; } = new();
}

public sealed class DiskVm : Observable
{
    private string _brand = "", _model = "", _temp = "–", _usage = "", _health = "";
    private double _used;
    private Brush _tempBrush, _healthBrush;
    public string Brand { get => _brand; set => Set(ref _brand, value); }
    public string Model { get => _model; set => Set(ref _model, value); }
    public string Temp { get => _temp; set => Set(ref _temp, value); }
    public Brush TempBrush { get => _tempBrush; set => Set(ref _tempBrush, value); }
    public double Used { get => _used; set => Set(ref _used, value); }
    public string Usage { get => _usage; set => Set(ref _usage, value); }
    public string Health { get => _health; set => Set(ref _health, value); }
    public Brush HealthBrush { get => _healthBrush; set => Set(ref _healthBrush, value); }
}

/// <summary>CPU veya GPU için tek kart: kullanım, sıcaklık ve watt bir arada.</summary>
public sealed class GroupVm : Observable
{
    private string _name = "", _usage = "–", _temp = "–", _power = "–", _sub = "";
    private double _fraction;
    public string Title { get; init; }
    public Brush Accent { get; init; }
    public string Name { get => _name; set => Set(ref _name, value); }
    public string Usage { get => _usage; set => Set(ref _usage, value); }
    public string Temp { get => _temp; set => Set(ref _temp, value); }
    public string Power { get => _power; set => Set(ref _power, value); }
    public double Fraction { get => _fraction; set => Set(ref _fraction, value); }
    public string Sub { get => _sub; set => Set(ref _sub, value); }
    public System.Collections.ObjectModel.ObservableCollection<SevilenMonitor.Sensors.TopApp> Top { get; } = new();
}

public sealed class FanVm : Observable
{
    private string _name = "", _value = "";
    private Brush _brush;
    private double _pct = 60;
    private Visibility _sliderVis = Visibility.Collapsed;
    public string Key { get; set; } = "";
    public string Original { get; set; } = "";
    public bool CanControl { get; set; }
    public double MinPct => SensorHub.MinFanPct;
    public Action<string, double> PctChanged;
    /// <summary>Manuel moddaki hedef hız (%35–%100). Fan asla %35'in altına inmez.</summary>
    public double Pct
    {
        get => _pct;
        set { value = Math.Clamp(Math.Round(value), SensorHub.MinFanPct, 100); if (Set(ref _pct, value)) PctChanged?.Invoke(Key, value); }
    }
    public Visibility SliderVisibility { get => _sliderVis; set => Set(ref _sliderVis, value); }
    public string Name { get => _name; set => Set(ref _name, value); }
    public string Value { get => _value; set => Set(ref _value, value); }
    public Brush ValueBrush { get => _brush; set => Set(ref _brush, value); }
}

public sealed class Settings
{
    public bool SendEnabled { get; set; }
    public int CaseMode { get; set; } = 3;      // 0=sıcaklık, 2=kullanım, 3=otomatik
    public bool Fahrenheit { get; set; }
    public string Language { get; set; }        // null = Windows diline göre
    public Dictionary<string, string> FanNames { get; set; } = new();   // fan/pompa özel adları (anahtar: donanım+ad)
    public string CloseAction { get; set; }     // null = her seferinde sor, "tray" = arka plana, "exit" = kapat
    public bool StartInTray { get; set; }       // pencere açmadan sistem saati yanında (tepsi) başla
    public string CaseId { get; set; }          // "5131:2007" (varsayılan); farklı OEM kimliği için
    public string CoolerId { get; set; }        // "AA88:8666" (varsayılan)

    private static string PathFile =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SevilenMonitor", "settings.json");

    public static Settings Load()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(PathFile)) ?? new Settings(); }
        catch { return new Settings(); }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PathFile)!);
            File.WriteAllText(PathFile, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }
}

public sealed class MainVm : Observable
{
    private static Brush B(string key) => (Brush)Application.Current.Resources[key];
    private static Brush C(string key) => new SolidColorBrush((Color)Application.Current.Resources[key]);

    public ObservableCollection<object> Tiles { get; } = new();
    public GroupVm CpuGroup { get; }
    public GroupVm GpuGroup { get; }
    public ObservableCollection<DiskVm> Disks { get; } = new();
    public ObservableCollection<FanVm> Fans { get; } = new();
    private string _fansNote = "";
    public string FansNote { get => _fansNote; set => Set(ref _fansNote, value); }

    // Fan modu: 0 = Otomatik (BIOS eğrisi), 1 = Manuel, 2 = Turbo (%100). Her açılışta Otomatik başlar.
    private int _fanMode;
    public int FanMode { get => _fanMode; set { if (Set(ref _fanMode, value)) { Raise(nameof(FanAuto)); Raise(nameof(FanManual)); Raise(nameof(FanTurbo)); FanModeChanged?.Invoke(); } } }
    public bool FanAuto { get => _fanMode == 0; set { if (value) FanMode = 0; } }
    public bool FanManual { get => _fanMode == 1; set { if (value) FanMode = 1; } }
    public bool FanTurbo { get => _fanMode == 2; set { if (value) FanMode = 2; } }
    private Visibility _fanCtlVis = Visibility.Collapsed;
    public Visibility FanControlVisibility { get => _fanCtlVis; set => Set(ref _fanCtlVis, value); }
    public event Action FanModeChanged;
    public readonly TileVm CpuTemp, GpuTemp, CpuLoad, GpuLoad, Mem, Fan, Power, Board, GpuPower, TotalPower;

    private string _subtitle = "", _sensorStatus = "", _caseStatus = "", _coolerStatus = "", _coolerLine = "", _banner = "";
    private Brush _sensorDot, _caseDot, _coolerDot, _bannerBrush;
    private bool _send, _fahr, _auto;
    private int _mode = 3;

    public string Subtitle { get => _subtitle; set => Set(ref _subtitle, value); }
    public string SensorStatus { get => _sensorStatus; set => Set(ref _sensorStatus, value); }
    public string CaseStatus { get => _caseStatus; set => Set(ref _caseStatus, value); }
    public string CoolerStatus { get => _coolerStatus; set => Set(ref _coolerStatus, value); }
    public string CoolerLine { get => _coolerLine; set => Set(ref _coolerLine, value); }
    public string Banner { get => _banner; set => Set(ref _banner, value); }
    public Brush SensorDot { get => _sensorDot; set => Set(ref _sensorDot, value); }
    public Brush CaseDot { get => _caseDot; set => Set(ref _caseDot, value); }
    public Brush CoolerDot { get => _coolerDot; set => Set(ref _coolerDot, value); }
    public Brush BannerBrush { get => _bannerBrush; set => Set(ref _bannerBrush, value); }

    public bool SendEnabled { get => _send; set { if (Set(ref _send, value)) Changed?.Invoke(); } }
    public bool Fahrenheit { get => _fahr; set { if (Set(ref _fahr, value)) Changed?.Invoke(); } }
    public bool AutoStartEnabled { get => _auto; set { if (Set(ref _auto, value)) AutoStartToggled?.Invoke(value); } }
    private bool _tray;
    public bool StartInTray { get => _tray; set { if (Set(ref _tray, value)) Changed?.Invoke(); } }
    public int Mode { get => _mode; set { if (Set(ref _mode, value)) { Raise(nameof(ModeAuto)); Raise(nameof(ModeTemp)); Raise(nameof(ModeUsage)); Changed?.Invoke(); } } }
    public bool ModeAuto { get => _mode == 3; set { if (value) Mode = 3; } }
    public bool ModeTemp { get => _mode == 0; set { if (value) Mode = 0; } }
    public bool ModeUsage { get => _mode == 2; set { if (value) Mode = 2; } }

    public event Action Changed;
    public event Action<bool> AutoStartToggled;

    /// <summary>Kullanıcı arayüzü değiştirmeden değeri günceller (olay tetiklemez).</summary>
    public void SetAutoStartSilently(bool v) { _auto = v; Raise(nameof(AutoStartEnabled)); }

    public MainVm()
    {
        TileVm T(string key, string unit, string accent) => new() { TitleKey = key, Unit = unit, Accent = C(accent) };
        CpuTemp = T("t_cpu_temp", "°C", "Coral");
        GpuTemp = T("t_gpu_temp", "°C", "Rose");
        CpuLoad = T("t_cpu_load", "%", "Azure");
        GpuLoad = T("t_gpu_load", "%", "Violet");
        Mem = T("t_mem", "%", "Teal");
        Fan = T("t_fan", "rpm", "Sky");
        Power = T("t_power", "W", "Amber");
        Board = T("t_board", "°C", "Lime");
        GpuPower = T("t_gpu_power", "W", "Violet");
        TotalPower = T("t_total_power", "W", "Rose");
        CpuGroup = new GroupVm { Title = "CPU", Accent = C("Coral") };
        GpuGroup = new GroupVm { Title = "GPU", Accent = C("Violet") };
        // Sadeleştirme: CPU ve GPU tek kartta; tekil kutular yalnızca değer kaynağı olarak kalır
        Tiles.Add(CpuGroup); Tiles.Add(GpuGroup); Tiles.Add(TotalPower); Tiles.Add(Mem); Tiles.Add(Fan); Tiles.Add(Board);
        SensorDot = B("Fog"); CaseDot = B("Fog"); CoolerDot = B("Fog"); BannerBrush = B("Mist");
    }

    public void RefreshTitles() { foreach (var t in Tiles) (t as TileVm)?.RefreshTitle(); }
}

public partial class MainWindow : Window
{
    private readonly MainVm _vm = new();
    private readonly Settings _cfg = Settings.Load();
    private readonly SensorHub _hub = new();
    private readonly HeatLog _heat = new();   // sıcaklık/pompa kara kutusu
    private readonly CaseDisplay _case = new();
    private readonly CoolerDisplay _cooler = new();
    private Snapshot _last = new();
    private bool _sensorsOk, _loading = true;
    private DateTime _lastCoolerSend = DateTime.MinValue;
    private string _sensorError;

    private static readonly string[] Rival = { "ARC Monitor", "CPU COOLER V4.0", "SendTemp" };

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _vm;

        Loc.I.Set(_cfg.Language ?? Loc.Detect());
        ApplyDirection();
        BuildLanguageMenu();

        if (RawHid.TryParseId(_cfg.CaseId, out int cv, out int cp)) _case.SetId(cv, cp);
        if (RawHid.TryParseId(_cfg.CoolerId, out int kv, out int kp)) _cooler.SetId(kv, kp);

        _vm.SendEnabled = _cfg.SendEnabled;
        _vm.Mode = _cfg.CaseMode == 1 ? 0 : _cfg.CaseMode;
        _vm.Fahrenheit = _cfg.Fahrenheit;
        _vm.StartInTray = _cfg.StartInTray;
        _vm.SetAutoStartSilently(AutoStart.IsEnabled());
        _loading = false;
        _vm.Changed += () =>
        {
            if (_loading) return;
            _cfg.SendEnabled = _vm.SendEnabled; _cfg.CaseMode = _vm.Mode; _cfg.Fahrenheit = _vm.Fahrenheit; _cfg.StartInTray = _vm.StartInTray;
            _cfg.Save();
            ApplyDisplaySettings();
        };
        _vm.FanModeChanged += () =>
        {
            if (_vm.FanMode == 0) _hub.ResetFans();   // Otomatik: donanımın kendi eğrisine dön
            else ApplyFans();
        };
        _vm.AutoStartToggled += on =>
        {
            if (_loading) return;
            if (!AutoStart.Set(on, out var err))
            {
                _vm.SetAutoStartSilently(!on);
                _autoStartError = err;
            }
            else _autoStartError = null;
            ProbeTick();
        };
        ApplyDisplaySettings();

        // Test: "--nodriver" sürücüsüz yedek yolunu zorlar; "--autoquit=N" N saniye sonra kendiliğinden kapanır
        var argv = Environment.GetCommandLineArgs();
        _sensorsOk = !argv.Contains("--nodriver") && _hub.Open();
        var aq = argv.FirstOrDefault(a => a.StartsWith("--autoquit="));
        if (aq != null && int.TryParse(aq["--autoquit=".Length..], out var secs))
        {
            var qt = new DispatcherTimer { Interval = TimeSpan.FromSeconds(secs) };
            qt.Tick += (_, _) => { _reallyExit = true; Close(); };
            qt.Start();
        }
        _sensorError = _hub.Error;
        _heat.Mark(_sensorsOk ? "acilis" : "acilis (sinirli mod)");
        // Uyku ve normal Windows kapanışı da işaretlenir ki ani kesilmeyle karışmasın
        Microsoft.Win32.SystemEvents.SessionEnding += (_, _) => _heat.Mark("windows kapaniyor");
        Microsoft.Win32.SystemEvents.PowerModeChanged += (_, e) =>
        {
            if (e.Mode == Microsoft.Win32.PowerModes.Suspend) _heat.Mark("uyku");
            else if (e.Mode == Microsoft.Win32.PowerModes.Resume) _heat.Mark("uyanis");
        };
        // Tanı: "--dump=<dosya>" ile fan/kontrol/VRAM sensörlerini dosyaya yazar
        var dumpPath = Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith("--dump="))?["--dump=".Length..];
        if (_sensorsOk && !string.IsNullOrEmpty(dumpPath)) { _hub.DumpAll(dumpPath); }
        _vm.SensorDot = _sensorsOk ? (Brush)FindResource("GreenBrush") : (Brush)FindResource("RedBrush");
        RefreshSensorStatus();

        StartAurora();

        var sensorTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1000) };
        sensorTimer.Tick += (_, _) => SensorTick();
        sensorTimer.Start();

        var caseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        caseTimer.Tick += (_, _) => CaseTick();
        caseTimer.Start();

        var probeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        probeTimer.Tick += (_, _) => ProbeTick();
        probeTimer.Start();

        // En yoğun 3 uygulama: arka plan iş parçacığında, 5 sn'de bir, yalnızca pencere görünürken
        var topTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        topTimer.Tick += async (_, _) =>
        {
            if (!UiVisible || _topBusy) return;
            _topBusy = true;
            try { ApplyTop(await Task.Run(_procStats.Sample)); } catch { } finally { _topBusy = false; }
        };
        topTimer.Start();

        SensorTick(); ProbeTick();
        Closed += (_, _) => Shutdown();
        Application.Current.SessionEnding += (_, _) => _reallyExit = true;   // Windows kapanırken soru sorma

        // Test: "--render=<klasör>" pencereleri ekrana dokunmadan PNG olarak kaydeder ve çıkar
        var rr = Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith("--render="))?["--render=".Length..];
        if (rr != null)
            Loaded += (_, _) => Dispatcher.BeginInvoke(new Action(() =>
            {
                try
                {
                    Directory.CreateDirectory(rr);
                    void Save(Window w, string name)
                    {
                        w.WindowStartupLocation = WindowStartupLocation.Manual; w.Left = -5000; w.Top = 0; w.ShowInTaskbar = false; w.Show();
                        w.UpdateLayout();
                        var el = (FrameworkElement)w.Content;
                        int pw = (int)Math.Max(1, w.ActualWidth), ph = (int)Math.Max(1, w.ActualHeight);
                        var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(pw, ph, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                        rtb.Render(w);
                        var enc = new System.Windows.Media.Imaging.PngBitmapEncoder(); enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
                        using var fs = File.Create(Path.Combine(rr, name + ".png")); enc.Save(fs);
                        w.Close();
                    }
                    Save(new AboutWindow(_cfg, _case, _cooler), "about");
                    Save(new CloseDialog(), "close");
                    Save(new RenameDialog("", "Fan #5"), "rename");
                }
                catch (Exception ex) { File.WriteAllText(Path.Combine(rr, "hata.txt"), ex.ToString()); }
            }));
        if (Environment.GetCommandLineArgs().Contains("--closedialog"))   // test: kapatma sorusunu göster
            Loaded += (_, _) => Dispatcher.BeginInvoke(new Action(() => new CloseDialog { Owner = this }.Show()));
        if (Environment.GetCommandLineArgs().Contains("--about"))   // "Hakkında" penceresi açık başlat (test/kısayol)
            Loaded += (_, _) => Dispatcher.BeginInvoke(new Action(() => new AboutWindow(_cfg, _case, _cooler) { Owner = this }.Show()));

        SetupTray();
        // "--tray": Windows girişinde otomatik başlatma bu parametreyle gelir -> pencere açmadan arka planda başlar
        if (_cfg.StartInTray || Environment.GetCommandLineArgs().Contains("--tray"))
        {
            // Pencere hiç görünmeden yalnızca sistem saatinin yanındaki simgeyle başla
            WindowState = WindowState.Minimized; ShowInTaskbar = false;
            Loaded += (_, _) => Hide();
        }
        StateChanged += (_, _) =>
        {
            if (WindowState == WindowState.Minimized && _vm.StartInTray) { ShowInTaskbar = false; Hide(); }
            UpdateAuroraState();
        };
        IsVisibleChanged += (_, _) => UpdateAuroraState();
    }

    /// <summary>İkinci kopya başlatıldığında (ör. Başlat menüsü) çalışan kopyanın penceresini öne getirir.</summary>
    public void ShowFromOutside()
    {
        ShowInTaskbar = true; Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate(); UpdateAuroraState();
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern bool SetProcessWorkingSetSize(IntPtr h, IntPtr min, IntPtr max);

    /// <summary>Pencere gizlendiğinde belleği geri ver: çalışma kümesi yüzlerce MB'tan birkaç on MB'a iner.</summary>
    private void TrimMemory()
    {
        if (UiVisible) return;
        GC.Collect(2, GCCollectionMode.Forced, true, true);
        SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, (IntPtr)(-1), (IntPtr)(-1));
    }

    private readonly SevilenMonitor.Sensors.ProcessStats _procStats = new();
    private bool _topBusy;
    /// <summary>Pencere ekranda ve küçültülmemiş mi? Değilse arayüz işleri atlanır.</summary>
    private bool UiVisible => IsVisible && WindowState != WindowState.Minimized;

    private void ApplyTop(SevilenMonitor.Sensors.TopApps r)
    {
        void Fill(ObservableCollection<SevilenMonitor.Sensors.TopApp> dst, List<SevilenMonitor.Sensors.TopApp> src)
        {
            if (dst.Count == src.Count && dst.Zip(src).All(p => p.First == p.Second)) return;   // değişmediyse arayüzü uyandırma
            dst.Clear(); foreach (var x in src) dst.Add(x);
        }
        Fill(_vm.CpuGroup.Top, r.Cpu); Fill(_vm.GpuGroup.Top, r.Gpu); Fill(_vm.Mem.Top, r.Ram);
    }

    // ---------- Sistem tepsisi (saatin yanı) ----------
    private System.Windows.Forms.NotifyIcon _tray;
    private System.Windows.Forms.ToolStripMenuItem _miOpen, _miExit;

    private void SetupTray()
    {
        System.Drawing.Icon icon;
        try { icon = new System.Drawing.Icon(Application.GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico")).Stream); }
        catch { icon = System.Drawing.SystemIcons.Application; }

        _miOpen = new System.Windows.Forms.ToolStripMenuItem(Loc.I["tray_open"]);
        _miOpen.Click += (_, _) => RestoreFromTray();
        _miExit = new System.Windows.Forms.ToolStripMenuItem(Loc.I["tray_exit"]);
        _miExit.Click += (_, _) => { _reallyExit = true; _tray.Visible = false; Close(); };
        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add(_miOpen); menu.Items.Add(_miExit);

        _tray = new System.Windows.Forms.NotifyIcon { Icon = icon, Text = "Sevilen Monitor", ContextMenuStrip = menu, Visible = true };
        _tray.MouseClick += (_, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) RestoreFromTray(); };
        Closed += (_, _) => { _tray.Visible = false; _tray.Dispose(); };
    }

    private bool _reallyExit;

    /// <summary>Çarpıya basılınca: arka planda çalış / tamamen kapat / vazgeç (tercih saklanabilir).</summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_reallyExit && _tray != null)
        {
            string action = _cfg.CloseAction;
            if (action != "tray" && action != "exit")
            {
                var dlg = new CloseDialog { Owner = IsVisible ? this : null };
                dlg.ShowDialog();
                if (dlg.Result == CloseDialog.Choice.Cancel) { e.Cancel = true; return; }
                action = dlg.Result == CloseDialog.Choice.Background ? "tray" : "exit";
                if (dlg.Remember) { _cfg.CloseAction = action; _cfg.Save(); }
            }
            if (action == "tray") { e.Cancel = true; ShowInTaskbar = false; Hide(); UpdateAuroraState(); return; }
        }
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
    }

    /// <summary>Fan/pompa adına çift tıklayınca özel ad verilir.</summary>
    private void FanName_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.ClickCount < 2 || sender is not FrameworkElement fe || fe.DataContext is not FanVm v || string.IsNullOrEmpty(v.Key)) return;
        _cfg.FanNames.TryGetValue(v.Key, out var cur);
        var dlg = new RenameDialog(cur ?? "", v.Original) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        if (string.IsNullOrWhiteSpace(dlg.Value)) _cfg.FanNames.Remove(v.Key); else _cfg.FanNames[v.Key] = dlg.Value;
        _cfg.Save();
        UpdateFans(_last);
    }

    private void RestoreFromTray()
    {
        ShowInTaskbar = true; Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    private void RefreshTrayText()
    {
        if (_miOpen != null) { _miOpen.Text = Loc.I["tray_open"]; _miExit.Text = Loc.I["tray_exit"]; }
    }

    private string _autoStartError;

    // ---------- Dil ----------
    private void ApplyDirection() =>
        Root.FlowDirection = Loc.I.IsRtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

    private void BuildLanguageMenu()
    {
        LangPanel.Children.Clear();
        foreach (var (code, name) in Loc.Languages)
        {
            var b = new RadioButton
            {
                Content = new Image { Source = Loc.FlagOf(code), Width = 32, Height = 21, Stretch = Stretch.UniformToFill },
                ToolTip = name, Style = (Style)FindResource("Chip"), GroupName = "lang", Tag = code,
                IsChecked = code == Loc.I.Code, Margin = new Thickness(0, 0, 8, 8),
                FlowDirection = FlowDirection.LeftToRight,
            };
            b.Click += (s, _) =>
            {
                var c = (string)((RadioButton)s).Tag;
                Loc.I.Set(c);
                _cfg.Language = c; _cfg.Save();
                ApplyDirection();
                RefreshTrayText();
                _vm.RefreshTitles();
                RefreshSensorStatus();
                SensorTick(); ProbeTick();
                LangPopup.IsOpen = false;
            };
            LangPanel.Children.Add(b);
        }
    }

    private void LangBtn_Click(object sender, RoutedEventArgs e) => LangPopup.IsOpen = !LangPopup.IsOpen;

    private void AboutBtn_Click(object sender, RoutedEventArgs e) =>
        new AboutWindow(_cfg, _case, _cooler) { Owner = this }.ShowDialog();

    private void RefreshSensorStatus() =>
        _vm.SensorStatus = _sensorsOk ? Loc.I["sensors_ok"] : (Loc.I.Code == "tr" ? "Sınırlı mod · sürücüsüz" : "Limited mode · driver-free");

    // ---------- Ekranlar ----------
    private void ApplyDisplaySettings()
    {
        _case.Mode = _vm.Mode;
        _case.Fahrenheit = _vm.Fahrenheit;
    }

    private static bool OldSoftwareRunning(out string which)
    {
        foreach (var n in Rival)
            if (Process.GetProcessesByName(n).Length > 0) { which = n; return true; }
        which = null; return false;
    }

    private void SensorTick()
    {
        // Sürücü/yönetici yoksa da çalışır: SensorHub sürücüsüz yedek okuyuculara düşer
        try { _last = _hub.Read(); }
        catch (Exception ex) { _vm.SensorStatus = Loc.I.F("sensor_err", ex.Message); return; }
        var s = _last;
        var L = Loc.I;
        _heat.Add(s, f => _cfg.FanNames.TryGetValue(f.Key, out var n) && !string.IsNullOrWhiteSpace(n) ? n : f.Source.Length > 0 ? $"{f.Name} · {f.Source}" : f.Name);
        ApplyFans();
        if (CanSend(out _) && (DateTime.UtcNow - _lastCoolerSend).TotalMilliseconds > 900)
        { _lastCoolerSend = DateTime.UtcNow; _cooler.Send(_last); }
        if (!UiVisible) return;   // pencere görünmüyor: arayüz bağlamaları hiç çalışmasın
        _vm.Subtitle = string.Join("  ·  ", new[] { s.CpuName, s.GpuName, s.BoardName }.Where(x => !string.IsNullOrWhiteSpace(x)));

        _vm.CpuTemp.Value = s.CpuTempOk ? s.CpuTemp.ToString() : "–"; _vm.CpuTemp.Fraction = Math.Min(100, s.CpuTemp);
        _vm.CpuTemp.Sub = s.CpuTempOk ? "" : L["no_sensor"];
        _vm.GpuTemp.Value = s.GpuTempOk ? s.GpuTemp.ToString() : "–"; _vm.GpuTemp.Fraction = Math.Min(100, s.GpuTemp);
        _vm.GpuTemp.Sub = s.GpuTempOk ? "" : L["no_sensor"];
        _vm.CpuLoad.Value = s.CpuLoad.ToString(); _vm.CpuLoad.Fraction = s.CpuLoad;
        _vm.CpuLoad.Sub = s.CpuClockMHz > 0 ? L.F("avg_clock", $"{s.CpuClockMHz:0}") : "";
        _vm.GpuLoad.Value = s.GpuLoad.ToString(); _vm.GpuLoad.Fraction = s.GpuLoad;
        _vm.Mem.Value = s.MemLoad.ToString(); _vm.Mem.Fraction = s.MemLoad;
        _vm.Fan.Value = _sensorsOk ? s.FanRpm.ToString() : "–"; _vm.Fan.Fraction = Math.Min(100, s.FanRpm / 20.0);
        _vm.Fan.Sub = s.FanNames.Count > 0 ? string.Join(", ", s.FanNames.Take(3)) : L["no_fan"];
        _vm.Power.Value = _sensorsOk ? s.CpuPowerW.ToString() : "–"; _vm.Power.Fraction = Math.Min(100, s.CpuPowerW / 1.8);
        _vm.GpuPower.Value = s.GpuPowerOk ? s.GpuPowerW.ToString() : "–"; _vm.GpuPower.Fraction = Math.Min(100, s.GpuPowerW / 3.0);
        _vm.GpuPower.Sub = s.GpuPowerOk ? "" : L["no_sensor"];
        const int OtherWatts = 45;   // RAM, anakart, 3 disk, fanlar, USB: ölçülemeyen kısım için kaba pay
        int total = s.CpuPowerW + (s.GpuPowerOk ? s.GpuPowerW : 0) + OtherWatts;
        _vm.TotalPower.Value = _sensorsOk ? total.ToString() : "–"; _vm.TotalPower.Fraction = Math.Min(100, total / 6.0);
        _vm.TotalPower.Sub = L.F("power_est", OtherWatts);
        _vm.Board.Value = s.BoardTemp > 0 ? s.BoardTemp.ToString() : "–"; _vm.Board.Fraction = Math.Min(100, s.BoardTemp);
        var cg = _vm.CpuGroup; cg.Name = s.CpuName;
        cg.Usage = s.CpuLoad.ToString(); cg.Fraction = s.CpuLoad;
        cg.Temp = s.CpuTempOk ? s.CpuTemp.ToString() : "–"; cg.Power = _sensorsOk ? s.CpuPowerW.ToString() : "–";
        cg.Sub = s.CpuClockMHz > 0 ? L.F("avg_clock", $"{s.CpuClockMHz:0}") : "";
        var gg = _vm.GpuGroup; gg.Name = s.GpuName;
        gg.Usage = s.GpuLoad.ToString(); gg.Fraction = s.GpuLoad;
        gg.Temp = s.GpuTempOk ? s.GpuTemp.ToString() : "–"; gg.Power = s.GpuPowerOk ? s.GpuPowerW.ToString() : "–";
        // VRAM: "VRAM 6,4 / 16,0 GB · %40"
        gg.Sub = !s.GpuMemOk ? "" : s.GpuMemTotalMB > 0
            ? $"VRAM {s.GpuMemUsedMB / 1024:0.0} / {s.GpuMemTotalMB / 1024:0.0} GB · %{s.GpuMemUsedMB / s.GpuMemTotalMB * 100:0}"
            : $"VRAM {s.GpuMemUsedMB / 1024:0.0} GB";
        UpdateDisks(s);
        UpdateFans(s);
        _vm.CoolerLine = $"CPU {s.CpuTemp}°C · GPU {s.GpuTemp}°C · CPU %{s.CpuLoad} · GPU %{s.GpuLoad} · RAM %{s.MemLoad} · {s.FanRpm} rpm · {s.CpuPowerW} W";
    }

    private readonly Dictionary<string, double> _manualPct = new();

    /// <summary>Seçili fan modunu donanıma uygular. Hız hiçbir koşulda %35'in altına inmez.</summary>
    private void ApplyFans()
    {
        if (!_sensorsOk) return;
        // Isı koruması: Manuel modda CPU/GPU tehlikeli ısıya çıkarsa kendiliğinden Turbo'ya geç
        if (_vm.FanMode == 1 && ((_last.CpuTempOk && _last.CpuTemp >= 85) || (_last.GpuTempOk && _last.GpuTemp >= 88)))
        { _vm.FanMode = 2; return; }
        foreach (var f in _last.FanList.Where(f => f.CanControl))
        {
            if (_vm.FanMode == 2) _hub.SetFan(f.Key, 100);
            else if (_vm.FanMode == 1) _hub.SetFan(f.Key, _manualPct.TryGetValue(f.Key, out var p) ? (float)p : Math.Max(f.ControlPct, 60));
        }
    }

    private void UpdateFans(Snapshot s)
    {
        // Dönen fanlar/pompalar ve sıvı sıcaklığı listelenir; 0 rpm'li boş yuvalar sayıya katılır
        var live = s.FanList.Where(f => f.IsTemp || f.Value > 0).OrderByDescending(f => f.IsPump).ThenBy(f => f.IsTemp).ToList();
        int idle = s.FanList.Count(f => !f.IsTemp && f.Value <= 0);
        while (_vm.Fans.Count > live.Count) _vm.Fans.RemoveAt(_vm.Fans.Count - 1);
        while (_vm.Fans.Count < live.Count) _vm.Fans.Add(new FanVm { PctChanged = (k, p) => { _manualPct[k] = p; ApplyFans(); } });
        Brush Col(string k) => FindResource(k) is Color c ? new SolidColorBrush(c) : (Brush)FindResource(k);
        _vm.FanControlVisibility = s.FanList.Any(f => f.CanControl) ? Visibility.Visible : Visibility.Collapsed;
        for (int i = 0; i < live.Count; i++)
        {
            var f = live[i]; var v = _vm.Fans[i];
            v.Key = f.Key; v.CanControl = f.CanControl;
            // Slider yalnızca Manuel modda ve yalnızca kontrol edilebilen yuvada görünür
            v.SliderVisibility = f.CanControl && _vm.FanMode == 1 ? Visibility.Visible : Visibility.Collapsed;
            if (f.CanControl && _manualPct.TryGetValue(f.Key, out var saved)) { if (Math.Abs(v.Pct - saved) > 0.5) v.PctChanged = null; v.Pct = saved; v.PctChanged = (k, p) => { _manualPct[k] = p; ApplyFans(); }; }
            else if (f.CanControl && f.ControlPct >= SensorHub.MinFanPct && !_manualPct.ContainsKey(f.Key)) { v.PctChanged = null; v.Pct = f.ControlPct; v.PctChanged = (k, p) => { _manualPct[k] = p; ApplyFans(); }; }
            string orig = f.Source.Length > 0 ? $"{f.Name} · {f.Source}" : f.Name;
            bool custom = _cfg.FanNames.TryGetValue(f.Key, out var cn) && !string.IsNullOrWhiteSpace(cn);
            v.Name = (f.IsPump || (custom && cn.Contains("pomp", StringComparison.OrdinalIgnoreCase)) || (custom && cn.Contains("pump", StringComparison.OrdinalIgnoreCase)) ? "💧 " : "") + (custom ? cn : orig);
            v.Original = orig;
            v.Value = f.IsTemp ? $"{f.Value} °C" : $"{f.Value} rpm";
            v.ValueBrush = f.IsTemp ? Col("Sky") : f.IsPump ? Col("Teal") : Brushes.White;
        }
        _vm.FansNote = !_sensorsOk ? (Loc.I.Code == "tr" ? "Fan ve pompa için sürücülü (tam) sürüm gerekir" : "Fans and pump need the full (driver) edition") : idle > 0 ? Loc.I.F("fans_idle", idle) : "";
    }

    private void UpdateDisks(Snapshot s)
    {
        var L = Loc.I;
        while (_vm.Disks.Count > s.DiskList.Count) _vm.Disks.RemoveAt(_vm.Disks.Count - 1);
        while (_vm.Disks.Count < s.DiskList.Count) _vm.Disks.Add(new DiskVm());
        Brush Col(string k) => FindResource(k) is Color c ? new SolidColorBrush(c) : (Brush)FindResource(k);
        for (int i = 0; i < s.DiskList.Count; i++)
        {
            var d = s.DiskList[i]; var v = _vm.Disks[i];
            v.Brand = d.Brand; v.Model = d.Model;
            v.Temp = d.TempOk ? $"{d.Temp} °C" : "–";
            v.TempBrush = !d.TempOk ? Col("Fog") : d.Temp >= 60 ? Col("Coral") : d.Temp >= 50 ? Col("Amber") : Col("Lime");
            v.Used = d.UsedOk ? d.UsedPct : 0;
            v.Usage = d.UsedOk ? $"{d.UsedPct} % {L["used"]}" : "";
            v.Health = d.HealthOk ? $"{L["health"]}: {d.HealthPct} %" : L["health_na"];
            v.HealthBrush = !d.HealthOk ? Col("Fog") : d.HealthPct < 50 ? Col("Coral") : d.HealthPct < 80 ? Col("Amber") : Col("Lime");
        }
    }

    private bool CanSend(out string reason)
    {
        reason = null;
        if (!_vm.SendEnabled) { reason = Loc.I["banner_off"]; return false; }
        if (OldSoftwareRunning(out var w)) { reason = Loc.I.F("banner_conflict", w); return false; }
        return true;
    }

    private void CaseTick()
    {
        if (!CanSend(out _)) return;
        // Sıcaklık okunamıyorsa (sürücüsüz mod) ekranda 0°C yerine kullanım yüzdesi gösterilir
        bool noTemps = !_last.CpuTempOk && !_last.GpuTempOk;
        _case.Mode = noTemps ? 2 : _vm.Mode;
        _case.Send(_last);
    }

    private void ProbeTick()
    {
        bool c = _case.Probe(), k = _cooler.Probe();
        bool sending = CanSend(out var reason);
        var L = Loc.I;

        string State(HidDisplay d, bool present) =>
            !present ? L["st_notfound"] : !sending ? L["st_ready"] : d.Connected ? L["st_connected"] : L["st_connecting"];
        _vm.CaseStatus = State(_case, c);
        _vm.CoolerStatus = State(_cooler, k);
        var ok = (Brush)FindResource("GreenBrush"); var off = (Brush)FindResource("Fog"); var bad = (Brush)FindResource("RedBrush");
        _vm.CaseDot = !c ? bad : (sending && _case.Connected ? ok : off);
        _vm.CoolerDot = !k ? bad : (sending && _cooler.Connected ? ok : off);

        if (_autoStartError != null) { _vm.Banner = L.F("autostart_fail", _autoStartError); _vm.BannerBrush = bad; }
        else if (sending) { _vm.Banner = L["banner_managed"]; _vm.BannerBrush = ok; }
        else { _vm.Banner = reason; _vm.BannerBrush = OldSoftwareRunning(out _) ? bad : (Brush)FindResource("Mist"); }
    }

    private void Shutdown()
    {
        _heat.Mark("kapanis"); _heat.Dispose();
        try { _hub.ResetFans(); } catch { }   // çıkarken fanları her zaman otomatik düzene geri ver
        try { if (_vm.SendEnabled && !OldSoftwareRunning(out _)) _case.SendShutdownFrame(); } catch { }
        _case.Dispose(); _cooler.Dispose(); _hub.Dispose();
    }

    // ---------- Aurora hareketi ----------
    private bool _auroraOn;
    private void UpdateAuroraState()
    {
        if (UiVisible == _auroraOn) return;
        if (UiVisible) StartAurora();
        else
        {
            foreach (var tr in new[] { T1, T2, T3, T4 })
            { tr.BeginAnimation(TranslateTransform.XProperty, null); tr.BeginAnimation(TranslateTransform.YProperty, null); }
            _auroraOn = false;
            Dispatcher.BeginInvoke(new Action(TrimMemory), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }
    }

    private void StartAurora()
    {
        _auroraOn = true;
        void Drift(TranslateTransform t, double dx, double dy, double sec)
        {
            var ax = new DoubleAnimation(0, dx, TimeSpan.FromSeconds(sec)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase() };
            var ay = new DoubleAnimation(0, dy, TimeSpan.FromSeconds(sec * 1.25)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase() };
            t.BeginAnimation(TranslateTransform.XProperty, ax);
            t.BeginAnimation(TranslateTransform.YProperty, ay);
        }
        Drift(T1, 160, 120, 17); Drift(T2, -150, 140, 21); Drift(T3, 170, -110, 19); Drift(T4, -130, -130, 23);
    }
}
