using System.Runtime.InteropServices;

namespace Moss.Windows;

// Only the default output endpoint's scalar and mute flag are read. No audio
// stream is opened. A device switch establishes a new baseline.
internal sealed class OutputVolume : IDisposable
{
    private RenderDevices.IDevices? devices;
    private IAudioEndpointVolume? endpoint;
    internal bool Available => endpoint is not null;
    private string? deviceId;
    private long nextPoll, nextDeviceCheck;
    private (float Level, int Muted)? last;

    public bool Changed(long now)
    {
        if (now < nextPoll) return false;
        nextPoll = now + 125;
        try
        {
            if (endpoint is null || now >= nextDeviceCheck)
            {
                RefreshDevice();
                nextDeviceCheck = now + 3000;
            }
            endpoint!.GetMasterVolumeLevelScalar(out float level);
            endpoint.GetMute(out int muted);
            bool changed = last is { } before &&
                (before.Muted != muted || Math.Abs(before.Level - level) > 0.0001f);
            last = (level, muted);
            return changed;
        }
        catch (Exception e) when (e is COMException or InvalidCastException or InvalidComObjectException or UnauthorizedAccessException)
        {
            // Headphones can disconnect, or Windows Audio can be disabled.
            Dispose();
            nextPoll = now + 3000;
            return false;
        }
    }

    private void RefreshDevice()
    {
        var device = RenderDevices.Default(ref devices);
        try
        {
            device.GetId(out string id);
            if (deviceId == id && endpoint is not null) return;

            var fresh = RenderDevices.Activate<IAudioEndpointVolume>(device);
            if (endpoint is not null) Marshal.ReleaseComObject(endpoint);
            endpoint = fresh;
            deviceId = id;
            last = null;
        }
        finally
        {
            Marshal.ReleaseComObject(device);
        }
    }

    public void Dispose()
    {
        if (endpoint is not null) Marshal.ReleaseComObject(endpoint);
        endpoint = null;
        devices = null;
        deviceId = null;
        last = null;
    }

    // Unused slots preserve the native IUnknown vtable order.
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioEndpointVolume
    {
        void RegisterControlChangeNotify();
        void UnregisterControlChangeNotify();
        void GetChannelCount();
        void SetMasterVolumeLevel();
        void SetMasterVolumeLevelScalar();
        void GetMasterVolumeLevel();
        void GetMasterVolumeLevelScalar(out float level);
        void SetChannelVolumeLevel();
        void SetChannelVolumeLevelScalar();
        void GetChannelVolumeLevel();
        void GetChannelVolumeLevelScalar();
        void SetMute();
        void GetMute(out int muted);
    }
}
