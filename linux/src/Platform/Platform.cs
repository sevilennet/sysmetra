using System.Diagnostics;
using System.Net.Sockets;
using System.Text;

namespace SevilenMonitor.Platform;

/// <summary>Oturum açılınca başlatma: ~/.config/autostart/sevilen-monitor.desktop (XDG, KDE/GNOME ortak).</summary>
public static class AutoStart
{
    private static string File_ => Path.Combine(
        Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } x ? x
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config"),
        "autostart", "sevilen-monitor.desktop");

    public static bool IsEnabled() => File.Exists(File_);

    public static bool Set(bool on, out string error)
    {
        error = null;
        try
        {
            if (!on) { if (File.Exists(File_)) File.Delete(File_); return true; }
            Directory.CreateDirectory(Path.GetDirectoryName(File_)!);
            File.WriteAllText(File_,
                "[Desktop Entry]\nType=Application\nName=Sevilen Monitor\n" +
                $"Exec={Launcher()} --tray\nIcon=io.github.sevilennet.SevilenMonitor\nX-GNOME-Autostart-enabled=true\nX-KDE-autostart-after=panel\nTerminal=false\n");
            return true;
        }
        catch (Exception ex) { error = ex.Message; return false; }
    }

    /// <summary>Kurulu başlatıcı varsa onu, yoksa çalışan programın kendisini kullanır.</summary>
    public static string Launcher()
    {
        foreach (var p in new[] { "/usr/bin/sevilen-monitor", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "bin", "sevilen-monitor") })
            if (File.Exists(p)) return p;
        return Environment.ProcessPath ?? "sevilen-monitor";
    }
}

/// <summary>
/// Tek kopya: $XDG_RUNTIME_DIR/sevilen-monitor.sock. İkinci açılış çalışan kopyaya "show" gönderir ve çıkar.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private readonly string _path;
    private Socket _server;
    public event Action ShowRequested;

    public SingleInstance()
    {
        var dir = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
        if (string.IsNullOrEmpty(dir)) dir = Path.GetTempPath();
        _path = Path.Combine(dir, "sevilen-monitor.sock");
    }

    /// <summary>Başka kopya çalışıyorsa ona haber verir ve true döner.</summary>
    public bool SignalExisting()
    {
        if (!File.Exists(_path)) return false;
        try
        {
            using var s = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            s.Connect(new UnixDomainSocketEndPoint(_path));
            s.Send(Encoding.ASCII.GetBytes("show\n"));
            return true;
        }
        catch { try { File.Delete(_path); } catch { } return false; }   // eski, sahipsiz soket
    }

    public void Listen()
    {
        try
        {
            if (File.Exists(_path)) File.Delete(_path);
            _server = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            _server.Bind(new UnixDomainSocketEndPoint(_path));
            _server.Listen(4);
            new Thread(() =>
            {
                while (_server != null)
                {
                    try
                    {
                        using var c = _server.Accept();
                        var buf = new byte[16]; int n = c.Receive(buf);
                        if (Encoding.ASCII.GetString(buf, 0, n).StartsWith("show")) ShowRequested?.Invoke();
                    }
                    catch { if (_server == null) break; Thread.Sleep(200); }
                }
            }) { IsBackground = true, Name = "single-instance" }.Start();
        }
        catch { }
    }

    public void Dispose()
    {
        var s = _server; _server = null;
        try { s?.Close(); } catch { }
        try { File.Delete(_path); } catch { }
    }
}

/// <summary>İzin kurulumu: udev kuralı, modüller ve grup (pkexec ile tek seferlik yönetici onayı).</summary>
public static class PermissionSetup
{
    public static bool RulesInstalled => File.Exists("/etc/udev/rules.d/70-sevilen-monitor.rules")
                                      || File.Exists("/usr/lib/udev/rules.d/70-sevilen-monitor.rules");

    /// <summary>Kullanıcı "sevilen-monitor" grubunda ama bu oturumda henüz etkin değil mi?</summary>
    public static bool NeedsRelogin()
    {
        try
        {
            var line = File.ReadLines("/etc/group").FirstOrDefault(l => l.StartsWith("sevilen-monitor:"));
            if (line == null) return false;
            var gid = line.Split(':')[2];
            string user = Environment.UserName;
            bool member = line.Split(':')[3].Split(',').Contains(user);
            bool active = File.ReadLines("/proc/self/status").FirstOrDefault(l => l.StartsWith("Groups:"))?
                              .Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries).Contains(gid) == true;
            return member && !active;
        }
        catch { return false; }
    }

    public static string FindSetupScript()
    {
        var baseDir = AppContext.BaseDirectory;
        foreach (var p in new[]
        {
            "/usr/lib/sevilen-monitor/sevilen-monitor-setup",
            Path.Combine(baseDir, "packaging", "sevilen-monitor-setup"),
            Path.Combine(baseDir, "..", "..", "..", "..", "packaging", "sevilen-monitor-setup"),
        })
            if (File.Exists(p)) return Path.GetFullPath(p);
        return null;
    }

    public static async Task<(bool ok, string message)> RunAsync()
    {
        var script = FindSetupScript();
        if (script == null) return (false, "sevilen-monitor-setup bulunamadı");
        try
        {
            var psi = new ProcessStartInfo("pkexec", new[] { script, "install", Path.GetDirectoryName(script)! })
            { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            using var p = Process.Start(psi)!;
            string o = await p.StandardOutput.ReadToEndAsync(), e = await p.StandardError.ReadToEndAsync();
            await p.WaitForExitAsync();
            return (p.ExitCode == 0, (o + e).Trim());
        }
        catch (Exception ex) { return (false, ex.Message); }
    }
}
