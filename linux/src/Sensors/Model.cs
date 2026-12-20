namespace SevilenMonitor.Sensors;

public sealed class FanInfo
{
    public string Name = "", Source = "";
    public int Value;                 // devir (rpm) ya da sıvı sıcaklığı (°C)
    public bool IsPump, IsTemp;
    public string Key = "";           // donanım kimliği + kanal (denetim eşlemesi için)
    public bool CanControl;           // yazılımdan hız verilebiliyor mu (pompa asla)
    public bool NeedsPermission;      // kontrol edilebilir ama yazma izni yok
    public int ControlPct = -1;       // şu anki PWM yüzdesi (biliniyorsa)
}

public sealed class DiskInfo
{
    public string Brand = "", Model = "", Device = "";
    public int Temp, UsedPct, HealthPct;
    public bool TempOk, UsedOk, HealthOk, Mounted;
    public long SizeBytes;
}

/// <summary>Tek bir okuma anının tüm değerleri. İki ekran aynı veriyi paylaşır.</summary>
public sealed class Snapshot
{
    public int CpuTemp, GpuTemp, CpuLoad, GpuLoad, MemLoad, BoardTemp;
    public int FanRpm, CpuPowerW, GpuPowerW;
    public bool GpuPowerOk, CpuPowerOk;
    public double GpuMemUsedMB, GpuMemTotalMB;
    public bool GpuMemOk;
    public int DiskTemp;
    public bool DiskTempOk;
    public List<DiskInfo> DiskList = new();
    public List<FanInfo> FanList = new();
    public double CpuClockMHz;
    public string CpuName = "", GpuName = "", BoardName = "";
    public bool CpuTempOk, GpuTempOk, BoardTempOk;
    public List<string> FanNames = new();
}

public sealed record TopApp(string Name, string Value);

public sealed class TopApps
{
    public List<TopApp> Cpu = new(), Gpu = new(), Ram = new();
}
