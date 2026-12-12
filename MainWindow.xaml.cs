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

public sealed class Settings
{
    public bool SendEnabled { get; set; }
    public int CaseMode { get; set; } = 3;      // 0=sıcaklık, 2=kullanım, 3=otomatik
    public bool Fahrenheit { get; set; }
    public string Language { get; set; }        // null = Windows diline göre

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

    public ObservableCollection<TileVm> Tiles { get; } = new();
    public ObservableCollection<DiskVm> Disks { get; } = new();
    public readonly TileVm CpuTemp, GpuTemp, CpuLoad, GpuLoad, Mem, Fan, Power, Board;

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
        foreach (var t in new[] { CpuTemp, GpuTemp, CpuLoad, GpuLoad, Mem, Fan, Power, Board }) Tiles.Add(t);
        SensorDot = B("Fog"); CaseDot = B("Fog"); CoolerDot = B("Fog"); BannerBrush = B("Mist");
    }

    public void RefreshTitles() { foreach (var t in Tiles) t.RefreshTitle(); }
}

public partial class MainWindow : Window
{
    private readonly MainVm _vm = new();
    private readonly Settings _cfg = Settings.Load();
    private readonly SensorHub _hub = new();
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

        _vm.SendEnabled = _cfg.SendEnabled;
        _vm.Mode = _cfg.CaseMode == 1 ? 0 : _cfg.CaseMode;
        _vm.Fahrenheit = _cfg.Fahrenheit;
        _vm.SetAutoStartSilently(AutoStart.IsEnabled());
        _loading = false;
        _vm.Changed += () =>
        {
            if (_loading) return;
            _cfg.SendEnabled = _vm.SendEnabled; _cfg.CaseMode = _vm.Mode; _cfg.Fahrenheit = _vm.Fahrenheit;
            _cfg.Save();
            ApplyDisplaySettings();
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

        _sensorsOk = _hub.Open();
        _sensorError = _hub.Error;
        var dumpPath = Environment.GetEnvironmentVariable("SM_DUMP");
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

        SensorTick(); ProbeTick();
        Closing += (_, _) => Shutdown();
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
                _vm.RefreshTitles();
                RefreshSensorStatus();
                SensorTick(); ProbeTick();
                LangPopup.IsOpen = false;
            };
            LangPanel.Children.Add(b);
        }
    }

    private void LangBtn_Click(object sender, RoutedEventArgs e) => LangPopup.IsOpen = !LangPopup.IsOpen;

    private void RefreshSensorStatus() =>
        _vm.SensorStatus = _sensorsOk ? Loc.I["sensors_ok"] : Loc.I.F("sensors_fail", _sensorError ?? "?");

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
        if (!_sensorsOk) return;
        try { _last = _hub.Read(); }
        catch (Exception ex) { _vm.SensorStatus = Loc.I.F("sensor_err", ex.Message); return; }
        var s = _last;
        var L = Loc.I;
        _vm.Subtitle = string.Join("  ·  ", new[] { s.CpuName, s.GpuName, s.BoardName }.Where(x => !string.IsNullOrWhiteSpace(x)));

        _vm.CpuTemp.Value = s.CpuTempOk ? s.CpuTemp.ToString() : "–"; _vm.CpuTemp.Fraction = Math.Min(100, s.CpuTemp);
        _vm.CpuTemp.Sub = s.CpuTempOk ? "" : L["no_sensor"];
        _vm.GpuTemp.Value = s.GpuTempOk ? s.GpuTemp.ToString() : "–"; _vm.GpuTemp.Fraction = Math.Min(100, s.GpuTemp);
        _vm.GpuTemp.Sub = s.GpuTempOk ? "" : L["no_sensor"];
        _vm.CpuLoad.Value = s.CpuLoad.ToString(); _vm.CpuLoad.Fraction = s.CpuLoad;
        _vm.CpuLoad.Sub = s.CpuClockMHz > 0 ? L.F("avg_clock", $"{s.CpuClockMHz:0}") : "";
        _vm.GpuLoad.Value = s.GpuLoad.ToString(); _vm.GpuLoad.Fraction = s.GpuLoad;
        _vm.Mem.Value = s.MemLoad.ToString(); _vm.Mem.Fraction = s.MemLoad;
        _vm.Fan.Value = s.FanRpm.ToString(); _vm.Fan.Fraction = Math.Min(100, s.FanRpm / 20.0);
        _vm.Fan.Sub = s.FanNames.Count > 0 ? string.Join(", ", s.FanNames.Take(3)) : L["no_fan"];
        _vm.Power.Value = s.CpuPowerW.ToString(); _vm.Power.Fraction = Math.Min(100, s.CpuPowerW / 1.8);
        _vm.Board.Value = s.BoardTemp > 0 ? s.BoardTemp.ToString() : "–"; _vm.Board.Fraction = Math.Min(100, s.BoardTemp);
        UpdateDisks(s);

        // Soğutucu ekranı 1 sn'de bir güncellenir (CPU COOLER V4.0 ile aynı)
        if (CanSend(out _) && (DateTime.UtcNow - _lastCoolerSend).TotalMilliseconds > 900)
        {
            _lastCoolerSend = DateTime.UtcNow;
            _cooler.Send(_last);
        }
        _vm.CoolerLine = $"CPU {s.CpuTemp}°C · GPU {s.GpuTemp}°C · CPU %{s.CpuLoad} · GPU %{s.GpuLoad} · RAM %{s.MemLoad} · {s.FanRpm} rpm · {s.CpuPowerW} W";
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
        if (CanSend(out _)) _case.Send(_last);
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
        try { if (_vm.SendEnabled && !OldSoftwareRunning(out _)) _case.SendShutdownFrame(); } catch { }
        _case.Dispose(); _cooler.Dispose(); _hub.Dispose();
    }

    // ---------- Aurora hareketi ----------
    private void StartAurora()
    {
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
