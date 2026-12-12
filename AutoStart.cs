using System.Diagnostics;

namespace SevilenMonitor;

/// <summary>
/// Windows ile birlikte başlatma. Uygulama yönetici hakkı istediği için kayıt defteri "Run" yerine
/// "en yüksek ayrıcalıklı zamanlanmış görev" kullanılır: oturum açılışında UAC sorusu çıkmadan başlar.
/// </summary>
public static class AutoStart
{
    private const string TaskName = "SevilenMonitor";

    private static (int code, string output) Run(string args)
    {
        try
        {
            var psi = new ProcessStartInfo("schtasks.exe", args)
            {
                CreateNoWindow = true, UseShellExecute = false,
                RedirectStandardOutput = true, RedirectStandardError = true,
            };
            using var p = Process.Start(psi);
            string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
            p.WaitForExit(15000);
            return (p.ExitCode, o.Trim());
        }
        catch (Exception ex) { return (-1, ex.Message); }
    }

    public static bool IsEnabled() => Run($"/Query /TN {TaskName}").code == 0;

    public static bool Set(bool on, out string error)
    {
        error = null;
        (int code, string output) r;
        if (on)
        {
            string exe = Environment.ProcessPath ?? "";
            r = Run($"/Create /F /TN {TaskName} /SC ONLOGON /RL HIGHEST /TR \"\\\"{exe}\\\" --tray\"");
        }
        else
        {
            if (!IsEnabled()) return true;
            r = Run($"/Delete /F /TN {TaskName}");
        }
        if (r.code != 0) { error = r.output; return false; }
        return true;
    }
}
