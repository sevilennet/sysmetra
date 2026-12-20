using System.Globalization;

namespace SevilenMonitor.Sensors;

/// <summary>
/// En çok CPU, GPU ve RAM kullanan 3 uygulama (aynı adlı süreçler toplanır, ör. tarayıcı).
/// /proc/[pid]/stat, statm ve DRM fdinfo okunur; arka plan iş parçacığından birkaç saniyede bir çağrılır.
/// </summary>
public sealed class ProcessStats
{
    private readonly Dictionary<int, long> _prevCpu = new();
    private readonly Dictionary<string, long> _prevGpu = new();   // "pid:client" -> ns
    private DateTime _prevAt = DateTime.MinValue;
    private static readonly long Hz = 100;   // USER_HZ (Linux'ta pratikte her zaman 100)
    private static readonly long PageSize = Environment.SystemPageSize;
    private static readonly int Cpus = Environment.ProcessorCount;

    public TopApps Sample()
    {
        var res = new TopApps();
        var now = DateTime.UtcNow;
        double wall = _prevAt == DateTime.MinValue ? 0 : (now - _prevAt).TotalSeconds;
        var cpuByName = new Dictionary<string, double>();
        var ramByName = new Dictionary<string, double>();
        var gpuByName = new Dictionary<string, double>();
        var curCpu = new Dictionary<int, long>();
        var curGpu = new Dictionary<string, long>();

        foreach (var dir in Directory.EnumerateDirectories("/proc"))
        {
            if (!int.TryParse(Path.GetFileName(dir), out int pid)) continue;
            try
            {
                string stat = File.ReadAllText(Path.Combine(dir, "stat"));
                int a = stat.IndexOf('('), b = stat.LastIndexOf(')');
                if (a < 0 || b < a) continue;
                string name = stat[(a + 1)..b];
                var f = stat[(b + 2)..].Split(' ');
                long ticks = long.Parse(f[11], CultureInfo.InvariantCulture) + long.Parse(f[12], CultureInfo.InvariantCulture);
                curCpu[pid] = ticks;
                if (wall > 0.2 && _prevCpu.TryGetValue(pid, out var prev))
                {
                    double pct = (ticks - prev) / (double)Hz / wall / Cpus * 100;
                    if (pct > 0) cpuByName[name] = cpuByName.GetValueOrDefault(name) + pct;
                }
                var statm = File.ReadAllText(Path.Combine(dir, "statm")).Split(' ');
                long rss = long.Parse(statm[1], CultureInfo.InvariantCulture) * PageSize;
                if (rss > 0) ramByName[name] = ramByName.GetValueOrDefault(name) + rss;
                SampleGpu(dir, pid, name, wall, curGpu, gpuByName);
            }
            catch { /* kapanan ya da erişilemeyen süreç */ }
        }
        _prevCpu.Clear(); foreach (var kv in curCpu) _prevCpu[kv.Key] = kv.Value;
        _prevGpu.Clear(); foreach (var kv in curGpu) _prevGpu[kv.Key] = kv.Value;
        _prevAt = now;

        res.Cpu = cpuByName.Where(kv => kv.Value >= 0.1).OrderByDescending(kv => kv.Value).Take(3)
                           .Select(kv => new TopApp(kv.Key, $"{kv.Value:0.#} %")).ToList();
        res.Ram = ramByName.OrderByDescending(kv => kv.Value).Take(3)
                           .Select(kv => new TopApp(kv.Key, FormatBytes(kv.Value))).ToList();
        res.Gpu = gpuByName.Where(kv => kv.Value >= 0.05).OrderByDescending(kv => kv.Value).Take(3)
                           .Select(kv => new TopApp(kv.Key, $"{Math.Min(100, kv.Value):0.#} %")).ToList();
        return res;
    }

    /// <summary>
    /// DRM fdinfo: ekran kartını kullanan her istemci için motor meşgul süresi (ns).
    /// Yalnızca /dev/dri'ye açık dosya tanımlayıcıları okunur; aynı istemci kimliği bir kez sayılır.
    /// </summary>
    private void SampleGpu(string dir, int pid, string name, double wall, Dictionary<string, long> cur, Dictionary<string, double> byName)
    {
        string fdDir = Path.Combine(dir, "fd");
        IEnumerable<string> fds;
        try { fds = Directory.EnumerateFileSystemEntries(fdDir); } catch { return; }
        var clients = new HashSet<string>();
        foreach (var fd in fds)
        {
            string target;
            try { target = new FileInfo(fd).LinkTarget; } catch { continue; }
            if (target == null || !target.StartsWith("/dev/dri/", StringComparison.Ordinal)) continue;
            string client = null; long ns = 0;
            try
            {
                foreach (var line in File.ReadLines(Path.Combine(dir, "fdinfo", Path.GetFileName(fd))))
                {
                    if (line.StartsWith("drm-client-id:")) client = line[14..].Trim();
                    else if (line.StartsWith("drm-engine-gfx:") || line.StartsWith("drm-engine-render:") || line.StartsWith("drm-engine-compute:"))
                    {
                        var v = line[(line.IndexOf(':') + 1)..].Trim().Split(' ')[0];
                        if (long.TryParse(v, out var n)) ns += n;
                    }
                }
            }
            catch { continue; }
            if (client == null || !clients.Add(client)) continue;
            string key = pid + ":" + client;
            cur[key] = ns;
            if (wall > 0.2 && _prevGpu.TryGetValue(key, out var prev) && ns > prev)
                byName[name] = byName.GetValueOrDefault(name) + (ns - prev) / (wall * 1e9) * 100;
        }
    }

    private static string FormatBytes(double b) => b >= 1L << 30 ? $"{b / (1L << 30):0.0} GB" : $"{b / (1L << 20):0} MB";
}
