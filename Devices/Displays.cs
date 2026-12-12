using SevilenMonitor.Sensors;

namespace SevilenMonitor.Devices;

/// <summary>HID cihazına bağlanan ortak taban: bul, aç, rapor yaz, kopunca yeniden dene.</summary>
public abstract class HidDisplay : IDisposable
{
    private int _vid, _pid;
    private RawHid.Link _link;
    public int Vid => _vid;
    public int Pid => _pid;

    /// <summary>Aynı protokolü konuşan farklı OEM cihazlar için kimliği değiştirir ve bağlantıyı yeniler.</summary>
    public void SetId(int vid, int pid)
    {
        if (vid == _vid && pid == _pid) return;
        _vid = vid; _pid = pid;
        try { _link?.Dispose(); } catch { }
        _link = null; _nextTry = DateTime.MinValue; Present = false;
    }
    private DateTime _nextTry = DateTime.MinValue;

    public string Name { get; }
    public bool Present { get; private set; }
    public bool Connected => _link != null;
    public string LastError { get; private set; }

    protected HidDisplay(string name, int vid, int pid) { Name = name; _vid = vid; _pid = pid; }

    /// <summary>Cihaz takılı mı? (Açmadan, yalnızca listeden bakar — başka yazılımla çakışmaz.)</summary>
    public bool Probe()
    {
        try { Present = RawHid.FindPath(_vid, _pid) != null; }
        catch { Present = false; }
        return Present;
    }

    private bool EnsureOpen()
    {
        if (_link != null) return true;
        if (DateTime.UtcNow < _nextTry) return false;
        _nextTry = DateTime.UtcNow.AddSeconds(2);
        try
        {
            var path = RawHid.FindPath(_vid, _pid);
            if (path == null) { LastError = "Cihaz bulunamadı"; return false; }
            _link = RawHid.Link.Open(path, out var err);
            if (_link == null) { LastError = err; return false; }
            LastError = null;
            return true;
        }
        catch (Exception ex) { LastError = ex.Message; _link = null; return false; }
    }

    /// <summary>reportBytes[0] rapor kimliğidir. Cihazın rapor uzunluğuna sıfırla tamamlanır.</summary>
    protected bool WriteReport(byte[] reportBytes)
    {
        if (!EnsureOpen()) return false;
        try
        {
            var buf = reportBytes;
            if (_link.OutputLength > 0 && _link.OutputLength != reportBytes.Length)
            {
                buf = new byte[_link.OutputLength];
                Array.Copy(reportBytes, buf, Math.Min(reportBytes.Length, buf.Length));
            }
            if (_link.Write(buf, out var err)) return true;
            LastError = err;
        }
        catch (Exception ex) { LastError = ex.Message; }
        try { _link.Dispose(); } catch { }
        _link = null;
        return false;
    }

    public abstract bool Send(Snapshot s);

    public virtual void Dispose()
    {
        try { _link?.Dispose(); } catch { }
        _link = null;
    }
}

/// <summary>Kasa ön yüzündeki segment ekran (ARC Monitor'ün konuştuğu cihaz, 5131:2007).</summary>
public sealed class CaseDisplay : HidDisplay
{
    private readonly ArcEncoder _enc = new();

    /// <summary>0=°C, 1=°F, 2=kullanım yüzdesi, 3=otomatik dönüşüm.</summary>
    public int Mode { get; set; } = 3;
    public bool Fahrenheit { get; set; }
    public double AutoSeconds { get; set; } = 5;

    private DateTime _flip = DateTime.UtcNow;
    private bool _showUsage;

    public CaseDisplay() : base("Kasa ekranı", 0x5131, 0x2007) { }

    private static int ToF(int c) => (int)Math.Floor(c * 1.8 + 32);

    public override bool Send(Snapshot s)
    {
        var st = _enc.State;
        st.CPUTempC = s.CpuTemp; st.CPUTempF = ToF(s.CpuTemp);
        st.GPUTempC = s.GpuTemp; st.GPUTempF = ToF(s.GpuTemp);
        st.CPUUtili = s.CpuLoad; st.GPUUtili = s.GpuLoad;

        if (Mode == 2) st.NowShowMode = 2;
        else if (Mode == 0 || Mode == 1) st.NowShowMode = Fahrenheit ? 1 : 0;
        else
        {
            if ((DateTime.UtcNow - _flip).TotalSeconds > AutoSeconds) { _flip = DateTime.UtcNow; _showUsage = !_showUsage; }
            st.NowShowMode = _showUsage ? 2 : (Fahrenheit ? 1 : 0);
        }

        var payload = _enc.BuildFrame();                 // 64 bayt
        var report = new byte[65];                       // [rapor kimliği=0] + 64 bayt (ARC ile aynı)
        Array.Copy(payload, 0, report, 1, 64);
        return WriteReport(report);
    }

    /// <summary>ARC'nin kapanışta gönderdiği çerçeve (ekranı bekleme düzenine alır).</summary>
    public void SendShutdownFrame()
    {
        var report = new byte[65];
        report[2] = 15;                                   // payload[1] = 15
        WriteReport(report);
    }
}

/// <summary>Soğutucu üzerindeki ekran (CPU COOLER V4.0'ın konuştuğu cihaz, AA88:8666).</summary>
public sealed class CoolerDisplay : HidDisplay
{
    public CoolerDisplay() : base("Soğutucu ekranı", 0xAA88, 0x8666) { }

    public override bool Send(Snapshot s)
    {
        // CPU COOLER V4.0 ile aynı 11 baytlık düzen (bayt 0 = rapor kimliği)
        var p = new byte[11];
        p[0] = 0;
        p[1] = (byte)Math.Clamp(s.CpuTemp, 0, 255);
        p[2] = (byte)Math.Clamp(s.GpuTemp, 0, 255);
        p[3] = (byte)Math.Clamp(s.CpuLoad, 0, 255);
        p[4] = (byte)Math.Clamp(s.MemLoad, 0, 255);
        p[5] = (byte)Math.Clamp(s.BoardTemp, 0, 255);
        p[6] = (byte)Math.Clamp(s.GpuLoad, 0, 255);
        p[7] = (byte)((s.FanRpm >> 8) & 0xFF);
        p[8] = (byte)(s.FanRpm & 0xFF);
        p[9] = (byte)((s.CpuPowerW >> 8) & 0xFF);
        p[10] = (byte)(s.CpuPowerW & 0xFF);
        return WriteReport(p);
    }
}
