using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace SevilenMonitor.Sensors;

/// <summary>
/// Linux sensör okuyucusu: yalnızca çekirdeğin /sys ve /proc arayüzlerini kullanır, sürücü kurmaz.
/// Windows sürümündeki LibreHardwareMonitor tabanlı SensorHub'ın karşılığıdır.
///   CPU: k10temp / zenpower / coretemp, /proc/stat, cpufreq, RAPL (powercap)
///   GPU: amdgpu (sysfs), NVIDIA (libnvidia-ml), Intel (i915/xe hwmon)
///   Anakart, fanlar: nct67xx / it87 / f71xxx / w83xxx ve AIO sürücüleri (hwmon)
///   Diskler: /sys/block + nvme / drivetemp hwmon + /proc/mounts
/// </summary>
public sealed class SensorHub : IDisposable
{
    public const int MinFanPct = 35;
    public string Error { get; private set; }

    private static readonly string[] SuperIoNames = { "nct", "it86", "it87", "it88", "f71", "w83", "asus" };
    private static readonly string[] AioNames = { "nzxt", "kraken", "corsair", "aquacomputer", "d5next", "hydro", "asetek" };

    private string _cpuHwmon, _cpuTempFile, _boardTempFile;
    private string _gpuDev, _gpuHwmon, _gpuVendor;
    private bool _nvml;
    private string _cpuName = "", _gpuName = "", _boardName = "";
    private readonly List<FanSrc> _fans = new();
    private List<DiskSrc> _disks = new();
    private DateTime _disksAt = DateTime.MinValue;

    private long _prevIdle, _prevTotal;
    private long _prevEnergy = -1; private DateTime _prevEnergyAt; private long _energyRange;
    private int _lastCpuPower;

    private sealed class FanSrc
    {
        public string Dir, Chip, Name, Key, Source; public int Ch; public bool IsPump, HasPwm, IsTemp;
    }
    private sealed class DiskSrc
    {
        public string Dev, Model, Brand, TempFile; public long Size;
    }

    // ---------------- Açılış ----------------
    public bool Open()
    {
        try
        {
            ScanHwmon();
            ScanGpu();
            _cpuName = CpuModelName();
            _boardName = Board();
            RestoreFansAfterCrash();
            return true;
        }
        catch (Exception ex) { Error = ex.Message; return false; }
    }

