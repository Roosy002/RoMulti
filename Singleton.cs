using System.Diagnostics;
using System.Runtime.InteropServices;

namespace RoMulti;

/// <summary>
/// Roblox uses a named object to block a second client.
/// Method A (MultiBloxy / Fliktem): hold that name ourselves before Roblox starts.
/// Method B (Clayell / handle.exe): close the handle inside already-running Roblox processes.
/// </summary>
internal sealed class Singleton
{
    public static readonly string[] Names = { "ROBLOX_singletonEvent", "ROBLOX_singletonMutex" };
    private readonly Dictionary<string, Mutex> _held = new();

    /// <summary>True only when every lock name is held by us.</summary>
    public bool IsActive => _held.Count == Names.Length;
    public bool IsPartial => _held.Count > 0 && !IsActive;

    /// <summary>Returns null on success, otherwise an error message (names we could not take).</summary>
    public string Enable()
    {
        var errors = new List<string>();
        foreach (var n in Names)
        {
            if (_held.ContainsKey(n)) continue;
            try { _held[n] = new Mutex(false, n); }
            catch (WaitHandleCannotBeOpenedException) { errors.Add($"{n}: açık bir Roblox tarafından tutuluyor"); }
            catch (Exception ex) { errors.Add($"{n}: {ex.GetType().Name}"); }
        }
        return errors.Count == 0 ? null : string.Join("\n", errors);
    }

    public void Disable()
    {
        foreach (var m in _held.Values)
        {
            try { m.Dispose(); } catch { }
        }
        _held.Clear();
    }

    /// <summary>Closes ROBLOX_singleton* handles inside running RobloxPlayerBeta processes. Returns count closed.</summary>
    public static int CloseHandlesInRoblox(out string error) => CloseHandles("RobloxPlayerBeta", Names, out error);

    /// <summary>Closes handles named like any of <paramref name="names"/> inside every process called <paramref name="processName"/>.</summary>
    public static int CloseHandles(string processName, string[] names, out string error)
    {
        error = null;
        var pids = Process.GetProcessesByName(processName).Select(p => p.Id).ToHashSet();
        if (pids.Count == 0) return 0;

        int len = 1 << 20;
        IntPtr buf = IntPtr.Zero;
        try
        {
            while (true)
            {
                buf = Marshal.AllocHGlobal(len);
                uint st = Native.NtQuerySystemInformation(Native.SystemExtendedHandleInformation, buf, len, out int ret);
                if (st == Native.STATUS_INFO_LENGTH_MISMATCH)
                {
                    Marshal.FreeHGlobal(buf); buf = IntPtr.Zero;
                    len = Math.Max(len * 2, ret + 0x10000);
                    continue;
                }
                if (st != 0) { error = $"NtQuerySystemInformation 0x{st:X8}"; return 0; }
                break;
            }

            long count = Marshal.ReadIntPtr(buf).ToInt64();
            int entrySize = Marshal.SizeOf<Native.HandleEntryEx>();
            IntPtr first = buf + IntPtr.Size * 2;
            var procHandles = new Dictionary<int, IntPtr>();
            int closed = 0;
            IntPtr self = Native.GetCurrentProcess();

            for (long i = 0; i < count; i++)
            {
                var e = Marshal.PtrToStructure<Native.HandleEntryEx>(first + (int)(i * entrySize));
                int pid = (int)e.UniqueProcessId.ToUInt64();
                if (!pids.Contains(pid)) continue;

                if (!procHandles.TryGetValue(pid, out IntPtr hProc))
                {
                    hProc = Native.OpenProcess(Native.PROCESS_DUP_HANDLE, false, pid);
                    procHandles[pid] = hProc;
                    if (hProc == IntPtr.Zero) error = $"PID {pid} açılamadı (Win32 {Marshal.GetLastWin32Error()})";
                }
                if (hProc == IntPtr.Zero) continue;

                IntPtr h = (IntPtr)(long)e.HandleValue.ToUInt64();
                if (!Native.DuplicateHandle(hProc, h, self, out IntPtr dup, 0, false, Native.DUPLICATE_SAME_ACCESS))
                    continue;
                try
                {
                    // Only query names of Event/Mutant objects (name queries on pipes can hang).
                    string type = QueryString(dup, Native.ObjectTypeInformation);
                    if (type != "Event" && type != "Mutant") continue;
                    string name = QueryString(dup, Native.ObjectNameInformation);
                    if (name == null || !names.Any(n => name.EndsWith(n, StringComparison.Ordinal))) continue;
                }
                finally { Native.CloseHandle(dup); }

                if (Native.DuplicateHandle(hProc, h, IntPtr.Zero, out _, 0, false, Native.DUPLICATE_CLOSE_SOURCE))
                    closed++;
            }

            foreach (var hp in procHandles.Values)
                if (hp != IntPtr.Zero) Native.CloseHandle(hp);
            return closed;
        }
        finally
        {
            if (buf != IntPtr.Zero) Marshal.FreeHGlobal(buf);
        }
    }

    private static string QueryString(IntPtr h, int infoClass)
    {
        const int size = 0x1000;
        IntPtr b = Marshal.AllocHGlobal(size);
        try
        {
            if (Native.NtQueryObject(h, infoClass, b, size, out _) != 0) return null;
            var us = Marshal.PtrToStructure<Native.UnicodeString>(b);
            if (us.Buffer == IntPtr.Zero || us.Length == 0) return null;
            return Marshal.PtrToStringUni(us.Buffer, us.Length / 2);
        }
        finally { Marshal.FreeHGlobal(b); }
    }
}
