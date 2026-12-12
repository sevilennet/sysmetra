using LibreHardwareMonitor.Hardware;

namespace SevilenMonitor.Sensors;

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
    public int FanRpm, CpuPowerW;
    public int DiskTemp;                        // en sıcak disk
    public bool DiskTempOk;
    public List<DiskInfo> DiskList = new();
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
    public string Error { get; private set; }

    public SensorHub()
    {
        _pc = new Computer
        {
            IsCpuEnabled = true,
            IsGpuEnabled = true,
            IsMemoryEnabled = true,
            IsMotherboardEnabled = true,
            IsControllerEnabled = false,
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

    /// <summary>Tanı: SM_DUMP ortam değişkeniyle tüm disk sensörlerini dosyaya yazar.</summary>
    public void DumpAll(string path)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var h in _pc.Hardware)
            foreach (var x in Walk(h))
            {
                x.Update();
                if (x.HardwareType != HardwareType.Storage) continue;
                foreach (var s in x.Sensors)
                    sb.AppendLine($"{x.Name} | {s.SensorType} | {s.Name} | {s.Value}");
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
        if (!_open) return snap;

        var all = new List<IHardware>();
        // Her donanım TEK kez güncellenir (Walk kökü de verir). Art arda iki güncelleme,
        // güç gibi zaman farkına dayalı sensörlerde 0 W / anlamsız değer üretiyordu.
        foreach (var h in _pc.Hardware)
            foreach (var x in Walk(h)) { x.Update(); all.Add(x); }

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
        var fan = fans.FirstOrDefault(s => s.Name.Contains("CPU", StringComparison.OrdinalIgnoreCase) && s.Value > 0)
                  ?? fans.FirstOrDefault(s => s.Name.Contains("Pump", StringComparison.OrdinalIgnoreCase) && s.Value > 0)
                  ?? fans.FirstOrDefault(s => s.Value > 0);
        snap.FanRpm = I(fan?.Value);
        return snap;
    }

    public void Dispose()
    {
        try { if (_open) _pc.Close(); } catch { }
    }
}
