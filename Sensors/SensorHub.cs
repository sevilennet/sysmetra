using LibreHardwareMonitor.Hardware;

namespace SevilenMonitor.Sensors;

public sealed class FanInfo
{
    public string Name = "", Source = "";
    public int Value;                 // devir (rpm) ya da sıvı sıcaklığı (°C)
    public bool IsPump, IsTemp;
    public string Key = "";           // donanım kimliği + ad (denetim eşlemesi için)
    public bool CanControl;           // yazılımdan hız verilebiliyor mu
    public int ControlPct = -1;       // şu anki PWM yüzdesi (biliniyorsa)
}

public sealed class DiskInfo
{
    public string Brand = "", Model = "";
    public int Temp, UsedPct, HealthPct;
    public bool TempOk, UsedOk, HealthOk;

    public static string GuessBrandOf(string n) => SensorHub.GuessBrand(n);
}

/// <summary>Tek bir okuma anının tüm değerleri. İki ekran aynı veriyi paylaşır.</summary>
public sealed class Snapshot
{
    public int CpuTemp, GpuTemp, CpuLoad, GpuLoad, MemLoad, BoardTemp;
    public int FanRpm, CpuPowerW, GpuPowerW;
    public bool GpuPowerOk;
    public double GpuMemUsedMB, GpuMemTotalMB;   // ekran kartı belleği (VRAM)
    public bool GpuMemOk;
    public int DiskTemp;                        // en sıcak disk
    public bool DiskTempOk;
    public List<DiskInfo> DiskList = new();
    public List<FanInfo> FanList = new();
    public double CpuClockMHz;
    public string CpuName = "", GpuName = "", BoardName = "";
    public bool CpuTempOk, GpuTempOk;
    public List<string> FanNames = new();
}

/// <summary>
/// LibreHardwareMonitor üzerinden sensörleri okur. ARC Monitor (CPUID SDK) ve
/// CPU COOLER (LibreHardwareMonitor arayüzü) yazılımlarının ayrı ayrı yaptığı işin tek kopyası.
/// </summary>
public sealed class SensorHub : IDisposable
{
    private readonly Computer _pc;
    private bool _open;
    private readonly Fallback _fb = new();
    public string Error { get; private set; }

    public SensorHub()
    {
        _pc = new Computer
        {
            IsCpuEnabled = true,
            IsGpuEnabled = true,
            IsMemoryEnabled = true,
            IsMotherboardEnabled = true,
            IsControllerEnabled = true,   // AIO/pompa/fan denetleyicileri (Corsair, NZXT, Aquacomputer vb., salt okuma)
            IsNetworkEnabled = false,
            IsStorageEnabled = true,
        };
    }

    public bool Open()
    {
        try { _pc.Open(); _open = true; return true; }
        catch (Exception ex) { Error = ex.Message; return false; }
    }

    private static IEnumerable<IHardware> Walk(IHardware h)
    {
        yield return h;
        foreach (var s in h.SubHardware)
            foreach (var x in Walk(s)) yield return x;
    }

    private bool _diskRead;
    private readonly Dictionary<string, ISensor> _controls = new();

    /// <summary>Hiçbir fan/pompa bunun altına indirilemez: fanlar asla tamamen kapatılamaz.</summary>
    public const int MinFanPct = 35;

    /// <summary>Bir fana/pompaya yazılımdan hız verir (yüzde, en az MinFanPct). Desteklenmiyorsa false döner.</summary>
    public bool SetFan(string key, float percent)
    {
        if (!_controls.TryGetValue(key, out var s) || s.Control == null) return false;
        try { s.Control.SetSoftware(Math.Clamp(percent, MinFanPct, 100)); return true; }
        catch { return false; }
    }

    /// <summary>Tüm fanları donanımın/BIOS'un kendi otomatik eğrisine geri verir.</summary>
    public void ResetFans()
    {
        foreach (var s in _controls.Values)
            try { s.Control?.SetDefault(); } catch { }
    }

