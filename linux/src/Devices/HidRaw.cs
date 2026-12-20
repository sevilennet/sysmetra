using System.Globalization;

namespace SevilenMonitor.Devices;

/// <summary>
/// Linux hidraw ile cihaz bulma ve rapor yazma. Windows sürümündeki RawHid'in karşılığı:
/// /sys/class/hidraw altındaki her düğümün HID_ID'sine bakar, /dev/hidrawN'i açar.
/// Erişim izni udev kuralıyla (70-sevilen-monitor.rules, TAG+="uaccess") verilir.
/// </summary>
internal static class HidRaw
{
    private const string SysRoot = "/sys/class/hidraw";

    public sealed record Node(string DevPath, int Vid, int Pid, string Name, int OutputLength);

    /// <summary>Takılı tüm hidraw arayüzleri (açmaz).</summary>
    public static List<Node> List()
    {
        var res = new List<Node>();
        if (!Directory.Exists(SysRoot)) return res;
        foreach (var dir in Directory.GetDirectories(SysRoot).OrderBy(d => d, StringComparer.Ordinal))
        {
            try
            {
                string uevent = File.ReadAllText(Path.Combine(dir, "device", "uevent"));
                string id = Field(uevent, "HID_ID");      // 0003:0000AA88:00008666
                string name = Field(uevent, "HID_NAME") ?? "";
                if (id == null) continue;
                var p = id.Split(':');
                if (p.Length != 3) continue;
                int vid = int.Parse(p[1], NumberStyles.HexNumber), pid = int.Parse(p[2], NumberStyles.HexNumber);
                int outLen = 0;
                try { outLen = OutputReportLength(ReadSysfsBytes(Path.Combine(dir, "device", "report_descriptor"))); } catch { }
                res.Add(new Node("/dev/" + Path.GetFileName(dir), vid, pid, name, outLen));
            }
            catch { /* okunamayan düğüm */ }
        }
        return res;
    }

    public static List<(int Vid, int Pid)> ListIds() => List().Select(n => (n.Vid, n.Pid)).Distinct().ToList();

    /// <summary>VID/PID'e uyan ve çıkış raporu olan ilk düğüm.</summary>
    public static Node Find(int vid, int pid)
    {
        var all = List().Where(n => n.Vid == vid && n.Pid == pid).ToList();
        return all.FirstOrDefault(n => n.OutputLength > 0) ?? all.FirstOrDefault();
    }

    /// <summary>"5131:2007" biçimindeki (onaltılık) kimliği çözer.</summary>
    public static bool TryParseId(string text, out int vid, out int pid)
    {
        vid = pid = 0;
        var parts = (text ?? "").Trim().Split(':', '-', ' ');
        return parts.Length == 2
            && int.TryParse(parts[0], NumberStyles.HexNumber, null, out vid)
            && int.TryParse(parts[1], NumberStyles.HexNumber, null, out pid)
            && vid is > 0 and <= 0xFFFF && pid is >= 0 and <= 0xFFFF;
    }

    /// <summary>sysfs ikili dosyaları boyutunu 4096 bildirir; gerçek uzunluk okunarak bulunur.</summary>
    private static byte[] ReadSysfsBytes(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1);
        using var ms = new MemoryStream();
        var buf = new byte[4096];
        int n;
        while ((n = fs.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
        return ms.ToArray();
    }

    private static string Field(string uevent, string key)
    {
        foreach (var line in uevent.Split('\n'))
            if (line.StartsWith(key + "=", StringComparison.Ordinal)) return line[(key.Length + 1)..].Trim();
        return null;
    }

    /// <summary>
    /// HID rapor tanımından en uzun çıkış (Output) raporunun bayt uzunluğu, rapor kimliği varsa +1.
    /// Windows'taki HidP_GetCaps().OutputReportByteLength ile aynı anlamdadır (kimlik baytı dahil).
    /// </summary>
    internal static int OutputReportLength(byte[] d)
    {
        int size = 0, count = 0, reportId = 0;
        bool usesIds = false;
        var bits = new Dictionary<int, int>();
        var stack = new Stack<(int, int, int)>();
        for (int i = 0; i < d.Length;)
        {
            byte b = d[i];
            if (b == 0xFE) { int len = i + 1 < d.Length ? d[i + 1] : 0; i += 3 + len; continue; }   // uzun öğe
            int sz = (b & 3) == 3 ? 4 : (b & 3);
            int type = (b >> 2) & 3, tag = (b >> 4) & 0xF;
            uint val = 0;
            for (int k = 0; k < sz && i + 1 + k < d.Length; k++) val |= (uint)d[i + 1 + k] << (8 * k);
            i += 1 + sz;
            if (type == 0 && tag == 0x9) bits[reportId] = bits.GetValueOrDefault(reportId) + size * count;   // Output
            else if (type == 1)
            {
                switch (tag)
                {
                    case 0x7: size = (int)val; break;                               // Report Size
                    case 0x9: count = (int)val; break;                              // Report Count
                    case 0x8: reportId = (int)val; usesIds = true; break;           // Report ID
                    case 0xA: stack.Push((size, count, reportId)); break;           // Push
                    case 0xB: if (stack.Count > 0) (size, count, reportId) = stack.Pop(); break;   // Pop
                }
            }
        }
        if (bits.Count == 0) return 0;
        int maxBytes = (bits.Values.Max() + 7) / 8;
        return maxBytes + 1;   // hidraw'a yazarken de ilk bayt rapor kimliğidir (kimlik yoksa 0)
    }

    public sealed class Link : IDisposable
    {
        private FileStream _fs;
        public int OutputLength { get; private set; }
        public string DevPath { get; private set; }

        public static Link Open(Node n, out string error)
        {
            error = null;
            try
            {
                var fs = new FileStream(n.DevPath, FileMode.Open, FileAccess.Write, FileShare.ReadWrite, 1, FileOptions.None);
                return new Link { _fs = fs, OutputLength = n.OutputLength, DevPath = n.DevPath };
            }
            catch (UnauthorizedAccessException)
            {
                error = "İzin yok (" + n.DevPath + ")";
                return null;
            }
            catch (Exception ex) { error = ex.Message; return null; }
        }

        public bool Write(byte[] data, out string error)
        {
            error = null;
            try { _fs.Write(data, 0, data.Length); _fs.Flush(); return true; }
            catch (Exception ex) { error = ex.Message; return false; }
        }

        public void Dispose() { try { _fs?.Dispose(); } catch { } _fs = null; }
    }
}