    private static string R(string path) { try { return File.ReadAllText(path).Trim(); } catch { return null; } }
    private static long? L(string path) => long.TryParse(R(path), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : null;

    private static IEnumerable<string> HwmonDirs() =>
        Directory.Exists("/sys/class/hwmon") ? Directory.GetDirectories("/sys/class/hwmon") : Array.Empty<string>();

    private void ScanHwmon()
    {
        _fans.Clear();
        _cpuTempFile = _boardTempFile = null;
        bool asus = (R("/sys/class/dmi/id/board_vendor") ?? "").Contains("ASUS", StringComparison.OrdinalIgnoreCase);
        foreach (var dir in HwmonDirs().OrderBy(d => d, StringComparer.Ordinal))
        {
            string name = R(Path.Combine(dir, "name")) ?? "";
            if (name is "k10temp" or "zenpower" or "coretemp" or "cpu_thermal")
            {
                _cpuHwmon = dir;
                _cpuTempFile ??= FindTemp(dir, "Tdie", "Tctl", "Package id 0") ?? FirstTemp(dir);
            }
            bool superIo = SuperIoNames.Any(n => name.StartsWith(n, StringComparison.OrdinalIgnoreCase));
            bool aio = AioNames.Any(n => name.Contains(n, StringComparison.OrdinalIgnoreCase));
            if (superIo) _boardTempFile ??= FindTemp(dir, "SYSTIN", "Motherboard", "MB Temp", "System");
            if (!superIo && !aio) continue;

            foreach (var f in Directory.GetFiles(dir, "fan*_input").OrderBy(NumOf))
            {
                int ch = NumOf(f);
                string label = R(Path.Combine(dir, $"fan{ch}_label"));
                string nice = label ?? (asus && name.StartsWith("nct679") ? AsusName(ch) : null) ?? $"Fan {ch}";
                bool pump = nice.Contains("pump", StringComparison.OrdinalIgnoreCase) || nice.Contains("AIO", StringComparison.OrdinalIgnoreCase)
                         || (aio && ch == 1 && label == null);
                _fans.Add(new FanSrc
                {
                    Dir = dir, Chip = name, Ch = ch, Name = nice, IsPump = pump, Key = $"{name}:fan{ch}",
                    Source = aio ? name : "",
                    HasPwm = superIo && File.Exists(Path.Combine(dir, $"pwm{ch}")) && File.Exists(Path.Combine(dir, $"pwm{ch}_enable")),
                });
            }
            if (aio)
                foreach (var t in Directory.GetFiles(dir, "temp*_input").OrderBy(NumOf))
                {
                    int ch = NumOf(t);
                    _fans.Add(new FanSrc { Dir = dir, Chip = name, Ch = ch, IsTemp = true, Key = $"{name}:temp{ch}", Source = name,
                        Name = R(Path.Combine(dir, $"temp{ch}_label")) ?? "Coolant" });
                }
        }
    }

    /// <summary>ASUS AM4/AM5 kartlarında NCT6798/6799 fan kanallarının bilinen yerleşimi (LibreHardwareMonitor ile aynı).</summary>
    private static string AsusName(int ch) => ch switch
    {
        1 => "Chassis Fan 1", 2 => "CPU Fan", 3 => "Chassis Fan 2", 4 => "Chassis Fan 3",
        5 => "CPU OPT", 6 => "Chassis Fan 4", 7 => "AIO Pump", _ => null,
    };

    private static int NumOf(string path)
    {
        var s = new string(Path.GetFileName(path).SkipWhile(c => !char.IsDigit(c)).TakeWhile(char.IsDigit).ToArray());
        return int.TryParse(s, out var n) ? n : 0;
    }

    private static string FindTemp(string dir, params string[] labels)
    {
        foreach (var want in labels)
            foreach (var lab in Directory.GetFiles(dir, "temp*_label"))
                if (string.Equals(R(lab), want, StringComparison.OrdinalIgnoreCase))
                {
                    var input = lab[..^"_label".Length] + "_input";
                    if (File.Exists(input)) return input;
                }
        return null;
    }

    private static string FirstTemp(string dir) => Directory.GetFiles(dir, "temp*_input").OrderBy(NumOf).FirstOrDefault();

    private void ScanGpu()
    {
        _gpuDev = _gpuHwmon = _gpuVendor = null; _nvml = false;
        string best = null; long bestScore = -1;
        if (Directory.Exists("/sys/class/drm"))
            foreach (var card in Directory.GetDirectories("/sys/class/drm", "card*"))
            {
                if (Path.GetFileName(card).Contains('-')) continue;   // card1-DP-1 gibi bağlayıcılar
                string dev = Path.Combine(card, "device");
                string vendor = R(Path.Combine(dev, "vendor"));
                if (vendor == null) continue;
                long vram = L(Path.Combine(dev, "mem_info_vram_total")) ?? 0;
                // Ayrık kart: NVIDIA her zaman, AMD'de en büyük VRAM, Intel en son
                long score = vendor == "0x10de" ? long.MaxValue : vendor == "0x1002" ? vram : 1;
                if (score > bestScore) { bestScore = score; best = dev; }
            }
        if (best == null) return;
        _gpuDev = best;
        _gpuVendor = R(Path.Combine(best, "vendor"));
        _gpuHwmon = Directory.Exists(Path.Combine(best, "hwmon")) ? Directory.GetDirectories(Path.Combine(best, "hwmon")).FirstOrDefault() : null;
        _gpuName = GpuName(best);
        if (_gpuVendor == "0x10de") _nvml = Nvml.Init();
    }

    private static string GpuName(string dev)
    {
        var prod = R(Path.Combine(dev, "product_name"));
        if (!string.IsNullOrWhiteSpace(prod)) return prod;
        string v = R(Path.Combine(dev, "vendor"))?.Replace("0x", ""), d = R(Path.Combine(dev, "device"))?.Replace("0x", "");
        if (v == "1002")
        {
            // Mesa/libdrm'in ticari ad tablosu: kimlik + revizyon -> "AMD Radeon RX 9070"
            string rev = R(Path.Combine(dev, "revision"))?.Replace("0x", "");
            var amd = AmdIds.Lookup(d, rev);
            if (amd != null) return amd;
        }
        string name = PciIds.Lookup(v, d);
        string brand = v switch { "1002" => "AMD", "10de" => "NVIDIA", "8086" => "Intel", _ => "" };
        if (name == null) return brand + " GPU";
        // "Navi 48 [Radeon RX 9070/9070 XT/9070 GRE]" -> "AMD Radeon RX 9070/9070 XT/9070 GRE"
        int a = name.IndexOf('['), b = name.LastIndexOf(']');
        if (a >= 0 && b > a) name = name[(a + 1)..b];
        return name.StartsWith(brand, StringComparison.OrdinalIgnoreCase) ? name : (brand + " " + name).Trim();
    }

    private static string CpuModelName()
    {
        try
        {
            foreach (var line in File.ReadLines("/proc/cpuinfo"))
                if (line.StartsWith("model name", StringComparison.Ordinal))
                    return System.Text.RegularExpressions.Regex.Replace(line[(line.IndexOf(':') + 1)..].Trim(), @"\s+(\d+-Core|Processor)\b.*$", "").Trim();
        }
        catch { }
        return "CPU";
    }

    private static string Board()
    {
        string v = R("/sys/class/dmi/id/board_vendor") ?? "", n = R("/sys/class/dmi/id/board_name") ?? "";
        v = v.Replace("ASUSTeK COMPUTER INC.", "ASUS").Replace("Micro-Star International Co., Ltd.", "MSI")
             .Replace("Gigabyte Technology Co., Ltd.", "Gigabyte").Replace("ASRock", "ASRock");
        return n.StartsWith(v, StringComparison.OrdinalIgnoreCase) ? n : $"{v} {n}".Trim();
    }

    // ---------------- Okuma ----------------
    public Snapshot Read()
    {
        var s = new Snapshot { CpuName = _cpuName, GpuName = _gpuName, BoardName = _boardName };

        // CPU
        var t = L(_cpuTempFile ?? "");
        if (t != null) { s.CpuTemp = (int)Math.Round(t.Value / 1000.0); s.CpuTempOk = true; }
        s.CpuLoad = CpuLoad();
        s.CpuClockMHz = CpuClock();
        int? cpw = CpuPower();
        if (cpw != null) { s.CpuPowerW = cpw.Value; s.CpuPowerOk = true; }

        // Bellek
        var mi = MemInfo();
        if (mi.total > 0) s.MemLoad = (int)Math.Round(100.0 * (mi.total - mi.avail) / mi.total);

        // GPU
        ReadGpu(s);

        // Anakart
        var bt = L(_boardTempFile ?? "");
        if (bt != null && bt > 0) { s.BoardTemp = (int)Math.Round(bt.Value / 1000.0); s.BoardTempOk = true; }

        // Fanlar
        foreach (var f in _fans)
        {
            var info = new FanInfo { Name = f.Name, Source = f.Source, Key = f.Key, IsPump = f.IsPump, IsTemp = f.IsTemp };
            if (f.IsTemp) info.Value = (int)Math.Round((L(Path.Combine(f.Dir, $"temp{f.Ch}_input")) ?? 0) / 1000.0);
            else info.Value = (int)(L(Path.Combine(f.Dir, $"fan{f.Ch}_input")) ?? 0);
            if (f.HasPwm && !f.IsPump)
            {
                var pwm = L(Path.Combine(f.Dir, $"pwm{f.Ch}"));
                if (pwm != null) info.ControlPct = (int)Math.Round(pwm.Value / 2.55);
                bool w = CanWrite(Path.Combine(f.Dir, $"pwm{f.Ch}")) && CanWrite(Path.Combine(f.Dir, $"pwm{f.Ch}_enable"));
                info.CanControl = w && info.Value > 0;
                info.NeedsPermission = !w && info.Value > 0;
            }
            s.FanList.Add(info);
        }
        var spinning = s.FanList.Where(x => !x.IsTemp && x.Value > 0).ToList();
        var cpuFan = spinning.FirstOrDefault(x => x.Name.Equals("CPU Fan", StringComparison.OrdinalIgnoreCase))
                  ?? spinning.Where(x => !x.IsPump).OrderByDescending(x => x.Value).FirstOrDefault()
                  ?? spinning.FirstOrDefault();
        s.FanRpm = cpuFan?.Value ?? 0;
        s.FanNames = spinning.Select(x => x.Name).ToList();

        // Diskler (liste 30 sn'de bir yenilenir, sıcaklık her okumada)
        if ((DateTime.UtcNow - _disksAt).TotalSeconds > 30) { _disks = ScanDisks(); _disksAt = DateTime.UtcNow; }
        var used = DiskUsage();
        foreach (var d in _disks)
        {
            var di = new DiskInfo { Brand = d.Brand, Model = d.Model, Device = d.Dev, SizeBytes = d.Size };
            var dt = L(d.TempFile ?? "");
            if (dt != null && dt > 0) { di.Temp = (int)Math.Round(dt.Value / 1000.0); di.TempOk = true; }
            if (used.TryGetValue(d.Dev, out var u) && u.total > 0)
            { di.UsedPct = (int)Math.Round(100.0 * u.used / u.total); di.UsedOk = true; di.Mounted = true; }
            s.DiskList.Add(di);
        }
        var hot = s.DiskList.Where(x => x.TempOk).OrderByDescending(x => x.Temp).FirstOrDefault();
        if (hot != null) { s.DiskTemp = hot.Temp; s.DiskTempOk = true; }
        return s;
    }

    private int CpuLoad()
    {
        try
        {
            var p = File.ReadLines("/proc/stat").First().Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1)
                        .Select(x => long.Parse(x, CultureInfo.InvariantCulture)).ToArray();
            long idle = p[3] + (p.Length > 4 ? p[4] : 0), total = p.Take(8).Sum();
            long di = idle - _prevIdle, dt = total - _prevTotal;
            _prevIdle = idle; _prevTotal = total;
            return dt <= 0 ? 0 : (int)Math.Round(100.0 * (dt - di) / dt);
        }
        catch { return 0; }
    }