    /// <summary>Tanı: SM_DUMP ortam değişkeniyle tüm disk sensörlerini dosyaya yazar.</summary>
    public void DumpAll(string path)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var h in _pc.Hardware)
            foreach (var x in Walk(h))
            {
                x.Update();
                foreach (var s in x.Sensors.Where(s => s.SensorType is SensorType.Fan or SensorType.Control or SensorType.SmallData))
                    sb.AppendLine($"{x.HardwareType} | {x.Name} | {s.SensorType} | {s.Name} | {s.Value} | ctl={(s.Control != null)}");
            }
        System.IO.File.WriteAllText(path, sb.ToString());
    }

    /// <summary>Model adından üretici tahmini (LibreHardwareMonitor yalnızca model adı verir).</summary>
    public static string GuessBrand(string name)
    {
        var n = (name ?? "").Trim();
        string u = n.ToUpperInvariant();
        (string prefix, string brand)[] map =
        {
            ("ST", "Seagate"), ("SEAGATE", "Seagate"), ("WDC", "Western Digital"), ("WD", "Western Digital"),
            ("SAMSUNG", "Samsung"), ("MZ", "Samsung"), ("KINGSTON", "Kingston"), ("SA400", "Kingston"), ("SNV", "Kingston"), ("SKC", "Kingston"),
            ("CRUCIAL", "Crucial"), ("CT", "Crucial"), ("SANDISK", "SanDisk"), ("TOSHIBA", "Toshiba"), ("KIOXIA", "Kioxia"),
            ("INTEL", "Intel"), ("SOLIDIGM", "Solidigm"), ("HGST", "HGST"), ("HITACHI", "Hitachi"), ("ADATA", "ADATA"), ("XPG", "ADATA"),
            ("CORSAIR", "Corsair"), ("MICRON", "Micron"), ("SK HYNIX", "SK hynix"), ("HFS", "SK hynix"), ("PM9", "Samsung"),
            ("LEXAR", "Lexar"), ("PNY", "PNY"), ("PATRIOT", "Patriot"), ("TEAM", "TeamGroup"), ("GIGABYTE", "Gigabyte"),
            ("MSI", "MSI"), ("SABRENT", "Sabrent"), ("NETAC", "Netac"), ("TRANSCEND", "Transcend"), ("PHISON", "Phison"),
        };
        foreach (var (p, b) in map)
            if (u.StartsWith(p)) return b;
        return "";
    }

    private static int I(float? v) => v.HasValue && !float.IsNaN(v.Value) ? (int)Math.Round(v.Value) : 0;

    public Snapshot Read()
    {
        var snap = new Snapshot();
        if (!_open) { _fb.Fill(snap, false, false, false); return snap; }   // sürücü/yönetici yok: sürücüsüz yedek yolu

        var all = new List<IHardware>();
        // Her donanım TEK kez güncellenir (Walk kökü de verir). Art arda iki güncelleme,
        // güç gibi zaman farkına dayalı sensörlerde 0 W / anlamsız değer üretiyordu.
        // Diskler (SMART okuması) pahalıdır: yalnızca program açılırken BİR kez okunur, sonra tekrar okunmaz.
        bool diskDue = !_diskRead;
        _diskRead = true;
        foreach (var h in _pc.Hardware)
            foreach (var x in Walk(h))
            {
                if (x.HardwareType != HardwareType.Storage || diskDue) x.Update();
                all.Add(x);
            }

        // --- CPU ---
        var cpu = all.FirstOrDefault(h => h.HardwareType == HardwareType.Cpu);
        if (cpu != null)
        {
            snap.CpuName = cpu.Name;
            var temps = cpu.Sensors.Where(s => s.SensorType == SensorType.Temperature && s.Value.HasValue).ToList();
            var t = temps.FirstOrDefault(s => s.Name.Contains("Tctl") || s.Name.Contains("Package"))
                    ?? temps.FirstOrDefault();
            if (t != null) { snap.CpuTemp = I(t.Value); snap.CpuTempOk = true; }

            var load = cpu.Sensors.FirstOrDefault(s => s.SensorType == SensorType.Load && s.Name.Contains("Total"))
                       ?? cpu.Sensors.FirstOrDefault(s => s.SensorType == SensorType.Load);
            snap.CpuLoad = I(load?.Value);

            var pw = cpu.Sensors.FirstOrDefault(s => s.SensorType == SensorType.Power && s.Name.Contains("Package"))
                     ?? cpu.Sensors.FirstOrDefault(s => s.SensorType == SensorType.Power);
            snap.CpuPowerW = I(pw?.Value);

            var clocks = cpu.Sensors.Where(s => s.SensorType == SensorType.Clock && s.Name.Contains("Core") && s.Value.HasValue)
                            .Select(s => (double)s.Value.Value).ToList();
            if (clocks.Count > 0) snap.CpuClockMHz = clocks.Average();
        }

        // --- GPU: ayrık (RX/RTX) ekran kartını entegre grafiğe tercih et ---
        var gpus = all.Where(h => h.HardwareType is HardwareType.GpuAmd or HardwareType.GpuNvidia or HardwareType.GpuIntel).ToList();
        var gpu = gpus.FirstOrDefault(g => !g.Name.Contains("(TM) Graphics") && !g.Name.Contains("Intel"))
                  ?? gpus.FirstOrDefault();
        if (gpu != null)
        {
            snap.GpuName = gpu.Name;
            var gt = gpu.Sensors.FirstOrDefault(s => s.SensorType == SensorType.Temperature && s.Value.HasValue && s.Name.Contains("Core"))
                     ?? gpu.Sensors.FirstOrDefault(s => s.SensorType == SensorType.Temperature && s.Value.HasValue);
            if (gt != null) { snap.GpuTemp = I(gt.Value); snap.GpuTempOk = true; }
            var gl = gpu.Sensors.FirstOrDefault(s => s.SensorType == SensorType.Load && s.Name.Contains("Core"))
                     ?? gpu.Sensors.FirstOrDefault(s => s.SensorType == SensorType.Load);
            snap.GpuLoad = I(gl?.Value);
            // Ekran kartı gücü: sürücünün bildirdiği "Package"/"Total Board Power"; yoksa ilk güç sensörü
            var gpw = gpu.Sensors.Where(s => s.SensorType == SensorType.Power && s.Value.HasValue).ToList();
            var gp = gpw.FirstOrDefault(s => s.Name.Contains("Board", StringComparison.OrdinalIgnoreCase))
                     ?? gpw.FirstOrDefault(s => s.Name.Contains("Package", StringComparison.OrdinalIgnoreCase))
                     ?? gpw.FirstOrDefault();
            if (gp != null) { snap.GpuPowerW = I(gp.Value); snap.GpuPowerOk = true; }

            // Ekran kartı belleği: ayrılmış (dedicated) VRAM tercih edilir; MB cinsinden
            var vmem = gpu.Sensors.Where(s => s.SensorType == SensorType.SmallData && s.Value.HasValue).ToList();
            bool Has(ISensor s, string w) => s.Name.Contains(w, StringComparison.OrdinalIgnoreCase);
            var mUsed = vmem.FirstOrDefault(s => Has(s, "Dedicated") && Has(s, "Used")) ?? vmem.FirstOrDefault(s => Has(s, "Memory Used"));
            var mTotal = vmem.FirstOrDefault(s => Has(s, "Dedicated") && Has(s, "Total")) ?? vmem.FirstOrDefault(s => Has(s, "Memory Total"));
            var mFree = vmem.FirstOrDefault(s => Has(s, "Memory Free"));
            if (mUsed != null)
            {
                snap.GpuMemUsedMB = mUsed.Value!.Value;
                snap.GpuMemTotalMB = mTotal?.Value ?? (mFree?.Value is float fr ? snap.GpuMemUsedMB + fr : 0);
                snap.GpuMemOk = true;
            }
        }

        // --- Bellek ---
        var mem = all.FirstOrDefault(h => h.HardwareType == HardwareType.Memory);
        var ml = mem?.Sensors.FirstOrDefault(s => s.SensorType == SensorType.Load && s.Name == "Memory")
                 ?? mem?.Sensors.FirstOrDefault(s => s.SensorType == SensorType.Load);
        snap.MemLoad = I(ml?.Value);

        // --- Diskler: NVMe/SSD/HDD sıcaklığı ve doluluk ---
        foreach (var d in all.Where(h => h.HardwareType == HardwareType.Storage))
        {
            var di = new DiskInfo { Model = d.Name, Brand = GuessBrand(d.Name) };
            var temps = d.Sensors.Where(s => s.SensorType == SensorType.Temperature && s.Value.HasValue && s.Value > 0).ToList();
            var dt = temps.FirstOrDefault(s => s.Name.Equals("Temperature", StringComparison.OrdinalIgnoreCase))
                     ?? temps.FirstOrDefault();
            if (dt != null) { di.Temp = I(dt.Value); di.TempOk = true; }
            var used = d.Sensors.FirstOrDefault(s => s.SensorType == SensorType.Load && s.Name.Contains("Used") && s.Value.HasValue);
            if (used != null) { di.UsedPct = I(used.Value); di.UsedOk = true; }

            // Sağlık: SMART/NVMe'den yaşam yüzdesi (yalnızca sürücü bildiriyorsa)
            var lv = d.Sensors.Where(s => s.SensorType == SensorType.Level && s.Value.HasValue).ToList();
            var life = lv.FirstOrDefault(s => s.Name.Contains("Remaining Life", StringComparison.OrdinalIgnoreCase))
                       ?? lv.FirstOrDefault(s => s.Name.Equals("Life", StringComparison.OrdinalIgnoreCase));
            var usedLife = lv.FirstOrDefault(s => s.Name.Contains("Percentage Used", StringComparison.OrdinalIgnoreCase));
            var spare = lv.FirstOrDefault(s => s.Name.Contains("Available Spare", StringComparison.OrdinalIgnoreCase));
            if (life != null) { di.HealthPct = I(life.Value); di.HealthOk = true; }
            else if (usedLife != null) { di.HealthPct = Math.Max(0, 100 - I(usedLife.Value)); di.HealthOk = true; }
            else if (spare != null) { di.HealthPct = I(spare.Value); di.HealthOk = true; }

            snap.DiskList.Add(di);
            if (di.TempOk && (!snap.DiskTempOk || di.Temp > snap.DiskTemp)) { snap.DiskTemp = di.Temp; snap.DiskTempOk = true; }
        }

        // --- Anakart: sıcaklık + fanlar (SuperIO alt donanımı dahil) ---
        var board = all.FirstOrDefault(h => h.HardwareType == HardwareType.Motherboard);
        if (board != null) snap.BoardName = board.Name;
        var boardParts = all.Where(h => h.HardwareType is HardwareType.Motherboard or HardwareType.SuperIO
                                         or HardwareType.EmbeddedController).ToList();
        var bt = boardParts.SelectMany(h => h.Sensors)
                           .Where(s => s.SensorType == SensorType.Temperature && s.Value.HasValue && s.Value > 0)
                           .ToList();
        var bsel = bt.FirstOrDefault(s => s.Name.Contains("System") || s.Name.Contains("Motherboard"))
                   ?? bt.FirstOrDefault();
        snap.BoardTemp = I(bsel?.Value);

        var fans = boardParts.SelectMany(h => h.Sensors)
                             .Where(s => s.SensorType == SensorType.Fan && s.Value.HasValue)
                             .ToList();
        foreach (var f in fans) snap.FanNames.Add($"{f.Name}: {I(f.Value)}");

        // Evrensel liste: anakart yuvaları + ekran kartı + AIO/pompa denetleyicileri (varsa) — her fan ve pompa
        foreach (var h in all)
        {
            foreach (var s in h.Sensors)
            {
                if (!s.Value.HasValue) continue;
                bool isFan = s.SensorType == SensorType.Fan;
                bool coolant = s.SensorType == SensorType.Temperature &&
                               (s.Name.Contains("Coolant", StringComparison.OrdinalIgnoreCase) || s.Name.Contains("Liquid", StringComparison.OrdinalIgnoreCase)
                                || s.Name.Contains("Water", StringComparison.OrdinalIgnoreCase));
                if (!isFan && !coolant) continue;
                string src = h.HardwareType is HardwareType.SuperIO or HardwareType.Motherboard or HardwareType.EmbeddedController ? "" : h.Name;
                string key = h.Identifier + "|" + s.Name;
                // Aynı donanımda aynı adlı "Control" sensörü varsa bu fana yazılımdan hız verilebilir
                var ctl = isFan ? h.Sensors.FirstOrDefault(c => c.SensorType == SensorType.Control && c.Name == s.Name && c.Control != null) : null;
                if (ctl != null) _controls[key] = ctl;
                snap.FanList.Add(new FanInfo
                {
                    Name = s.Name, Source = src, Value = I(s.Value), IsTemp = !isFan, Key = key,
                    IsPump = s.Name.Contains("Pump", StringComparison.OrdinalIgnoreCase) || s.Name.Contains("AIO", StringComparison.OrdinalIgnoreCase),
                    CanControl = ctl != null, ControlPct = ctl?.Value.HasValue == true ? I(ctl.Value) : -1,
                });
            }
        }
        var fan = fans.FirstOrDefault(s => s.Name.Contains("CPU", StringComparison.OrdinalIgnoreCase) && s.Value > 0)
                  ?? fans.FirstOrDefault(s => s.Name.Contains("Pump", StringComparison.OrdinalIgnoreCase) && s.Value > 0)
                  ?? fans.FirstOrDefault(s => s.Value > 0);
        snap.FanRpm = I(fan?.Value);
        // LibreHardwareMonitor'ın bulamadığı alanlar sürücüsüz yedeklerle doldurulur
        _fb.Fill(snap, cpu != null && snap.CpuLoad > 0 || cpu != null, mem != null && snap.MemLoad > 0, gpu != null && gpu.Sensors.Any(x => x.SensorType == SensorType.Load));
        return snap;
    }

    public void Dispose()
    {
        try { if (_open) _pc.Close(); } catch { }
    }
}
