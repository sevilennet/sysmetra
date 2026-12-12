using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace SevilenMonitor.Devices;

/// <summary>
/// Windows HID API ile (SetupAPI + CreateFile + WriteFile) cihaz bulma ve rapor yazma.
/// Orijinal ARC / CPU COOLER yazılımlarının kullandığı yöntemin aynısı; HidSharp bazı
/// cihazları (ör. AA88:8666) listelemediği için kullanılmaz.
/// </summary>
internal static class RawHid
{
    [StructLayout(LayoutKind.Sequential)]
    private struct SP_DEVICE_INTERFACE_DATA { public int cbSize; public Guid InterfaceClassGuid; public int Flags; public IntPtr Reserved; }

    [StructLayout(LayoutKind.Sequential)]
    private struct HIDP_CAPS
    {
        public ushort Usage, UsagePage, InputReportByteLength, OutputReportByteLength, FeatureReportByteLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved;
        public ushort NumberLinkCollectionNodes, NumberInputButtonCaps, NumberInputValueCaps, NumberInputDataIndices,
                      NumberOutputButtonCaps, NumberOutputValueCaps, NumberOutputDataIndices,
                      NumberFeatureButtonCaps, NumberFeatureValueCaps, NumberFeatureDataIndices;
    }

    [DllImport("hid.dll")] private static extern void HidD_GetHidGuid(out Guid g);
    [DllImport("hid.dll")] private static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr data);
    [DllImport("hid.dll")] private static extern bool HidD_FreePreparsedData(IntPtr data);
    [DllImport("hid.dll")] private static extern int HidP_GetCaps(IntPtr data, out HIDP_CAPS caps);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr enumerator, IntPtr hwnd, uint flags);
    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr info, ref Guid g, uint index, ref SP_DEVICE_INTERFACE_DATA data);
    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref SP_DEVICE_INTERFACE_DATA data, IntPtr detail, uint size, out uint required, IntPtr info);
    [DllImport("setupapi.dll")] private static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool WriteFile(SafeFileHandle h, byte[] buf, uint len, out uint written, IntPtr overlapped);

    private const uint GENERIC_READ = 0x80000000, GENERIC_WRITE = 0x40000000, SHARE_RW = 3, OPEN_EXISTING = 3;

    /// <summary>Takılı tüm HID arayüzlerinin benzersiz VID:PID çiftleri (açmaz; teşhis ve "Hakkında" için).</summary>
    public static List<(int Vid, int Pid)> ListIds()
    {
        var res = new List<(int, int)>();
        HidD_GetHidGuid(out var g);
        IntPtr set = SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 0x12);
        if (set == IntPtr.Zero || set == new IntPtr(-1)) return res;
        try
        {
            for (uint i = 0; i < 512; i++)
            {
                var d = new SP_DEVICE_INTERFACE_DATA { cbSize = Marshal.SizeOf<SP_DEVICE_INTERFACE_DATA>() };
                if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d)) break;
                SetupDiGetDeviceInterfaceDetail(set, ref d, IntPtr.Zero, 0, out uint req, IntPtr.Zero);
                IntPtr buf = Marshal.AllocHGlobal((int)req);
                try
                {
                    Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                    if (!SetupDiGetDeviceInterfaceDetail(set, ref d, buf, req, out req, IntPtr.Zero)) continue;
                    string path = Marshal.PtrToStringAuto(IntPtr.Add(buf, 4)) ?? "";
                    var m = System.Text.RegularExpressions.Regex.Match(path, @"vid_([0-9a-f]{4})&pid_([0-9a-f]{4})",
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    if (!m.Success) continue;
                    var id = (Convert.ToInt32(m.Groups[1].Value, 16), Convert.ToInt32(m.Groups[2].Value, 16));
                    if (!res.Contains(id)) res.Add(id);
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
        return res;
    }

    /// <summary>"5131:2007" biçimindeki (onaltılık) kimliği çözer.</summary>
    public static bool TryParseId(string text, out int vid, out int pid)
    {
        vid = pid = 0;
        var parts = (text ?? "").Trim().Split(':', '-', ' ');
        return parts.Length == 2
            && int.TryParse(parts[0], System.Globalization.NumberStyles.HexNumber, null, out vid)
            && int.TryParse(parts[1], System.Globalization.NumberStyles.HexNumber, null, out pid)
            && vid is > 0 and <= 0xFFFF && pid is >= 0 and <= 0xFFFF;
    }

    /// <summary>VID/PID'e uyan ilk HID arayüz yolunu döndürür (açmaz).</summary>
    public static string FindPath(int vid, int pid)
    {
        string v = "vid_" + vid.ToString("x4"), p = "pid_" + pid.ToString("x4");
        HidD_GetHidGuid(out var g);
        IntPtr set = SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 0x12); // PRESENT | DEVICEINTERFACE
        if (set == IntPtr.Zero || set == new IntPtr(-1)) return null;
        try
        {
            for (uint i = 0; i < 256; i++)
            {
                var d = new SP_DEVICE_INTERFACE_DATA { cbSize = Marshal.SizeOf<SP_DEVICE_INTERFACE_DATA>() };
                if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d)) break;
                SetupDiGetDeviceInterfaceDetail(set, ref d, IntPtr.Zero, 0, out uint req, IntPtr.Zero);
                IntPtr buf = Marshal.AllocHGlobal((int)req);
                try
                {
                    Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6); // cbSize
                    if (SetupDiGetDeviceInterfaceDetail(set, ref d, buf, req, out req, IntPtr.Zero))
                    {
                        string path = Marshal.PtrToStringAuto(IntPtr.Add(buf, 4));
                        if (path != null && path.Contains(v, StringComparison.OrdinalIgnoreCase) && path.Contains(p, StringComparison.OrdinalIgnoreCase))
                            return path;
                    }
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
        return null;
    }

    public sealed class Link : IDisposable
    {
        private SafeFileHandle _h;
        public int OutputLength { get; private set; }

        public static Link Open(string path, out string error)
        {
            error = null;
            var h = CreateFile(path, GENERIC_READ | GENERIC_WRITE, SHARE_RW, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
            if (h.IsInvalid) { error = "Cihaz açılamadı (Win32 hata " + Marshal.GetLastWin32Error() + ")"; return null; }
            int len = 0;
            if (HidD_GetPreparsedData(h, out var pp))
            {
                if (HidP_GetCaps(pp, out var caps) >= 0) len = caps.OutputReportByteLength;
                HidD_FreePreparsedData(pp);
            }
            return new Link { _h = h, OutputLength = len };
        }

        public bool Write(byte[] data, out string error)
        {
            error = null;
            if (!WriteFile(_h, data, (uint)data.Length, out _, IntPtr.Zero))
            { error = "Yazma hatası (Win32 " + Marshal.GetLastWin32Error() + ")"; return false; }
            return true;
        }

        public void Dispose() { _h?.Dispose(); _h = null; }
    }
}
