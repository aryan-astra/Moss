using System.Runtime.InteropServices;

namespace Moss.Windows;

// Core Audio can hand the media worker and the window thread the same
// enumerator. The CLR must see one coclass for that identity, whichever
// reader starts first. Let the CLR release the shared enumerator once both
// readers have dropped it. Keep endpoint and session lifetimes separate.
internal static class RenderDevices
{
    internal static IDevice Default(ref IDevices? devices)
    {
        devices ??= (IDevices)new DeviceEnumerator();
        devices.GetDefaultAudioEndpoint(0, 1, out var device); // eRender, eMultimedia
        return device;
    }

    internal static T Activate<T>(IDevice device) where T : class
    {
        var iid = typeof(T).GUID;
        device.Activate(in iid, 0x17, 0, out var instance); // CLSCTX_ALL
        if (instance is T result) return result;
        Marshal.ReleaseComObject(instance);
        throw new InvalidCastException($"Audio endpoint did not expose {typeof(T).Name}.");
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class DeviceEnumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDevices
    {
        void EnumAudioEndpoints();
        void GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDevice
    {
        void Activate(in Guid iid, uint context, nint parameters, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
        void OpenPropertyStore();
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }
}
