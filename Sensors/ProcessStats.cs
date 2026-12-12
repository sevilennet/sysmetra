using System.Diagnostics;

namespace SevilenMonitor.Sensors;

public sealed record TopApp(string Name, string Value);

/// <summary>En çok CPU, GPU ve RAM kullanan 3 uygulama (aynı adlı süreçler toplanır, ör. tarayıcı).</summary>
public sealed class TopApps
{
    public List<TopApp> Cpu = new(), Gpu = new(), Ram = new();
}

/// <summary>
/// Süreç bazlı kullanım örnekleyicisi. Arka plan iş parçacığından, birkaç saniyede bir çağrılır;
/// Windows'un "GPU Engine" sayaç kategorisini tek seferde okuyarak hafif tutulur.
/// </summary>
public sealed class ProcessStats
{
    private readonly Dictionary<int, (TimeSpan cpu, DateTime at)> _prevCpu = new();
    private PerformanceCounterCategory _gpuCat;
    private bool _gpuFailed;
    private static readonly HashSet<string> Skip = new(StringComparer.OrdinalIgnoreCase) { "Idle", "_Total" };

    public TopApps Sample()
    {
        var res = new TopApps();
        var now = DateTime.UtcNow;
        var cpuByName = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var ramByName = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var nameByPid = new Dictionary<int, string>();
        var seen = new HashSet<int>();

        foreach (var p in Process.GetProcesses())
        {
            try
            {
                using (p)
                {
                    if (Skip.Contains(p.ProcessName)) continue;
                    nameByPid[p.Id] = p.ProcessName;
                    seen.Add(p.Id);
                    ramByName[p.ProcessName] = ramByName.GetValueOrDefault(p.ProcessName) + p.WorkingSet64;
                    var total = p.TotalProcessorTime;
                    if (_prevCpu.TryGetValue(p.Id, out var prev))
                    {
                        double wall = (now - prev.at).TotalSeconds;
                        if (wall > 0.2)
                        {
                            double pct = (total - prev.cpu).TotalSeconds / wall / Environment.ProcessorCount * 100;
                            cpuByName[p.ProcessName] = cpuByName.GetValueOrDefault(p.ProcessName) + Math.Max(0, pct);
                        }
                    }
                    _prevCpu[p.Id] = (total, now);
                }
            }
            catch { /* erişilemeyen/kapanan süreç */ }
        }
        foreach (var dead in _prevCpu.Keys.Where(k => !seen.Contains(k)).ToList()) _prevCpu.Remove(dead);

        res.Cpu = cpuByName.Where(kv => kv.Value >= 0.1).OrderByDescending(kv => kv.Value).Take(3)
                           .Select(kv => new TopApp(kv.Key, $"{kv.Value:0.#} %")).ToList();
        res.Ram = ramByName.OrderByDescending(kv => kv.Value).Take(3)
                           .Select(kv => new TopApp(kv.Key, FormatBytes(kv.Value))).ToList();

        try { res.Gpu = SampleGpu(nameByPid); } catch { _gpuFailed = true; }
        return res;
    }

    private Dictionary<string, long> _prevGpuRaw = new();
    private long _prevGpuTicks;

    /// <summary>
    /// "GPU Engine" sayacı, her motorun biriken meşgul süresini (100 ns birimi) ham değer olarak verir;
    /// yüzde = iki okuma arası fark / geçen süre. Aynı süreçin tüm motorları toplanır.
    /// </summary>
    private List<TopApp> SampleGpu(Dictionary<int, string> nameByPid)
    {
        if (_gpuFailed) return new();
        _gpuCat ??= new PerformanceCounterCategory("GPU Engine");
        var data = _gpuCat.ReadCategory();
        var key = data.Keys.Cast<string>().FirstOrDefault(k => k.Equals("Utilization Percentage", StringComparison.OrdinalIgnoreCase));
        if (key == null) return new();
        long nowTicks = System.Diagnostics.Stopwatch.GetTimestamp();
        var cur = new Dictionary<string, long>();
        var byName = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        double elapsed100ns = _prevGpuTicks == 0 ? 0 : (nowTicks - _prevGpuTicks) * 1e7 / System.Diagnostics.Stopwatch.Frequency;
        foreach (System.Collections.DictionaryEntry e in data[key])
        {
            string inst = (string)e.Key; long raw = ((InstanceData)e.Value).Sample.RawValue;
            cur[inst] = raw;
            if (elapsed100ns <= 0 || !_prevGpuRaw.TryGetValue(inst, out var prev) || raw <= prev) continue;
            double pct = (raw - prev) / elapsed100ns * 100;
            if (pct < 0.05) continue;
            var m = System.Text.RegularExpressions.Regex.Match(inst, @"^pid_(\d+)_");
            if (!m.Success || !nameByPid.TryGetValue(int.Parse(m.Groups[1].Value), out var name)) continue;
            byName[name] = byName.GetValueOrDefault(name) + pct;
        }
        _prevGpuRaw = cur; _prevGpuTicks = nowTicks;
        return byName.OrderByDescending(kv => kv.Value).Take(3)
                     .Select(kv => new TopApp(kv.Key, $"{Math.Min(100, kv.Value):0.#} %")).ToList();
    }

    private static string FormatBytes(double b) => b >= 1L << 30 ? $"{b / (1L << 30):0.0} GB" : $"{b / (1L << 20):0} MB";
}