    private static double CpuClock()
    {
        try
        {
            var vals = Directory.GetDirectories("/sys/devices/system/cpu", "cpu*")
                .Select(c => L(Path.Combine(c, "cpufreq", "scaling_cur_freq"))).Where(v => v != null).Select(v => v.Value / 1000.0).ToList();
            return vals.Count > 0 ? vals.Average() : 0;
        }
        catch { return 0; }
    }

    private int? CpuPower()
    {
        const string dir = "/sys/class/powercap/intel-rapl:0";
        var e = L(Path.Combine(dir, "energy_uj"));
        if (e == null) return null;
        if (_energyRange == 0) _energyRange = L(Path.Combine(dir, "max_energy_range_uj")) ?? long.MaxValue;
        var now = DateTime.UtcNow;
        if (_prevEnergy >= 0)
        {
            long de = e.Value - _prevEnergy;
            if (de < 0) de += _energyRange;
            double sec = (now - _prevEnergyAt).TotalSeconds;
            if (sec > 0.2) _lastCpuPower = (int)Math.Round(de / 1e6 / sec);
        }
        _prevEnergy = e.Value; _prevEnergyAt = now;
        return _lastCpuPower;
    }

    private static (long total, long avail) MemInfo()
    {
        long total = 0, avail = 0;
        try
        {
            foreach (var line in File.ReadLines("/proc/meminfo"))
            {
                if (line.StartsWith("MemTotal:")) total = KB(line);
                else if (line.StartsWith("MemAvailable:")) { avail = KB(line); break; }
            }
        }
        catch { }
        return (total, avail);
        static long KB(string l) => long.Parse(l.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1], CultureInfo.InvariantCulture);
    }

    private void ReadGpu(Snapshot s)
    {
        if (_gpuDev == null) return;
        if (_nvml)
        {
            var nv = Nvml.Read();
            if (nv == null) return;
            if (!string.IsNullOrEmpty(nv.Name)) s.GpuName = nv.Name;
            s.GpuLoad = nv.Load;
            if (nv.Temp > 0) { s.GpuTemp = nv.Temp; s.GpuTempOk = true; }
            if (nv.PowerW > 0) { s.GpuPowerW = nv.PowerW; s.GpuPowerOk = true; }
            if (nv.MemTotalMB > 0) { s.GpuMemTotalMB = nv.MemTotalMB; s.GpuMemUsedMB = nv.MemUsedMB; s.GpuMemOk = true; }
            return;
        }
        var busy = L(Path.Combine(_gpuDev, "gpu_busy_percent"));
        if (busy != null) s.GpuLoad = (int)busy.Value;
        if (_gpuHwmon != null)
        {
            var tf = FindTemp(_gpuHwmon, "edge") ?? FirstTemp(_gpuHwmon);
            var t = L(tf ?? "");
            if (t != null) { s.GpuTemp = (int)Math.Round(t.Value / 1000.0); s.GpuTempOk = true; }
            var p = L(Path.Combine(_gpuHwmon, "power1_average")) ?? L(Path.Combine(_gpuHwmon, "power1_input"));
            if (p != null) { s.GpuPowerW = (int)Math.Round(p.Value / 1e6); s.GpuPowerOk = true; }
        }
        var vu = L(Path.Combine(_gpuDev, "mem_info_vram_used")); var vt = L(Path.Combine(_gpuDev, "mem_info_vram_total"));
        if (vu != null && vt is > 0) { s.GpuMemUsedMB = vu.Value / 1048576.0; s.GpuMemTotalMB = vt.Value / 1048576.0; s.GpuMemOk = true; }
    }

    // ---------------- Diskler ----------------
    private static List<DiskSrc> ScanDisks()
    {
        var res = new List<DiskSrc>();
        if (!Directory.Exists("/sys/block")) return res;
        foreach (var b in Directory.GetDirectories("/sys/block").OrderBy(x => x, StringComparer.Ordinal))
        {
            string dev = Path.GetFileName(b);
            if (dev.StartsWith("loop") || dev.StartsWith("ram") || dev.StartsWith("zram") || dev.StartsWith("dm-")
                || dev.StartsWith("sr") || dev.StartsWith("md") || dev.StartsWith("fd")) continue;
            long size = (L(Path.Combine(b, "size")) ?? 0) * 512;
            if (size <= 0) continue;
            string model = R(Path.Combine(b, "device", "model")) ?? dev;
            string vendor = R(Path.Combine(b, "device", "vendor")) ?? "";
            if (vendor is "ATA" or "NVME") vendor = "";
            string brand = GuessBrand(string.IsNullOrEmpty(vendor) ? model : vendor + " " + model);
            if (!string.IsNullOrEmpty(brand) && model.StartsWith(brand, StringComparison.OrdinalIgnoreCase) && model.Length > brand.Length + 1)
                model = model[brand.Length..].Trim();
            res.Add(new DiskSrc { Dev = dev, Model = model, Brand = brand, Size = size, TempFile = DiskTempFile(b) });
        }
        return res;
    }

    private static string DiskTempFile(string blockDir)
    {
        string dev = Path.Combine(blockDir, "device");
        foreach (var root in new[] { Path.Combine(dev, "hwmon"), dev })
        {
            if (!Directory.Exists(root)) continue;
            foreach (var h in Directory.GetDirectories(root, "hwmon*"))
            {
                var f = FindTemp(h, "Composite") ?? FirstTemp(h);
                if (f != null) return f;
            }
        }
        return null;
    }

    /// <summary>Takılı bölümlerin doluluğu, ait oldukları diske göre toplanır (aynı aygıt bir kez sayılır).</summary>
    private static Dictionary<string, (long used, long total)> DiskUsage()
    {
        var res = new Dictionary<string, (long, long)>();
        var seen = new HashSet<string>();
        try
        {
            foreach (var line in File.ReadLines("/proc/mounts"))
            {
                var p = line.Split(' ');
                if (p.Length < 3 || !p[0].StartsWith("/dev/")) continue;
                string src = p[0];
                if (!seen.Add(src)) continue;
                string part = Path.GetFileName(src);
                string disk = ParentDisk(part);
                if (disk == null) continue;
                string mnt = p[1].Replace("\\040", " ");
                try
                {
                    var di = new DriveInfo(mnt);
                    long total = di.TotalSize, used = total - di.TotalFreeSpace;
                    var cur = res.GetValueOrDefault(disk);
                    res[disk] = (cur.Item1 + used, cur.Item2 + total);
                }
                catch { }
            }
        }
        catch { }
        return res;
    }

    private static string ParentDisk(string part)
    {
        try
        {
            var link = new FileInfo("/sys/class/block/" + part).LinkTarget;
            if (link == null) return null;
            var parts = link.Split('/');
            // .../block/sdc/sdc2  ->  sdc   |   .../block/sdc -> sdc
            int i = Array.LastIndexOf(parts, "block");
            return i >= 0 && i + 1 < parts.Length ? parts[i + 1] : null;
        }
        catch { return null; }
    }

    public static string GuessBrand(string name)
    {
        var u = (name ?? "").Trim().ToUpperInvariant();
        (string prefix, string brand)[] map =
        {
            ("SEAGATE", "Seagate"), ("ST", "Seagate"), ("WDC", "Western Digital"), ("WD", "Western Digital"),
            ("SAMSUNG", "Samsung"), ("MZ", "Samsung"), ("KINGSTON", "Kingston"), ("SA400", "Kingston"), ("SNV", "Kingston"), ("SKC", "Kingston"),
            ("CRUCIAL", "Crucial"), ("CT", "Crucial"), ("SANDISK", "SanDisk"), ("TOSHIBA", "Toshiba"), ("KIOXIA", "Kioxia"),
            ("INTEL", "Intel"), ("SOLIDIGM", "Solidigm"), ("HGST", "HGST"), ("HITACHI", "Hitachi"), ("ADATA", "ADATA"), ("XPG", "ADATA"),
            ("CORSAIR", "Corsair"), ("MICRON", "Micron"), ("SK HYNIX", "SK hynix"), ("HFS", "SK hynix"), ("PM9", "Samsung"),
            ("LEXAR", "Lexar"), ("PNY", "PNY"), ("PATRIOT", "Patriot"), ("TEAM", "TeamGroup"), ("GIGABYTE", "Gigabyte"),
            ("MSI", "MSI"), ("SABRENT", "Sabrent"), ("NETAC", "Netac"), ("TRANSCEND", "Transcend"), ("PHISON", "Phison"),
            ("LONGLINE", "Longline"), ("HIKVISION", "Hikvision"), ("VERBATIM", "Verbatim"), ("APACER", "Apacer"),
        };
        foreach (var (prefix, brand) in map)
            if (u.StartsWith(prefix)) return brand;
        return "";
    }

    // ---------------- Fan kontrolü ----------------
    private readonly Dictionary<string, string> _origEnable = new();
    private static string StateFile => Path.Combine(
        Environment.GetEnvironmentVariable("XDG_STATE_HOME") is { Length: > 0 } x ? x
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "state"),
        "sevilen-monitor", "fan-restore.json");

    private static bool CanWrite(string path)
    {
        try { using var fs = new FileStream(path, FileMode.Open, FileAccess.Write); return true; }
        catch { return false; }
    }

    private static bool Write(string path, string value)
    {
        try { File.WriteAllText(path, value); return true; } catch { return false; }
    }

    public bool AnyFanNeedsPermission(Snapshot s) => s.FanList.Any(f => f.NeedsPermission);

    /// <summary>Fana yazılımdan hız verir (%35–100). Pompa ve hız kontrolü olmayan yuvalar reddedilir.</summary>
    public bool SetFan(string key, float percent)
    {
        var f = _fans.FirstOrDefault(x => x.Key == key);
        if (f == null || !f.HasPwm || f.IsPump || f.IsTemp) return false;
        string en = Path.Combine(f.Dir, $"pwm{f.Ch}_enable"), pwm = Path.Combine(f.Dir, $"pwm{f.Ch}");
        if (!_origEnable.ContainsKey(key))
        {
            var orig = R(en);
            // Zaten elle (1) ise geri dönülecek otomatik mod: nct67xx'te 5 (SmartFan IV), diğerlerinde 2
            if (orig == null || orig == "1") orig = f.Chip.StartsWith("nct") ? "5" : "2";
            _origEnable[key] = orig;
            SaveState();
        }
        int val = (int)Math.Round(Math.Clamp(percent, MinFanPct, 100) * 2.55);
        return Write(en, "1") && Write(pwm, val.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Elle verilen hızları bırakır: her kanal ilk görüldüğü otomatik moda (BIOS eğrisi) döner.</summary>
    public void ResetFans()
    {
        foreach (var (key, orig) in _origEnable)
        {
            var f = _fans.FirstOrDefault(x => x.Key == key);
            if (f != null) Write(Path.Combine(f.Dir, $"pwm{f.Ch}_enable"), orig);
        }
        _origEnable.Clear();
        try { File.Delete(StateFile); } catch { }
    }

    private void SaveState()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(StateFile)!);
            File.WriteAllText(StateFile, JsonSerializer.Serialize(_origEnable));
        }
        catch { }
    }

    /// <summary>Program önceki çalışmada çöktüyse fanlar elle hızda kalmış olabilir: otomatiğe geri ver.</summary>
    private void RestoreFansAfterCrash()
    {
        try
        {
            if (!File.Exists(StateFile)) return;
            var saved = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(StateFile));
            if (saved != null) foreach (var kv in saved) _origEnable[kv.Key] = kv.Value;
            ResetFans();
        }
        catch { }
    }

    public void Dispose() { try { ResetFans(); } catch { } if (_nvml) Nvml.Shutdown(); }
}

