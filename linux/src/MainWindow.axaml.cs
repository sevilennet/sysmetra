using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using SevilenMonitor.Devices;
using SevilenMonitor.Platform;
using SevilenMonitor.Sensors;
using SevilenMonitor.UI;

namespace SevilenMonitor;

public partial class MainWindow : Window
{
    private readonly MainVm _vm = new();
    private readonly Settings _cfg;
    private readonly SensorHub _hub = new();
    private readonly CaseDisplay _case = new();
    private readonly CoolerDisplay _cooler = new();
    private readonly ProcessStats _procStats = new();
    private readonly Dictionary<string, double> _manualPct = new();
    private Snapshot _last = new();
    private bool _sensorsOk, _loading = true, _topBusy, _reallyExit, _shutDown;
    private DateTime _lastCoolerSend = DateTime.MinValue;
    private string _autoStartError, _permMessage;

    public bool ReallyExit { get => _reallyExit; set => _reallyExit = value; }

    public MainWindow() : this(Settings.Load(), false) { }

    public MainWindow(Settings cfg, bool startHidden)
    {
        _cfg = cfg;
        InitializeComponent();
        DataContext = _vm;

        Loc.I.Set(_cfg.Language ?? Loc.Detect());
        ApplyDirection();
        BuildLanguageMenu();

        if (HidRaw.TryParseId(_cfg.CaseId, out int cv, out int cp)) _case.SetId(cv, cp);
        if (HidRaw.TryParseId(_cfg.CoolerId, out int kv, out int kp)) _cooler.SetId(kv, kp);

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
            ProbeTick();
        };
        _vm.FanModeChanged += () =>
        {
            if (_vm.FanMode == 0) _hub.ResetFans();   // Otomatik: donanımın kendi eğrisine dön
            else ApplyFans();
            UpdateFans(_last);
        };
        _vm.AutoStartToggled += on =>
        {
            if (_loading) return;
            if (!AutoStart.Set(on, out var err)) { _vm.SetAutoStartSilently(!on); _autoStartError = err; }
            else _autoStartError = null;
            ProbeTick();
        };
        ApplyDisplaySettings();

        _sensorsOk = _hub.Open();
        _vm.SensorDot = _sensorsOk ? Pal.Green : Pal.Red;
        RefreshSensorStatus();

