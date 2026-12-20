using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Avalonia.Media;
using SevilenMonitor.Sensors;

namespace SevilenMonitor.UI;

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
    protected void Raise([CallerMemberName] string name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public static class Pal
{
    public static readonly IBrush Coral = B("#FFFF7A59"), Rose = B("#FFFF5C9A"), Azure = B("#FF2F7BFF"), Violet = B("#FF8B5CFF"),
        Teal = B("#FF19C9B6"), Sky = B("#FF4FC3FF"), Amber = B("#FFFFB347"), Lime = B("#FF7BD85C"),
        Mist = B("#B3EBEEF7"), Fog = B("#80EBEEF7"), Red = B("#FFFF6B6B"), Green = B("#FF7BD85C"), White = Brushes.White;
    private static IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex)).ToImmutable();
}

/// <summary>Tek değerli kutu (bellek, fan, toplam güç, anakart).</summary>
public sealed class TileVm : Observable
{
    private string _value = "–", _sub = "";
    private double _fraction;
    public string TitleKey { get; init; }
    public string Unit { get; init; }
    public IBrush Accent { get; init; }
    public string Title => Loc.I[TitleKey];
    public void RefreshTitle() => Raise(nameof(Title));
    public string Value { get => _value; set => Set(ref _value, value); }
    public double Fraction { get => _fraction; set => Set(ref _fraction, value); }
    public string Sub { get => _sub; set => Set(ref _sub, value); }
    public ObservableCollection<TopApp> Top { get; } = new();
}

/// <summary>CPU veya GPU için tek kart: kullanım, sıcaklık ve watt bir arada.</summary>
public sealed class GroupVm : Observable
{
    private string _name = "", _usage = "–", _temp = "–", _power = "–", _sub = "";
    private double _fraction;
    public string Title { get; init; }
    public IBrush Accent { get; init; }
    public string Name { get => _name; set => Set(ref _name, value); }
    public string Usage { get => _usage; set => Set(ref _usage, value); }
    public string Temp { get => _temp; set => Set(ref _temp, value); }
    public string Power { get => _power; set => Set(ref _power, value); }
    public double Fraction { get => _fraction; set => Set(ref _fraction, value); }
    public string Sub { get => _sub; set => Set(ref _sub, value); }
    public string UsageLabel => Loc.I["mode_usage"];
    public string TempLabel => Loc.I["mode_temp"];
    public string PowerLabel => Loc.I["lbl_power"];
    public void RefreshTitle() { Raise(nameof(UsageLabel)); Raise(nameof(TempLabel)); Raise(nameof(PowerLabel)); }
    public ObservableCollection<TopApp> Top { get; } = new();
}

public sealed class FanVm : Observable
{
    private string _name = "", _value = "";
    private IBrush _brush = Pal.White;
    private double _pct = 60;
    private bool _slider;
    public string Key { get; set; } = "";
    public string Original { get; set; } = "";
    public bool CanControl { get; set; }
    public Action<string, double> PctChanged;
    /// <summary>Manuel moddaki hedef hız (%35–%100). Fan asla %35'in altına inmez.</summary>
    public double Pct
    {
        get => _pct;
        set { value = Math.Clamp(Math.Round(value), SensorHub.MinFanPct, 100); if (Set(ref _pct, value)) { Raise(nameof(PctText)); PctChanged?.Invoke(Key, value); } }
    }
    public string PctText => $"{_pct:0} %";
    public bool SliderVisible { get => _slider; set => Set(ref _slider, value); }
    public string Name { get => _name; set => Set(ref _name, value); }
    public string Value { get => _value; set => Set(ref _value, value); }
    public IBrush ValueBrush { get => _brush; set => Set(ref _brush, value); }
}

public sealed class DiskVm : Observable
{
    private string _brand = "", _model = "", _temp = "–", _usage = "";
    private double _used;
    private IBrush _tempBrush = Pal.Fog;
    public string Brand { get => _brand; set => Set(ref _brand, value); }
    public string Model { get => _model; set => Set(ref _model, value); }
    public string Temp { get => _temp; set => Set(ref _temp, value); }
    public IBrush TempBrush { get => _tempBrush; set => Set(ref _tempBrush, value); }
    public double Used { get => _used; set => Set(ref _used, value); }
    public string Usage { get => _usage; set => Set(ref _usage, value); }
}

public sealed class Settings
{
    public bool SendEnabled { get; set; } = true;
    public int CaseMode { get; set; } = 3;      // 0=sıcaklık, 2=kullanım, 3=otomatik
    public bool Fahrenheit { get; set; }
    public string Language { get; set; }        // null = sistem diline göre
    public Dictionary<string, string> FanNames { get; set; } = new();
    public string CloseAction { get; set; }     // null = sor, "tray", "exit"
    public bool StartInTray { get; set; }
    public string CaseId { get; set; }
    public string CoolerId { get; set; }

    public static string Dir => Path.Combine(
        Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } x ? x
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config"),
        "sevilen-monitor");
    private static string PathFile => Path.Combine(Dir, "settings.json");

    public static Settings Load()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(PathFile)) ?? new Settings(); }
        catch { return new Settings(); }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(PathFile, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }
}