/// <summary>libdrm'in amdgpu.ids tablosu: "7550,	C3,	AMD Radeon RX 9070".</summary>
internal static class AmdIds
{
    public static string Lookup(string device, string rev)
    {
        if (device == null) return null;
        foreach (var path in new[] { "/usr/share/libdrm/amdgpu.ids", "/usr/local/share/libdrm/amdgpu.ids" })
        {
            if (!File.Exists(path)) continue;
            string any = null;
            foreach (var line in File.ReadLines(path))
            {
                var p = line.Split(',', 3);
                if (p.Length < 3 || !p[0].Trim().Equals(device, StringComparison.OrdinalIgnoreCase)) continue;
                if (rev != null && p[1].Trim().Equals(rev, StringComparison.OrdinalIgnoreCase)) return p[2].Trim();
                any ??= p[2].Trim();
            }
            if (any != null) return any;
        }
        return null;
    }
}

/// <summary>/usr/share/hwdata/pci.ids içinden aygıt adı (yalnızca gerektiğinde, bir kez okunur).</summary>
internal static class PciIds
{
    public static string Lookup(string vendor, string device)
    {
        if (vendor == null || device == null) return null;
        foreach (var path in new[] { "/usr/share/hwdata/pci.ids", "/usr/share/misc/pci.ids", "/usr/share/pci.ids" })
        {
            if (!File.Exists(path)) continue;
            bool inVendor = false;
            foreach (var line in File.ReadLines(path))
            {
                if (line.Length == 0 || line[0] == '#') continue;
                if (line[0] != '\t') { inVendor = line.StartsWith(vendor, StringComparison.OrdinalIgnoreCase); continue; }
                if (inVendor && line.Length > 1 && line[1] != '\t' && line[1..].StartsWith(device, StringComparison.OrdinalIgnoreCase))
                    return line[(1 + device.Length)..].Trim();
            }
        }
        return null;
    }
}

