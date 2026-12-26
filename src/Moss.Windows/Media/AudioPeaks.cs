using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Moss.Windows;

// Only read numeric render-session meters on the default multimedia output.
// An endpoint-wide peak alone would make Moss react to its own effects.
internal sealed class AudioPeaks : IDisposable
{
    private readonly List<(ISession Session, IMeter Meter, int Pid)> sessions = [];
    private long refreshAt;
    private int lastPid;
    private string lastName = "";

    public (float Peak, string Source) Read(long now)
    {
        if (now >= refreshAt)
        {
            refreshAt = now + 1250;
            ReleaseSessions();
            try { Refresh(); }
            catch (Exception e) when (e is COMException or InvalidCastException or UnauthorizedAccessException)
            {
                // No endpoint, Windows Audio stopped, or a device was removed.
                ReleaseSessions();
                refreshAt = now + 3500;
            }
        }

        float peak = 0;
        int pid = 0;
        foreach (var item in sessions)
        {
            try
            {
                item.Meter.GetPeakValue(out float value);
                if (!float.IsFinite(value) || value <= peak || value <= .001f) continue;
                if (item.Session is IVolume volume)
                {
                    volume.GetMute(out int muted);
                    if (muted != 0) continue;
                    volume.GetMasterVolume(out float scalar);
                    if (scalar <= 0) continue;
                }
                peak = value;
                pid = item.Pid;
            }
            catch (COMException) { } // An app can close between reads.
        }
        if (pid == 0) return (0, "");
        if (pid != lastPid)
        {
            lastPid = pid;
            lastName = NameOf(pid);
        }
        return (peak, lastName);
    }

    internal static bool Include(int pid, bool system) =>
        !system && pid > 0 && pid != Environment.ProcessId;

    private static string NameOf(int pid)
    {
        try
        {
            using var app = Process.GetProcessById(pid);
            return MediaMonitor.SourceName(app.ProcessName);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return "Windows audio";
        }
    }

    private void Refresh()
    {
        var devices = (IDevices)new DeviceEnumerator();
        IDevice? device = null;
        ISessionManager? manager = null;
        ISessions? list = null;
        try
        {
            devices.GetDefaultAudioEndpoint(0, 1, out device); // eRender, eMultimedia
            var iid = typeof(ISessionManager).GUID;
            device.Activate(in iid, 0x17, 0, out manager);
            manager.GetSessionEnumerator(out list);
            list.GetCount(out int count);
            for (int i = 0; i < count; i++)
            {
                list.GetSession(i, out var session);
                bool retained = false;
                try
                {
                    if (session is not ISession2 details || session is not IMeter meter) continue;
                    details.GetState(out int state);
                    if (state != 1) continue; // AudioSessionStateActive
                    details.GetProcessId(out int pid);
                    if (!Include(pid, details.IsSystemSoundsSession() == 0)) continue;
                    sessions.Add((session, meter, pid));
                    retained = true;
                }
                catch (COMException) { }
                finally
                {
                    if (!retained) Marshal.ReleaseComObject(session);
                }
            }
        }
        finally
        {
            if (list != null) Marshal.ReleaseComObject(list);
            if (manager != null) Marshal.ReleaseComObject(manager);
            if (device != null) Marshal.ReleaseComObject(device);
            Marshal.ReleaseComObject(devices);
        }
    }

    public void Dispose() => ReleaseSessions();

    private void ReleaseSessions()
    {
        foreach (var item in sessions) Marshal.ReleaseComObject(item.Session);
        sessions.Clear();
    }

    // Unused methods only preserve the native vtable offsets.
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class DeviceEnumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDevices
    {
        void EnumAudioEndpoints();
        void GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDevice
    {
        void Activate(in Guid iid, uint context, nint parameters, out ISessionManager manager);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISessionManager
    {
        void GetAudioSessionControl();
        void GetSimpleAudioVolume();
        void GetSessionEnumerator(out ISessions sessions);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISessions
    {
        void GetCount(out int count);
        void GetSession(int index, out ISession control);
    }

    [ComImport, Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISession { }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISession2
    {
        void GetState(out int state);
        void GetDisplayName();
        void SetDisplayName();
        void GetIconPath();
        void SetIconPath();
        void GetGroupingParam();
        void SetGroupingParam();
        void RegisterAudioSessionNotification();
        void UnregisterAudioSessionNotification();
        void GetSessionIdentifier();
        void GetSessionInstanceIdentifier();
        void GetProcessId(out int pid);
        [PreserveSig] int IsSystemSoundsSession();
    }

    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMeter
    {
        void GetPeakValue(out float peak);
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IVolume
    {
        void SetMasterVolume();
        void GetMasterVolume(out float value);
        void SetMute();
        void GetMute(out int muted);
    }
}