public sealed class MainVm : Observable
{
    public ObservableCollection<object> Tiles { get; } = new();
    public GroupVm CpuGroup { get; }
    public GroupVm GpuGroup { get; }
    public ObservableCollection<DiskVm> Disks { get; } = new();
    public ObservableCollection<FanVm> Fans { get; } = new();
    public readonly TileVm Mem, Fan, Board, TotalPower;

    private string _fansNote = "", _subtitle = "", _sensorStatus = "", _caseStatus = "", _coolerStatus = "", _coolerLine = "", _banner = "";
    private IBrush _sensorDot = Pal.Fog, _caseDot = Pal.Fog, _coolerDot = Pal.Fog, _bannerBrush = Pal.Mist;
    private bool _send, _fahr, _auto, _tray, _fanCtl, _permButton;
    private int _mode = 3, _fanMode;

    public string FansNote { get => _fansNote; set => Set(ref _fansNote, value); }
    public string Subtitle { get => _subtitle; set => Set(ref _subtitle, value); }
    public string SensorStatus { get => _sensorStatus; set => Set(ref _sensorStatus, value); }
    public string CaseStatus { get => _caseStatus; set => Set(ref _caseStatus, value); }
    public string CoolerStatus { get => _coolerStatus; set => Set(ref _coolerStatus, value); }
    public string CoolerLine { get => _coolerLine; set => Set(ref _coolerLine, value); }
    public string Banner { get => _banner; set => Set(ref _banner, value); }
    public IBrush SensorDot { get => _sensorDot; set => Set(ref _sensorDot, value); }
    public IBrush CaseDot { get => _caseDot; set => Set(ref _caseDot, value); }
    public IBrush CoolerDot { get => _coolerDot; set => Set(ref _coolerDot, value); }
    public IBrush BannerBrush { get => _bannerBrush; set => Set(ref _bannerBrush, value); }
    public bool PermButtonVisible { get => _permButton; set => Set(ref _permButton, value); }

    // Fan modu: 0 = Otomatik (BIOS eğrisi), 1 = Manuel, 2 = Turbo (%100). Her açılışta Otomatik başlar.
    public int FanMode { get => _fanMode; set { if (Set(ref _fanMode, value)) { Raise(nameof(FanAuto)); Raise(nameof(FanManual)); Raise(nameof(FanTurbo)); FanModeChanged?.Invoke(); } } }
    public bool FanAuto { get => _fanMode == 0; set { if (value) FanMode = 0; } }
    public bool FanManual { get => _fanMode == 1; set { if (value) FanMode = 1; } }
    public bool FanTurbo { get => _fanMode == 2; set { if (value) FanMode = 2; } }
    public bool FanControlVisible { get => _fanCtl; set => Set(ref _fanCtl, value); }
    public event Action FanModeChanged;

    public bool SendEnabled { get => _send; set { if (Set(ref _send, value)) Changed?.Invoke(); } }
    public bool Fahrenheit { get => _fahr; set { if (Set(ref _fahr, value)) Changed?.Invoke(); } }
    public bool AutoStartEnabled { get => _auto; set { if (Set(ref _auto, value)) AutoStartToggled?.Invoke(value); } }
    public bool StartInTray { get => _tray; set { if (Set(ref _tray, value)) Changed?.Invoke(); } }
    public int Mode { get => _mode; set { if (Set(ref _mode, value)) { Raise(nameof(ModeAuto)); Raise(nameof(ModeTemp)); Raise(nameof(ModeUsage)); Changed?.Invoke(); } } }
    public bool ModeAuto { get => _mode == 3; set { if (value) Mode = 3; } }
    public bool ModeTemp { get => _mode == 0; set { if (value) Mode = 0; } }
    public bool ModeUsage { get => _mode == 2; set { if (value) Mode = 2; } }

    public event Action Changed;
    public event Action<bool> AutoStartToggled;
    public void SetAutoStartSilently(bool v) { _auto = v; Raise(nameof(AutoStartEnabled)); }

    public MainVm()
    {
        TileVm T(string key, string unit, IBrush accent) => new() { TitleKey = key, Unit = unit, Accent = accent };
        Mem = T("t_mem", "%", Pal.Teal);
        Fan = T("t_fan", "rpm", Pal.Sky);
        Board = T("t_board", "°C", Pal.Lime);
        TotalPower = T("t_total_power", "W", Pal.Rose);
        CpuGroup = new GroupVm { Title = "CPU", Accent = Pal.Coral };
        GpuGroup = new GroupVm { Title = "GPU", Accent = Pal.Violet };
        Tiles.Add(CpuGroup); Tiles.Add(GpuGroup); Tiles.Add(TotalPower); Tiles.Add(Mem); Tiles.Add(Fan); Tiles.Add(Board);
    }

    public void RefreshTitles()
    {
        foreach (var t in Tiles) { (t as TileVm)?.RefreshTitle(); (t as GroupVm)?.RefreshTitle(); }
        Raise(nameof(L));
    }

    /// <summary>XAML'deki çeviri bağlamaları için: {Binding L[anahtar]}.</summary>
    public Loc L => Loc.I;
}