/// <summary>NVIDIA NVML (libnvidia-ml.so.1, kart sürücüsüyle gelir). Yoksa sessizce devre dışı kalır.</summary>
internal static class Nvml
{
    public sealed class Data { public string Name; public int Temp, PowerW, Load; public double MemUsedMB, MemTotalMB; }

    private const string Lib = "libnvidia-ml.so.1";
    [StructLayout(LayoutKind.Sequential)] private struct Util { public uint Gpu, Memory; }
    [StructLayout(LayoutKind.Sequential)] private struct Mem { public ulong Total, Free, Used; }
    [DllImport(Lib)] private static extern int nvmlInit_v2();
    [DllImport(Lib)] private static extern int nvmlShutdown();
    [DllImport(Lib)] private static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr h);
    [DllImport(Lib)] private static extern int nvmlDeviceGetName(IntPtr h, byte[] n, uint len);
    [DllImport(Lib)] private static extern int nvmlDeviceGetTemperature(IntPtr h, int sensor, out uint t);
    [DllImport(Lib)] private static extern int nvmlDeviceGetPowerUsage(IntPtr h, out uint mw);
    [DllImport(Lib)] private static extern int nvmlDeviceGetUtilizationRates(IntPtr h, out Util u);
    [DllImport(Lib)] private static extern int nvmlDeviceGetMemoryInfo(IntPtr h, out Mem m);

    private static IntPtr _h;

    public static bool Init()
    {
        try { return nvmlInit_v2() == 0 && nvmlDeviceGetHandleByIndex_v2(0, out _h) == 0; }
        catch { return false; }
    }

    public static void Shutdown() { try { nvmlShutdown(); } catch { } }

    public static Data Read()
    {
        try
        {
            var d = new Data();
            var buf = new byte[96];
            if (nvmlDeviceGetName(_h, buf, (uint)buf.Length) == 0) d.Name = System.Text.Encoding.ASCII.GetString(buf).TrimEnd('\0');
            if (nvmlDeviceGetTemperature(_h, 0, out var t) == 0) d.Temp = (int)t;
            if (nvmlDeviceGetPowerUsage(_h, out var mw) == 0) d.PowerW = (int)Math.Round(mw / 1000.0);
            if (nvmlDeviceGetUtilizationRates(_h, out var u) == 0) d.Load = (int)u.Gpu;
            if (nvmlDeviceGetMemoryInfo(_h, out var m) == 0) { d.MemTotalMB = m.Total / 1048576.0; d.MemUsedMB = m.Used / 1048576.0; }
            return d;
        }
        catch { return null; }
    }
}
