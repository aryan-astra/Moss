using System.Runtime.InteropServices;

namespace Moss.Windows;

// Only the default output endpoint's scalar and mute flag are read. No audio
// stream is opened. A device switch establishes a new baseline.
internal sealed class OutputVolume : IDisposable
{
    private IMMDeviceEnumerator? enumerator;
    private IAudioEndpointVolume? endpoint;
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
        catch (COMException)
        {
            // Headphones can disconnect, or Windows Audio can be disabled.
            Dispose();
            nextPoll = now + 3000;
            return false;
        }
    }

    private void RefreshDevice()
    {
        enumerator ??= (IMMDeviceEnumerator)new DeviceEnumerator();
        enumerator.GetDefaultAudioEndpoint(0, 1, out var device); // eRender, eMultimedia
        try
        {
            device.GetId(out string id);
            if (deviceId == id && endpoint is not null) return;

            var iid = typeof(IAudioEndpointVolume).GUID;
            device.Activate(in iid, 0x17, 0, out var fresh); // CLSCTX_ALL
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
        if (enumerator is not null) Marshal.ReleaseComObject(enumerator);
        endpoint = null;
        enumerator = null;
        deviceId = null;
        last = null;
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class DeviceEnumerator { }

    // Unused slots preserve the native IUnknown vtable order.
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints();
        void GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        void Activate(in Guid iid, uint context, nint parameters, out IAudioEndpointVolume endpoint);
        void OpenPropertyStore();
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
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
