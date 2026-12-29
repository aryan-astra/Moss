using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Moss.Windows;

// One worker per request. A fresh settings apartment sees external Quick
// Settings changes and cannot strand the UI if Windows stops responding.
internal static class NightLightBridge
{
    const int On = 71, Off = 72, Unavailable = 73;
    internal static int ExitCode(bool? enabled) => enabled switch { true => On, false => Off, _ => Unavailable };

    public static Task<bool?> Request(bool toggle) => Request(toggle, RunWorker);

    internal static async Task<bool?> Request(bool toggle, Func<string, Task<bool?>> run)
    {
        // A scheduled change or Quick Settings can make the lamp's last
        // reading stale. Fix the target once, before issuing any write.
        var current = await run("status").ConfigureAwait(false);
        if (!toggle || current is not bool on) return current;
        string command = on ? "off" : "on";
        for (int attempt = 0; attempt < 2; ++attempt)
        {
            // The setter can echo the new value from its own cache before
            // Windows applies it. Only a fresh apartment can confirm it.
            await run(command).ConfigureAwait(false);
            var observed = await run("status").ConfigureAwait(false);
            if (observed == !on) return observed;
            if (attempt != 0 || observed == null) break;

            // Allow for delayed application. Only two independent reads
            // of the old state warrant one more *set* of the same target.
            observed = await run("status").ConfigureAwait(false);
            if (observed != on) return observed;
        }
        return null;
    }

    static async Task<bool?> RunWorker(string command)
    {
        if (Environment.ProcessPath is not string exe) return null;
        var start = new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };
        if (Path.GetFileNameWithoutExtension(exe).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "Moss.dll"));
        start.ArgumentList.Add("--night-light");
        start.ArgumentList.Add(command);
        try
        {
            using var child = Process.Start(start);
            if (child == null) return null;
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            try { await child.WaitForExitAsync(timeout.Token).ConfigureAwait(false); }
            catch (OperationCanceledException)
            {
                if (!child.HasExited) child.Kill();
                return null;
            }
            return child.ExitCode switch { On => true, Off => false, _ => null };
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException or IOException)
        {
            return null;
        }
    }
}

// Watch only the Night light state key. No binary settings are read or
// written. The native settings handler is the sole source of truth.
internal sealed class NightLightMonitor : IDisposable
{
    const string StateKey = @"Software\Microsoft\Windows\CurrentVersion\CloudStore\Store\DefaultAccount\Current\default$windows.data.bluelightreduction.bluelightreductionstate";
    readonly AutoResetEvent changed = new(false);
    RegistryKey? watch;
    double nextCheck;

    public NightLightMonitor()
    {
        try
        {
            watch = Registry.CurrentUser.OpenSubKey(StateKey, writable: false);
            Arm();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            watch?.Dispose();
            watch = null;
        }
    }

    void Arm()
    {
        const int nameOrValue = 1 | 4;
        if (watch != null && RegNotifyChangeKeyValue(watch.Handle, true, nameOrValue, changed.SafeWaitHandle, true) != 0)
        {
            watch.Dispose();
            watch = null;
        }
    }

    internal bool TakeChange() => watch != null && changed.WaitOne(0);

    public bool NeedsRefresh(double now)
    {
        if (now < nextCheck) return false;
        if (watch == null)
        {
            nextCheck = now + 120;
            return true;
        }
        nextCheck = now + .35;
        if (!TakeChange()) return false;
        Arm();
        return true;
    }

    public void Dispose()
    {
        watch?.Dispose();
        changed.Dispose();
    }

    [DllImport("advapi32.dll")]
    static extern int RegNotifyChangeKeyValue(SafeRegistryHandle key, bool subtree, int filter,
        SafeWaitHandle signal, bool asynchronous);
}
