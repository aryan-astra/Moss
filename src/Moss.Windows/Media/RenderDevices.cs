using System.Runtime.InteropServices;

namespace Moss.Windows;

// Core Audio can hand the media workers and the window thread the same
// enumerator. The CLR must see one coclass for that identity, whichever
// reader starts first. Let the CLR release the shared enumerator once all
// readers have dropped it. Keep endpoint and session lifetimes separate.
internal static class RenderDevices
{
    internal static IDevice Default(ref IDevices? devices)
    {
        devices ??= (IDevices)new DeviceEnumerator();
        devices.GetDefaultAudioEndpoint(0, 1, out var device); // eRender, eMultimedia
        return device;
    }

    internal static IDeviceCollection Capture(ref IDevices? devices)
    {
        devices ??= (IDevices)new DeviceEnumerator();
        devices.EnumAudioEndpoints(1, 1, out var inputs); // eCapture, DEVICE_STATE_ACTIVE
        return inputs;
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
        void EnumAudioEndpoints(int flow, uint states, out IDeviceCollection devices);
        void GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDeviceCollection
    {
        void GetCount(out uint count);
        void Item(uint index, out IDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDevice
    {
        void Activate(in Guid iid, uint context, nint parameters, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
        void OpenPropertyStore(uint mode, out IPropertyStore properties);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPropertyStore
    {
        void GetCount();
        void GetAt();
        void GetValue(in PropertyKey key, out PropVariant value);
    }

    [StructLayout(LayoutKind.Sequential)]
    internal readonly record struct PropertyKey(Guid Format, uint Id);

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    internal struct PropVariant
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(8)] public uint Value;
    }

    [DllImport("ole32.dll")]
    internal static extern int PropVariantClear(ref PropVariant value);
}