        var sensorTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1000) };
        sensorTimer.Tick += (_, _) => SensorTick();
        sensorTimer.Start();
        var caseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        caseTimer.Tick += (_, _) => CaseTick();
        caseTimer.Start();
        var probeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        probeTimer.Tick += (_, _) => ProbeTick();
        probeTimer.Start();
        var topTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        topTimer.Tick += async (_, _) =>
        {
            if (!UiVisible || _topBusy) return;
            _topBusy = true;
            try { ApplyTop(await Task.Run(_procStats.Sample)); } catch { } finally { _topBusy = false; }
        };
        topTimer.Start();

        SensorTick(); ProbeTick();
        PropertyChanged += (_, e) =>
        {
            if (e.Property == WindowStateProperty || e.Property == IsVisibleProperty) UpdateAuroraState();
        };
        if (startHidden) { ShowInTaskbar = false; }
    }

    // ---------- Görünürlük ----------
    private bool UiVisible => IsVisible && WindowState != WindowState.Minimized;

    public void ShowFromOutside()
    {
        ShowInTaskbar = true;
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        UpdateAuroraState();
        SensorTick();
    }

    public void HideToTray()
    {
        ShowInTaskbar = false;
        Hide();
        UpdateAuroraState();
    }

    private void UpdateAuroraState()
    {
        var aurora = this.FindControl<Canvas>("Aurora");
        if (aurora != null) aurora.IsVisible = UiVisible;
        if (!UiVisible) Dispatcher.UIThread.Post(() => GC.Collect(2, GCCollectionMode.Forced, true, true), DispatcherPriority.Background);
    }

    // ---------- Kapanış ----------
    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        if (_reallyExit) { base.OnClosing(e); return; }
        e.Cancel = true;
        string action = _cfg.CloseAction;
        if (action != "tray" && action != "exit")
        {
            var dlg = new CloseDialog();
            var res = await dlg.ShowDialog<CloseDialog.Choice>(this);
            if (res == CloseDialog.Choice.Cancel) return;
            action = res == CloseDialog.Choice.Background ? "tray" : "exit";
            if (dlg.Remember) { _cfg.CloseAction = action; _cfg.Save(); }
        }
        if (action == "tray") { HideToTray(); return; }
        _reallyExit = true;
        (Application.Current as App)?.Quit();
    }

    /// <summary>Çıkışta: fanları otomatiğe ver, kasa ekranını bekleme düzenine al, cihazları kapat.</summary>
    public void Shutdown()
    {
        if (_shutDown) return;
        _shutDown = true;
        try { _hub.ResetFans(); } catch { }
        try { if (_vm.SendEnabled) _case.SendShutdownFrame(); } catch { }
        _case.Dispose(); _cooler.Dispose(); _hub.Dispose();
    }

    // ---------- Dil ----------
    private void ApplyDirection()
    {
        var root = this.FindControl<Grid>("Root");
        if (root != null) root.FlowDirection = Loc.I.IsRtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var flag = this.FindControl<Image>("FlagImg");
        if (flag != null) { flag.Source = Loc.I.Flag; ToolTip.SetTip(flag, Loc.I.LanguageName); }
    }

    private void BuildLanguageMenu()
    {
        var panel = this.FindControl<WrapPanel>("LangPanel");
        panel.Children.Clear();
        foreach (var (code, name) in Loc.Languages)
        {
            var b = new RadioButton
            {
                Content = new Image { Source = Loc.FlagOf(code), Width = 32, Height = 21, Stretch = Stretch.UniformToFill },
                GroupName = "lang", Tag = code, IsChecked = code == Loc.I.Code, Margin = new Thickness(0, 0, 8, 8),
                FlowDirection = FlowDirection.LeftToRight,
            };
            b.Classes.Add("chip");
            ToolTip.SetTip(b, name);
            b.Click += (s, _) =>
            {
                var c = (string)((RadioButton)s!).Tag!;
                Loc.I.Set(c);
                _cfg.Language = c; _cfg.Save();
                ApplyDirection();
                _vm.RefreshTitles();
                RefreshSensorStatus();
                (Application.Current as App)?.RefreshTrayTexts();
                SensorTick(); ProbeTick();
                this.FindControl<Button>("LangBtn")?.Flyout?.Hide();
            };
            panel.Children.Add(b);
        }
    }

    private void RefreshSensorStatus() =>
        _vm.SensorStatus = _sensorsOk ? Loc.I["sensors_ok"] : Loc.I.F("sensors_fail", _hub.Error ?? "?");

    private void AboutBtn_Click(object sender, RoutedEventArgs e) =>
        new AboutWindow(_cfg, _case, _cooler).ShowDialog(this);

    private async void PermBtn_Click(object sender, RoutedEventArgs e)
    {
        _vm.PermButtonVisible = false;
        var (ok, msg) = await PermissionSetup.RunAsync();
        _permMessage = ok ? null : msg;
        await Task.Delay(1500);
        _case.SetId(0, 0); _case.SetId(_cfg.CaseId != null && HidRaw.TryParseId(_cfg.CaseId, out var a, out var b) ? a : 0x5131, _cfg.CaseId != null && HidRaw.TryParseId(_cfg.CaseId, out _, out var b2) ? b2 : 0x2007);
        ProbeTick();
    }

    // ---------- Fan adı ----------
    private async void FanName_DoubleTapped(object sender, TappedEventArgs e)
    {
        if (sender is not Control c || c.DataContext is not FanVm v || string.IsNullOrEmpty(v.Key)) return;
        _cfg.FanNames.TryGetValue(v.Key, out var cur);
        var dlg = new RenameDialog(cur ?? "", v.Original);
        if (await dlg.ShowDialog<bool>(this) != true) return;
        if (string.IsNullOrWhiteSpace(dlg.Value)) _cfg.FanNames.Remove(v.Key); else _cfg.FanNames[v.Key] = dlg.Value;
        _cfg.Save();
        UpdateFans(_last);
    }

    // ---------- Ekranlar ----------
    private void ApplyDisplaySettings()
    {
        _case.Mode = _vm.Mode;
        _case.Fahrenheit = _vm.Fahrenheit;
    }

    private bool CanSend(out string reason)
    {
        reason = null;
        if (!_vm.SendEnabled) { reason = Loc.I["banner_off"]; return false; }
        return true;
    }

    private void CaseTick()
    {
        if (!CanSend(out _)) return;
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
            !present ? L["st_notfound"] : !sending ? L["st_ready"] : d.Connected ? L["st_connected"] : d.PermissionDenied ? L["perm_button"] + "…" : L["st_connecting"];
        _vm.CaseStatus = State(_case, c);
        _vm.CoolerStatus = State(_cooler, k);
        _vm.CaseDot = !c ? Pal.Red : (sending && _case.Connected ? Pal.Green : Pal.Fog);
        _vm.CoolerDot = !k ? Pal.Red : (sending && _cooler.Connected ? Pal.Green : Pal.Fog);

        bool denied = (c && _case.PermissionDenied) || (k && _cooler.PermissionDenied);
        // İzin düğmesi: ekranlara erişim yoksa ya da fan/CPU gücü izni hiç kurulmamışsa (yeniden giriş bekleyen durum hariç)
        bool fansNeed = _last.FanList.Any(f => f.NeedsPermission) && !PermissionSetup.NeedsRelogin();
        _vm.PermButtonVisible = denied || fansNeed;
        if (_autoStartError != null) { _vm.Banner = L.F("autostart_fail", _autoStartError); _vm.BannerBrush = Pal.Red; }
        else if (_permMessage != null) { _vm.Banner = _permMessage; _vm.BannerBrush = Pal.Red; }
        else if (denied) { _vm.Banner = L["perm_needed"]; _vm.BannerBrush = Pal.Amber; }
        else if (sending) { _vm.Banner = L["banner_managed"]; _vm.BannerBrush = Pal.Green; }
        else { _vm.Banner = reason; _vm.BannerBrush = Pal.Mist; }
    }

    // ---------- Sensörler ----------
    private void SensorTick()
    {
        try { _last = _hub.Read(); }
        catch (Exception ex) { _vm.SensorStatus = Loc.I.F("sensor_err", ex.Message); return; }
        var s = _last;
        var L = Loc.I;
        ApplyFans();
        if (CanSend(out _) && (DateTime.UtcNow - _lastCoolerSend).TotalMilliseconds > 900)
        { _lastCoolerSend = DateTime.UtcNow; _cooler.Send(_last); }
        if (!UiVisible) return;   // pencere görünmüyor: arayüz bağlamaları çalışmasın

        _vm.Subtitle = string.Join("  ·  ", new[] { s.CpuName, s.GpuName, s.BoardName }.Where(x => !string.IsNullOrWhiteSpace(x)));
        var cg = _vm.CpuGroup; cg.Name = s.CpuName;
        cg.Usage = s.CpuLoad.ToString(); cg.Fraction = s.CpuLoad;
        cg.Temp = s.CpuTempOk ? s.CpuTemp.ToString() : "–";
        cg.Power = s.CpuPowerOk ? s.CpuPowerW.ToString() : "–";
        cg.Sub = s.CpuClockMHz > 0 ? L.F("avg_clock", $"{s.CpuClockMHz:0}") : "";
        var gg = _vm.GpuGroup; gg.Name = s.GpuName;
        gg.Usage = s.GpuLoad.ToString(); gg.Fraction = s.GpuLoad;
        gg.Temp = s.GpuTempOk ? s.GpuTemp.ToString() : "–";
        gg.Power = s.GpuPowerOk ? s.GpuPowerW.ToString() : "–";
        gg.Sub = !s.GpuMemOk ? "" : $"VRAM {s.GpuMemUsedMB / 1024:0.0} / {s.GpuMemTotalMB / 1024:0.0} GB · %{s.GpuMemUsedMB / s.GpuMemTotalMB * 100:0}";

        _vm.Mem.Value = s.MemLoad.ToString(); _vm.Mem.Fraction = s.MemLoad;
        _vm.Fan.Value = s.FanRpm > 0 ? s.FanRpm.ToString() : "–"; _vm.Fan.Fraction = Math.Min(100, s.FanRpm / 20.0);
        _vm.Fan.Sub = s.FanNames.Count > 0 ? string.Join(", ", s.FanNames.Take(3)) : L["no_fan"];
        const int OtherWatts = 45;   // RAM, anakart, diskler, fanlar, USB: ölçülemeyen kısım için kaba pay
        bool anyPower = s.CpuPowerOk || s.GpuPowerOk;
        int total = (s.CpuPowerOk ? s.CpuPowerW : 0) + (s.GpuPowerOk ? s.GpuPowerW : 0) + OtherWatts;
        _vm.TotalPower.Value = anyPower ? total.ToString() : "–"; _vm.TotalPower.Fraction = Math.Min(100, total / 6.0);
        _vm.TotalPower.Sub = L.F("power_est", OtherWatts) + (s.CpuPowerOk ? "" : " · CPU –");
        _vm.Board.Value = s.BoardTempOk ? s.BoardTemp.ToString() : "–"; _vm.Board.Fraction = Math.Min(100, s.BoardTemp);
        _vm.Board.Sub = s.BoardName;
        UpdateDisks(s);
        UpdateFans(s);
        _vm.CoolerLine = $"CPU {s.CpuTemp}°C · GPU {s.GpuTemp}°C · CPU %{s.CpuLoad} · GPU %{s.GpuLoad} · RAM %{s.MemLoad} · {L["t_board"]} {s.BoardTemp}°C · {s.FanRpm} rpm";
    }

    private void ApplyTop(TopApps r)
    {
        static void Fill(ObservableCollection<TopApp> dst, List<TopApp> src)
        {
            if (dst.Count == src.Count && dst.Zip(src).All(p => p.First == p.Second)) return;
            dst.Clear(); foreach (var x in src) dst.Add(x);
        }
        Fill(_vm.CpuGroup.Top, r.Cpu); Fill(_vm.GpuGroup.Top, r.Gpu); Fill(_vm.Mem.Top, r.Ram);
    }

    /// <summary>Seçili fan modunu donanıma uygular. Hız hiçbir koşulda %35'in altına inmez; pompaya dokunulmaz.</summary>
    private void ApplyFans()
    {
        if (!_sensorsOk || _vm.FanMode == 0) return;
        // Isı koruması: Manuel modda CPU/GPU tehlikeli ısıya çıkarsa kendiliğinden Turbo'ya geç
        if (_vm.FanMode == 1 && ((_last.CpuTempOk && _last.CpuTemp >= 85) || (_last.GpuTempOk && _last.GpuTemp >= 88)))
        { _vm.FanMode = 2; return; }
        foreach (var f in _last.FanList.Where(f => f.CanControl && !f.IsPump))
        {
            if (_vm.FanMode == 2) _hub.SetFan(f.Key, 100);
            else _hub.SetFan(f.Key, _manualPct.TryGetValue(f.Key, out var p) ? (float)p : Math.Max(f.ControlPct, 60));
        }
    }

    private void UpdateFans(Snapshot s)
    {
        var L = Loc.I;
        var live = s.FanList.Where(f => f.IsTemp || f.Value > 0).OrderByDescending(f => f.IsPump).ThenBy(f => f.IsTemp).ToList();
        int idle = s.FanList.Count(f => !f.IsTemp && f.Value <= 0);
        while (_vm.Fans.Count > live.Count) _vm.Fans.RemoveAt(_vm.Fans.Count - 1);
        while (_vm.Fans.Count < live.Count) _vm.Fans.Add(new FanVm());
        bool anyControl = s.FanList.Any(f => f.CanControl);
        _vm.FanControlVisible = anyControl;
        for (int i = 0; i < live.Count; i++)
        {
            var f = live[i]; var v = _vm.Fans[i];
            v.Key = f.Key; v.CanControl = f.CanControl;
            v.SliderVisible = f.CanControl && _vm.FanMode == 1;
            v.PctChanged = null;
            if (f.CanControl && _manualPct.TryGetValue(f.Key, out var saved)) v.Pct = saved;
            else if (f.CanControl && f.ControlPct >= SensorHub.MinFanPct && !_manualPct.ContainsKey(f.Key)) v.Pct = f.ControlPct;
            v.PctChanged = (k, p) => { _manualPct[k] = p; ApplyFans(); };
            string orig = f.Source.Length > 0 ? $"{f.Name} · {f.Source}" : f.Name;
            bool custom = _cfg.FanNames.TryGetValue(f.Key, out var cn) && !string.IsNullOrWhiteSpace(cn);
            bool pumpLike = f.IsPump || (custom && (cn.Contains("pomp", StringComparison.OrdinalIgnoreCase) || cn.Contains("pump", StringComparison.OrdinalIgnoreCase)));
            v.Name = (pumpLike ? "💧 " : "") + (custom ? cn : orig);
            v.Original = orig;
            v.Value = f.IsTemp ? $"{f.Value} °C" : $"{f.Value} rpm";
            v.ValueBrush = f.IsTemp ? Pal.Sky : f.IsPump ? Pal.Teal : Pal.White;
        }
        var notes = new List<string>();
        if (s.FanList.Any(f => f.IsPump && f.Value > 0)) notes.Add(L["pump_note"]);
        if (s.FanList.Any(f => f.NeedsPermission) || (!s.CpuPowerOk && PermissionSetup.RulesInstalled))
            notes.Add(PermissionSetup.NeedsRelogin() ? L["relogin"] : L["perm_needed"]);
        if (idle > 0) notes.Add(L.F("fans_idle", idle));
        _vm.FansNote = string.Join(" · ", notes);
    }

    private void UpdateDisks(Snapshot s)
    {
        var L = Loc.I;
        while (_vm.Disks.Count > s.DiskList.Count) _vm.Disks.RemoveAt(_vm.Disks.Count - 1);
        while (_vm.Disks.Count < s.DiskList.Count) _vm.Disks.Add(new DiskVm());
        for (int i = 0; i < s.DiskList.Count; i++)
        {
            var d = s.DiskList[i]; var v = _vm.Disks[i];
            v.Brand = string.IsNullOrEmpty(d.Brand) ? d.Device : $"{d.Brand} · {SizeText(d.SizeBytes)}";
            v.Model = d.Model;
            v.Temp = d.TempOk ? $"{d.Temp} °C" : "–";
            v.TempBrush = !d.TempOk ? Pal.Fog : d.Temp >= 60 ? Pal.Coral : d.Temp >= 50 ? Pal.Amber : Pal.Lime;
            v.Used = d.UsedOk ? d.UsedPct : 0;
            v.Usage = d.UsedOk ? $"{d.UsedPct} % {L["used"]}" : L["not_mounted"];
        }
    }

    private static string SizeText(long b) => b >= 1_000_000_000_000 ? $"{b / 1e12:0.#} TB" : $"{b / 1e9:0} GB";
}
