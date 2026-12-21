using System.Globalization;
using System.IO;
using System.Text;

namespace SevilenMonitor.Sensors;

/// <summary>
/// Kara kutu: sıcaklık, yük, güç ve tüm fan/pompa devirlerini günlük CSV dosyasına yazar.
/// Amaç, bilgisayar ısınıp aniden kapandığında son saniyeleri görebilmek; bu yüzden her satır
/// işletim sistemi önbelleğinde bekletilmeden diske zorlanır.
/// </summary>
public sealed class HeatLog : IDisposable
{
    public const int NormalSeconds = 5;   // olağan aralık
    public const int HotCpu = 80;         // bu sıcaklıktan itibaren her okuma (≈1 sn) yazılır
    public const int KeepDays = 14;

    private const string Header = "zaman;olay;cpu_C;cpu_yuk;cpu_W;cpu_MHz;gpu_C;gpu_yuk;gpu_W;ram_yuk;anakart_C;fanlar";

    private readonly string _dir;
    private FileStream _file;
    private DateTime _day, _lastWrite = DateTime.MinValue;

    public static string DefaultDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SevilenMonitor", "logs");

    public HeatLog(string dir = null) { _dir = dir ?? DefaultDir; }

    /// <summary>Okumayı gerekiyorsa yazar. Günlük hatası programı asla etkilemez.</summary>
    public void Add(Snapshot s, Func<FanInfo, string> fanName)
    {
        var now = DateTime.Now;
        bool hot = s.CpuTempOk && s.CpuTemp >= HotCpu;
        // 0,5 sn pay: 1 sn'lik zamanlayıcı kayması aralığı 6 sn'ye uzatmasın
        if (!hot && now >= _lastWrite && (now - _lastWrite).TotalSeconds < NormalSeconds - 0.5) return;
        Write(now, "", s, fanName);
    }

    /// <summary>"acilis", "kapanis" gibi işaretler. "kapanis" yoksa program/bilgisayar aniden kesilmiştir.</summary>
    public void Mark(string what) => Write(DateTime.Now, what, null, null);

    private void Write(DateTime now, string what, Snapshot s, Func<FanInfo, string> fanName)
    {
        try
        {
            OpenFor(now);
            var line = Encoding.UTF8.GetBytes(Format(now, what, s, fanName) + "\r\n");
            _file.Write(line);
            _file.Flush(flushToDisk: true);
            _lastWrite = now;
        }
        catch { Close(); }   // disk dolu, dosya kilitli vb.: sonraki okumada yeniden denenir
    }

    public static string Format(DateTime now, string what, Snapshot s, Func<FanInfo, string> fanName)
    {
        string time = now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        if (s == null) return time + ";" + what + new string(';', 10);
        // Okunamayan sıcaklık boş kalır: 0 °C yazmak yanıltır
        string fans = string.Join(" | ", s.FanList.Select(f =>
            Clean(fanName?.Invoke(f) ?? f.Name) + "=" + f.Value + (f.IsTemp ? "C" : "rpm") + (f.ControlPct >= 0 ? $" (%{f.ControlPct})" : "")));
        return string.Join(";", time, what,
            s.CpuTempOk ? s.CpuTemp.ToString() : "", s.CpuLoad, s.CpuPowerW,
            s.CpuClockMHz.ToString("0", CultureInfo.InvariantCulture),
            s.GpuTempOk ? s.GpuTemp.ToString() : "", s.GpuLoad, s.GpuPowerOk ? s.GpuPowerW.ToString() : "",
            s.MemLoad, s.BoardTemp > 0 ? s.BoardTemp.ToString() : "", fans);
    }

    private static string Clean(string n) => n.Replace(';', ',').Replace('|', '/').Replace('\r', ' ').Replace('\n', ' ');

    private void OpenFor(DateTime now)
    {
        if (_file != null && _day == now.Date) return;
        Close();
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, $"sicaklik-{now:yyyy-MM-dd}.csv");
        _file = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
        _day = now.Date;
        // BOM: Excel Türkçe karakterleri doğru göstersin
        if (_file.Length == 0) _file.Write(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(Header + "\r\n")).ToArray());
        foreach (var old in Directory.GetFiles(_dir, "sicaklik-*.csv"))
            try { if (File.GetLastWriteTime(old) < now.AddDays(-KeepDays)) File.Delete(old); } catch { }
    }

    private void Close()
    {
        try { _file?.Dispose(); } catch { }
        _file = null;
    }

    public void Dispose() => Close();
}
