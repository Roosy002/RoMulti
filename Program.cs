using System.Diagnostics;

namespace RoMulti;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var selftest = args.FirstOrDefault(a => a.StartsWith("--selftest-handles="));
        if (selftest != null) return SelfTestHandles(selftest["--selftest-handles=".Length..]);

        using var appMutex = new Mutex(true, @"Local\RoMulti_app", out bool first);
        if (!first)
        {
            MessageBox.Show("RoMulti zaten çalışıyor (sistem tepsisine bakın).", "RoMulti");
            return 1;
        }
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
        return 0;
    }

    /// <summary>
    /// Verifies the "double instance" handle closer without touching Roblox:
    /// a helper process holds a named event, we close it inside that process, then check the name is gone.
    /// </summary>
    private static int SelfTestHandles(string outFile)
    {
        const string name = "RoMulti_selftest_evt";
        var log = new List<string>();
        Process helper = null;
        try
        {
            string script = $"$e = New-Object System.Threading.EventWaitHandle($false, 'ManualReset', '{name}'); Start-Sleep 30";
            helper = Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -Command \"{script}\"")
            { CreateNoWindow = true, UseShellExecute = false });
            bool existed = false;
            for (int i = 0; i < 40 && !existed; i++)
            {
                Thread.Sleep(250);
                if (EventWaitHandle.TryOpenExisting(name, out var h)) { existed = true; h.Dispose(); }
            }
            log.Add("helper event created: " + existed);

            int closed = Singleton.CloseHandles("powershell", new[] { name }, out string err);
            log.Add("handles closed: " + closed + (err != null ? " (warn: " + err + ")" : ""));

            bool stillExists = EventWaitHandle.TryOpenExisting(name, out var h2);
            h2?.Dispose();
            log.Add("event still exists: " + stillExists);
            log.Add("helper still running: " + !helper.HasExited);
            bool pass = existed && closed >= 1 && !stillExists && !helper.HasExited;
            log.Add(pass ? "RESULT: PASS" : "RESULT: FAIL");
            File.WriteAllLines(outFile, log);
            return pass ? 0 : 2;
        }
        catch (Exception ex)
        {
            log.Add("EXCEPTION: " + ex);
            File.WriteAllLines(outFile, log);
            return 3;
        }
        finally
        {
            try { helper?.Kill(); } catch { }
        }
    }
}
