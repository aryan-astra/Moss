using System.Runtime.InteropServices;
using static Moss.Windows.AudioPeaks;
using static Moss.Windows.RenderDevices;
using EndpointVolume = Moss.Windows.OutputVolume.IAudioEndpointVolume;

namespace Moss.Windows;

// Only use Windows' numeric peak meter on a microphone already in use.
// Never create an audio client, open a stream or query the owning process.
internal sealed class SpeechPeaks : ISpeechProbe
{
    static readonly PropertyKey FormFactor = new(new Guid("1DA5D803-D492-4EDD-8C23-E0C0FFEE7F0E"), 0);
    readonly Dictionary<string, Input> active = [];
    IDevices? devices;
    long refreshAt;

    public float? Read(long now, CancellationToken stop)
    {
        if (stop.IsCancellationRequested) return null;
        if (active.Count == 0 || now >= refreshAt)
        {
            Discover(stop);
            refreshAt = now + 2000;
        }

        float level = 0;
        foreach (var (id, input) in active)
        {
            if (stop.IsCancellationRequested) return null;
            if (input.Read(now, stop) is float value)
                level = Math.Max(level, value);
            else
            {
                active.Remove(id);
                input.Dispose();
            }
        }
        return active.Count == 0 ? null : level;
    }

    void Discover(CancellationToken stop)
    {
        // Call apps can select a different input from the Windows default.
        // Retire disappeared devices even if their last session seems alive.
        foreach (var input in active.Values) input.Present = false;
        var inputs = Capture(ref devices);
        try
        {
            inputs.GetCount(out uint count);
            for (uint i = 0; i < Math.Min(count, 16) && !stop.IsCancellationRequested; i++)
            {
                inputs.Item(i, out var device);
                try
                {
                    device.GetId(out string id);
                    if (active.TryGetValue(id, out var current))
                    {
                        current.Present = true;
                        continue;
                    }
                    if (!IsMicrophone(device) || stop.IsCancellationRequested) continue;
                    if (FindInput(device, stop) is { } input) active.Add(id, input);
                }
                catch (Exception error) when (error is COMException or InvalidCastException or UnauthorizedAccessException)
                {
                    // A disconnected or inaccessible input cannot contribute.
                }
                finally { Marshal.ReleaseComObject(device); }
            }
        }
        finally { Marshal.ReleaseComObject(inputs); }
    }

    static bool IsMicrophone(IDevice device)
    {
        device.OpenPropertyStore(0, out var store); // STGM_READ
        try
        {
            store.GetValue(in FormFactor, out var value);
            try
            {
                // PKEY_AudioEndpoint_FormFactor (VT_UI4). Skip line-in, stereo
                // mix and unknown types without retrieving a device name.
                return value.Type == 19 && value.Value is 4 or 5 or 6; // Microphone, Headset, Handset
            }
            finally { PropVariantClear(ref value); }
        }
        finally { Marshal.ReleaseComObject(store); }
    }

    static Input? FindInput(IDevice device, CancellationToken stop)
    {
        var manager = Activate<ISessionManager>(device);
        ISessions? list = null;
        try
        {
            manager.GetSessionEnumerator(out list);
            list.GetCount(out int count);
            for (int i = 0; i < Math.Min(count, 32) && !stop.IsCancellationRequested; i++)
            {
                list.GetSession(i, out var session);
                EndpointVolume? endpoint = null;
                bool retained = false;
                try
                {
                    if (!Running(session)) continue;
                    endpoint = Activate<EndpointVolume>(device);
                    if (!Unmuted(endpoint) || stop.IsCancellationRequested) return null;
                    var input = new Input(session, endpoint, Activate<IMeter>(device));
                    retained = true;
                    return input;
                }
                finally
                {
                    if (!retained)
                    {
                        if (endpoint != null) Marshal.ReleaseComObject(endpoint);
                        Marshal.ReleaseComObject(session);
                    }
                }
            }
            return null;
        }
        finally
        {
            if (list != null) Marshal.ReleaseComObject(list);
            Marshal.ReleaseComObject(manager);
        }
    }

    static bool Running(ISession session)
    {
        session.GetState(out int state);
        if (state != 1 || session is not IVolume volume) return false; // AudioSessionStateActive
        volume.GetMute(out int muted);
        if (muted != 0) return false;
        volume.GetMasterVolume(out float scalar);
        return scalar is > 0 and <= 1;
    }

    static bool Unmuted(EndpointVolume endpoint)
    {
        endpoint.GetMute(out int muted);
        if (muted != 0) return false;
        endpoint.GetMasterVolumeLevelScalar(out float scalar);
        return scalar is > 0 and <= 1;
    }

    internal sealed class Input(ISession session, EndpointVolume endpoint, IMeter meter) : IDisposable
    {
        readonly SpeechActivity activity = new();
        public bool Present = true;

        public float? Read(long now, CancellationToken stop)
        {
            // The meter precedes endpoint attenuation. Recheck both controls
            // before every read, even during a gap between syllables.
            if (!Present || !Running(session) || !Unmuted(endpoint) || stop.IsCancellationRequested) return null;
            meter.GetPeakValue(out float peak);
            return peak is >= 0 and <= 1 ? activity.Update(peak, now) : null;
        }

        public void Dispose()
        {
            Marshal.ReleaseComObject(meter);
            Marshal.ReleaseComObject(endpoint);
            Marshal.ReleaseComObject(session);
        }
    }

    public void Dispose()
    {
        foreach (var input in active.Values) input.Dispose();
        active.Clear();
        devices = null;
    }
}
