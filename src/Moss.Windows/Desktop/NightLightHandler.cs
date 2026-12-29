using System.Runtime.InteropServices;
using WinRT;

namespace Moss.Windows;

// Only run in a fresh, time-limited STA helper. The native Quick Settings
// interface is private to Windows and can cache stale state in a long-lived process.
internal static class NightLightHandler
{
    const string Tile = "SystemSettings_Display_BlueLight_ManualToggleQuickAction";
    const int SingleThreaded = 0, BooleanSetting = 3;

    public static bool? Run(bool toggle)
    {
        if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA || RoInitialize(SingleThreaded) < 0)
            return null;

        try
        {
            using var id = new HString(Tile);
            var item = GetSetting(id.Value);
            try
            {
                using var name = new HString(item.GetId());
                if (MarshalString.FromAbi(name.Value) != Tile || item.GetSettingType() != BooleanSetting)
                    return null;
                using var key = new HString("Value");
                var current = ReadWhenReady(item, key.Value, null);
                if (!toggle || current is not bool on) return current;

                var boxed = MarshalInspectable<object>.FromManaged(!on);
                try { item.SetValue(key.Value, boxed); }
                finally { MarshalInspectable<object>.DisposeAbi(boxed); }
                return ReadWhenReady(item, key.Value, !on);
            }
            finally { Marshal.ReleaseComObject(item); }
        }
        catch (Exception) { return null; }
        finally { RoUninitialize(); }
    }

    // The handler posts work to this apartment during initialization and after
    // a write. Ignore transient defaults and confirm the requested state.
    static bool? ReadWhenReady(ISettingItem item, nint property, bool? desired)
    {
        var deadline = Environment.TickCount64 + 1200;
        bool? previous = null;
        while (Environment.TickCount64 < deadline)
        {
            Application.DoEvents();
            if (item.IsEnabled() && item.IsApplicable() && !item.IsUpdating())
            {
                var value = item.GetValue(property);
                try
                {
                    if (MarshalInspectable<object>.FromAbi(value) is not bool on) return null;
                    if (previous == on && (desired == null || desired == on)) return on;
                    previous = on;
                }
                finally { MarshalInspectable<object>.DisposeAbi(value); }
            }
            else previous = null;
            Thread.Sleep(60);
        }
        return null;
    }

    sealed class HString(nint value) : IDisposable
    {
        public HString(string text) : this(MarshalString.FromManaged(text)) { }
        public nint Value { get; } = value;
        public void Dispose() => MarshalString.DisposeAbi(Value);
    }

    [DllImport("combase.dll")]
    static extern int RoInitialize(int mode);

    [DllImport("combase.dll")]
    static extern void RoUninitialize();

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("SettingsHandlers_Display.dll", ExactSpelling = true, PreserveSig = false)]
    static extern ISettingItem GetSetting(nint id);

    // IInspectable's three additional slots precede the setting's members.
    [ComImport, Guid("40C037CC-D8BF-489E-8697-D66BAA3221BF"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISettingItem
    {
        void Slot03(); void Slot04(); void Slot05();
        nint GetId();
        int GetSettingType();
        void Slot08();
        [return: MarshalAs(UnmanagedType.U1)] bool IsEnabled();
        [return: MarshalAs(UnmanagedType.U1)] bool IsApplicable();
        void Slot11();
        [return: MarshalAs(UnmanagedType.U1)] bool IsUpdating();
        nint GetValue(nint key);
        void SetValue(nint key, nint value);
    }
}
