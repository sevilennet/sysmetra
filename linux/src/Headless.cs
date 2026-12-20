using SevilenMonitor.Devices;
using SevilenMonitor.Sensors;

namespace SevilenMonitor;

/// <summary>Arayüzsüz çalışma: "--headless" (ekranlara veri gönderir) ve "--dump" (sensörleri yazdırır, çıkar).</summary>
internal static class Headless
{
    public static int Run(string[] args)
    {
        bool dumpOnly = args.Contains("--dump");
        int seconds = int.TryParse(args.FirstOrDefault(a => a.StartsWith("--seconds="))?["--seconds=".Length..], out var n) ? n : 0;
        using var hub = new SensorHub();
        if (!hub.Open()) { Console.Error.WriteLine("Sensörler açılamadı: " + hub.Error); return 1; }
        var stats = new ProcessStats();
        hub.Read(); stats.Sample(); Thread.Sleep(1000);
        if (dumpOnly)
        {
            var s = hub.Read(); var top = stats.Sample();
            Console.WriteLine($"CPU  {s.CpuName} | {(s.CpuTempOk ? s.CpuTemp + "°C" : "–")} | %{s.CpuLoad} | {s.CpuClockMHz:0} MHz | {(s.CpuPowerOk ? s.CpuPowerW + " W" : "– W")}");
            Console.WriteLine($"GPU  {s.GpuName} | {(s.GpuTempOk ? s.GpuTemp + "°C" : "–")} | %{s.GpuLoad} | {(s.GpuPowerOk ? s.GpuPowerW + " W" : "– W")} | VRAM {s.GpuMemUsedMB / 1024:0.0}/{s.GpuMemTotalMB / 1024:0.0} GB");
            Console.WriteLine($"RAM  %{s.MemLoad} | Anakart {s.BoardName} {(s.BoardTempOk ? s.BoardTemp + "°C" : "–")} | Ekrana giden fan {s.FanRpm} rpm");
            foreach (var f in s.FanList) Console.WriteLine($"FAN  {f.Key,-16} {f.Name,-14} {f.Value,5} {(f.IsTemp ? "°C" : "rpm")} {(f.IsPump ? "[pompa]" : "")} {(f.CanControl ? $"[kontrol {f.ControlPct}%]" : f.NeedsPermission ? "[izin yok]" : "")}");
            foreach (var d in s.DiskList) Console.WriteLine($"DISK {d.Device,-8} {d.Brand} {d.Model} | {(d.TempOk ? d.Temp + "°C" : "–")} | {(d.UsedOk ? "%" + d.UsedPct : "bağlı değil")}");
            Console.WriteLine("TOP CPU " + string.Join(", ", top.Cpu.Select(t => $"{t.Name} {t.Value}")));
            Console.WriteLine("TOP GPU " + string.Join(", ", top.Gpu.Select(t => $"{t.Name} {t.Value}")));
            Console.WriteLine("TOP RAM " + string.Join(", ", top.Ram.Select(t => $"{t.Name} {t.Value}")));
            foreach (var h in HidRaw.List().Where(x => (x.Vid == 0x5131 && x.Pid == 0x2007) || (x.Vid == 0xAA88 && x.Pid == 0x8666)))
                Console.WriteLine($"HID  {h.DevPath} {h.Vid:X4}:{h.Pid:X4} çıkış={h.OutputLength} bayt '{h.Name}'");
            return 0;
        }
        using var kasa = new CaseDisplay(); using var sogutucu = new CoolerDisplay();
        var end = seconds > 0 ? DateTime.UtcNow.AddSeconds(seconds) : DateTime.MaxValue;
        var snap = hub.Read(); var lastRead = DateTime.UtcNow;
        while (DateTime.UtcNow < end)
        {
            if ((DateTime.UtcNow - lastRead).TotalMilliseconds >= 1000)
            {
                snap = hub.Read(); lastRead = DateTime.UtcNow;
                bool ok2 = sogutucu.Send(snap);
                Console.WriteLine($"CPU {snap.CpuTemp}°C %{snap.CpuLoad} | GPU {snap.GpuTemp}°C %{snap.GpuLoad} | kasa={(kasa.Connected ? "bağlı" : kasa.LastError)} soğutucu={(ok2 ? "bağlı" : sogutucu.LastError)}");
            }
            kasa.Send(snap);
            Thread.Sleep(200);
        }
        kasa.SendShutdownFrame();
        return 0;
    }
}
