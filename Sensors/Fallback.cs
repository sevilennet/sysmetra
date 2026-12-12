using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace SevilenMonitor.Sensors;

/// <summary>
/// Sürücü gerektirmeyen yedek okuyucular (Windows 10 ve 11). LibreHardwareMonitor çalışmadığında
/// (sürücü yok, yönetici hakkı yok, Store paketi) ya da bir değeri bulamadığında devreye girer;
/// yalnızca eksik alanları doldurur, LibreHardwareMonitor'ın verdiği değeri asla ezmez.
/// </summary>
public sealed class Fallback
{
    // ---- CPU kullanımı: GetSystemTimes (her Windows'ta çalışır) ----
    [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    private long _pi, _pk, _pu; private bool _haveCpu;

    private int ReadCpu()
    {
        if (!GetSystemTimes(out var i, out var k, out var u)) return 0;
        int pct = 0;
        if (_haveCpu)
        {
            long di = i - _pi, dk = k - _pk, du = u - _pu, total = dk + du;   // kernel süresi boşta olanı da içerir
            if (total > 0) pct = (int)Math.Round((total - di) * 100.0 / total);
        }
        _pi = i; _pk = k; _pu = u; _haveCpu = true;
        return Math.Clamp(pct, 0, 100);
    }

    // ---- RAM kullanımı: GlobalMemoryStatusEx ----
    [StructLayout(LayoutKind.Sequential)]
    private struct MemStatus
    {
        public uint Length, MemoryLoad; public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirt, AvailVirt, AvailExt;
    }
    [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref MemStatus s);

    private static int ReadMem()
    {
        var m = new MemStatus { Length = (uint)Marshal.SizeOf<MemStatus>() };
        return GlobalMemoryStatusEx(ref m) ? (int)m.MemoryLoad : 0;
    }

    // ---- GPU kullanımı ve VRAM: Windows "GPU Engine" / "GPU Adapter Memory" sayaçları (Windows 10 1709+, tüm üreticiler) ----
    private PerformanceCounterCategory _engCat, _memCat;
    private Dictionary<string, long> _prevEng = new(); private long _prevTicks;
    private bool _gpuCountersFailed;

    private (int load, double usedMB, bool memOk) ReadGpuCounters()
    {
        if (_gpuCountersFailed) return (0, 0, false);
        try
        {
            _engCat ??= new PerformanceCounterCategory("GPU Engine");
            var data = _engCat.ReadCategory();
            var key = data.Keys.Cast<string>().FirstOrDefault(k => k.Equals("Utilization Percentage", StringComparison.OrdinalIgnoreCase));
            int load = 0;
            long now = Stopwatch.GetTimestamp();
            if (key != null)
            {
                double dt = _prevTicks == 0 ? 0 : (now - _prevTicks) * 1e7 / Stopwatch.Frequency;
                var cur = new Dictionary<string, long>(); var byType = new Dictionary<string, double>();
                foreach (System.Collections.DictionaryEntry e in data[key])
                {
                    string inst = (string)e.Key; long raw = ((InstanceData)e.Value).Sample.RawValue; cur[inst] = raw;
                    if (dt <= 0 || !_prevEng.TryGetValue(inst, out var p) || raw <= p) continue;
                    int at = inst.LastIndexOf("engtype_", StringComparison.OrdinalIgnoreCase);
                    string type = at >= 0 ? inst[(at + 8)..] : "x";
                    byType[type] = byType.GetValueOrDefault(type) + (raw - p) / dt * 100;
                }
                _prevEng = cur; _prevTicks = now;
                if (byType.Count > 0) load = (int)Math.Round(Math.Min(100, byType.Values.Max()));   // Görev Yöneticisi gibi: en yoğun motor
            }
            _memCat ??= new PerformanceCounterCategory("GPU Adapter Memory");
            var md = _memCat.ReadCategory();
            var mk = md.Keys.Cast<string>().FirstOrDefault(k => k.Equals("Dedicated Usage", StringComparison.OrdinalIgnoreCase));
            double used = 0; bool ok = false;
            if (mk != null)
                foreach (System.Collections.DictionaryEntry e in md[mk])
                { used = Math.Max(used, ((InstanceData)e.Value).Sample.RawValue / 1048576.0); ok = true; }
            return (load, used, ok);
        }
        catch { _gpuCountersFailed = true; return (0, 0, false); }
    }

    // ---- Kayıt defteri: işlemci/ekran kartı adı ve VRAM toplamı (sürücü gerektirmez) ----
    private static string _cpuName, _gpuName; private static double _vramMB; private static bool _regRead;
    private static void ReadRegistry()
    {
        if (_regRead) return; _regRead = true;
        try { _cpuName = Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", null) as string; _cpuName = _cpuName?.Trim(); } catch { }
        try
        {
            using var cls = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            if (cls != null)
                foreach (var n in cls.GetSubKeyNames())
                {
                    using var k = cls.OpenSubKey(n); if (k == null) continue;
                    var desc = k.GetValue("DriverDesc") as string; if (desc == null) continue;
                    double mb = 0;
                    var v = k.GetValue("HardwareInformation.qwMemorySize");
                    if (v is long l) mb = l / 1048576.0; else if (v is byte[] b && b.Length >= 8) mb = BitConverter.ToUInt64(b, 0) / 1048576.0;
                    if (mb > _vramMB || _gpuName == null) { _gpuName = desc; _vramMB = mb > 0 ? mb : _vramMB; }
                }
        }
        catch { }
    }

    /// <summary>Snapshot'ta eksik kalan alanları doldurur.</summary>
    public void Fill(Snapshot s, bool lhmCpuLoad, bool lhmMem, bool lhmGpu)
    {
        ReadRegistry();
        if (string.IsNullOrEmpty(s.CpuName)) s.CpuName = _cpuName ?? "";
        if (!lhmCpuLoad) s.CpuLoad = ReadCpu();
        if (!lhmMem) s.MemLoad = ReadMem();

        var nv = Nvml.Read();   // NVIDIA: sıcaklık, watt, fan, VRAM (sürücüsüz, yalnızca kart sürücüsüyle gelen nvml.dll)
        if (nv != null)
        {
            if (string.IsNullOrEmpty(s.GpuName)) s.GpuName = nv.Name;
            if (!s.GpuTempOk) { s.GpuTemp = nv.TempC; s.GpuTempOk = true; }
            if (!s.GpuPowerOk && nv.PowerW >= 0) { s.GpuPowerW = nv.PowerW; s.GpuPowerOk = true; }
            if (!lhmGpu) s.GpuLoad = nv.Load;
            if (!s.GpuMemOk) { s.GpuMemUsedMB = nv.UsedMB; s.GpuMemTotalMB = nv.TotalMB; s.GpuMemOk = true; }
        }
        else
        {
            if (string.IsNullOrEmpty(s.GpuName)) s.GpuName = _gpuName ?? "";
            if (!lhmGpu || !s.GpuMemOk)
            {
                var g = ReadGpuCounters();
                if (!lhmGpu) s.GpuLoad = g.load;
                if (!s.GpuMemOk && g.memOk) { s.GpuMemUsedMB = g.usedMB; s.GpuMemTotalMB = _vramMB; s.GpuMemOk = true; }
            }
        }
    }
}

/// <summary>NVIDIA NVML (nvml.dll, ekran kartı sürücüsüyle birlikte gelir). Yoksa sessizce null döner.</summary>
public static class Nvml
{
    public sealed record Info(string Name, int TempC, int PowerW, int Load, double UsedMB, double TotalMB);

    [StructLayout(LayoutKind.Sequential)] private struct Util { public uint Gpu, Memory; }
    [StructLayout(LayoutKind.Sequential)] private struct MemInfo { public ulong Total, Free, Used; }

    private const string Dll = "nvml.dll";
    [DllImport(Dll)] private static extern int nvmlInit_v2();
    [DllImport(Dll)] private static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr h);
    [DllImport(Dll, CharSet = CharSet.Ansi)] private static extern int nvmlDeviceGetName(IntPtr h, System.Text.StringBuilder n, uint len);
    [DllImport(Dll)] private static extern int nvmlDeviceGetTemperature(IntPtr h, int sensor, out uint t);
    [DllImport(Dll)] private static extern int nvmlDeviceGetPowerUsage(IntPtr h, out uint mw);
    [DllImport(Dll)] private static extern int nvmlDeviceGetUtilizationRates(IntPtr h, out Util u);
    [DllImport(Dll)] private static extern int nvmlDeviceGetMemoryInfo(IntPtr h, out MemInfo m);

    private static bool _tried, _ok; private static IntPtr _h; private static string _name = "";

    private static bool Init()
    {
        if (_tried) return _ok; _tried = true;
        try
        {
            // Eski sürücülerde nvml.dll NVSMI klasöründedir
            var nvsmi = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "NVIDIA Corporation", "NVSMI");
            if (Directory.Exists(nvsmi)) SetDllDirectory(nvsmi);
            if (nvmlInit_v2() != 0 || nvmlDeviceGetHandleByIndex_v2(0, out _h) != 0) return false;
            var sb = new System.Text.StringBuilder(96); nvmlDeviceGetName(_h, sb, 96); _name = sb.ToString();
            return _ok = true;
        }
        catch { return false; }
    }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool SetDllDirectory(string p);

    public static Info Read()
    {
        if (!Init()) return null;
        try
        {
            nvmlDeviceGetTemperature(_h, 0, out var t);
            int pw = nvmlDeviceGetPowerUsage(_h, out var mw) == 0 ? (int)Math.Round(mw / 1000.0) : -1;
            nvmlDeviceGetUtilizationRates(_h, out var u);
            nvmlDeviceGetMemoryInfo(_h, out var m);
            return new Info(_name, (int)t, pw, (int)u.Gpu, m.Used / 1048576.0, m.Total / 1048576.0);
        }
        catch { return null; }
    }
}
