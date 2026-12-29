using System.Runtime.InteropServices;

namespace Moss.Windows;

internal sealed class PointerDisplay
{
    private nint monitor;
    private Rectangle bounds;
    private long nextMetrics, nextFullscreen;

    public Rectangle WorkArea { get; private set; }
    public Rectangle Bounds => bounds;
    public float DpiScale { get; private set; } = 1;
    public int RefreshRate { get; private set; } = 60;
    public bool Fullscreen { get; private set; }

    public void Update(Point position, long now, bool checkFullscreen = true)
    {
        nint current = MonitorFromPoint(position, 2); // MONITOR_DEFAULTTONEAREST
        if (current != monitor || now >= nextMetrics)
        {
            if (!TryMonitor(current, out var info)) return;
            monitor = current;
            bounds = info.Bounds.ToRectangle();
            WorkArea = info.Work.ToRectangle();
            DpiScale = GetDpiForMonitor(monitor, 0, out uint dpi, out _) == 0 && dpi > 0
                ? dpi / 96f : 1;
            RefreshRate = CurrentRate(info.Device);
            nextMetrics = now + 1000;
            nextFullscreen = 0;
        }
        if (!checkFullscreen)
        {
            Fullscreen = false;
            nextFullscreen = 0;
        }
        else if (now >= nextFullscreen)
        {
            Fullscreen = CoversDisplay(bounds);
            nextFullscreen = now + 180;
        }
    }

    private static bool TryMonitor(nint handle, out MonitorInfo info)
    {
        info = new MonitorInfo { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
        return handle != 0 && GetMonitorInfoW(handle, ref info);
    }

    // Follow the mode currently driving this monitor. A higher advertised
    // frequency may require a different resolution or display configuration.
    private static int CurrentRate(string? device)
    {
        const uint CurrentSettings = uint.MaxValue;
        var mode = new DisplayMode { Size = (ushort)Marshal.SizeOf<DisplayMode>() };
        return !string.IsNullOrEmpty(device) && EnumDisplaySettingsW(device, CurrentSettings, ref mode)
            ? NormalizeRefreshRate(mode.Frequency) : 60;
    }

    // Windows reports 0 or 1 when a display uses the driver's default rate.
    internal static int NormalizeRefreshRate(uint hz) => hz is >= 2 and <= 1000 ? (int)hz : 60;

    internal static Rectangle Client(nint window)
    {
        Point corner = default;
        return window != 0 && window == GetForegroundWindow() && GetClientRect(window, out var client)
            && ClientToScreen(window, ref corner) && client.Right > 0 && client.Bottom > 0
            ? new(corner.X, corner.Y, client.Right, client.Bottom) : Rectangle.Empty;
    }

    private static unsafe bool CoversDisplay(Rectangle screen)
    {
        // Compare the foreground client to the full monitor, including the
        // taskbar. A maximized window's invisible resize borders can extend
        // beyond the monitor even when its actual content does not.
        nint window = GetForegroundWindow();
        if (window == 0 || window == GetShellWindow() || !GetClientRect(window, out var client))
            return false;
        Point origin = Point.Empty;
        if (!ClientToScreen(window, ref origin) || origin.X > screen.Left || origin.Y > screen.Top ||
            origin.X + client.Right < screen.Right || origin.Y + client.Bottom < screen.Bottom)
            return false;

        char* buffer = stackalloc char[64];
        int length = GetClassNameW(window, buffer, 64);
        ReadOnlySpan<char> name = new(buffer, length);
        return length > 0 && name is not ("Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
        public readonly Rectangle ToRectangle() => Rectangle.FromLTRB(Left, Top, Right, Bottom);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfo
    {
        public uint Size;
        public Rect Bounds, Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string? Device;
    }

    // DEVMODEW includes a printer union and two inline WCHAR[32] buffers.
    // Keep the full public layout, exposing only dmSize and dmDisplayFrequency.
    [StructLayout(LayoutKind.Explicit, Size = 220)]
    private struct DisplayMode
    {
        [FieldOffset(68)] public ushort Size;
        [FieldOffset(184)] public uint Frequency;
    }

    [DllImport("user32.dll")]
    private static extern nint MonitorFromPoint(Point point, uint flags);
    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool EnumDisplaySettingsW(string device, uint index, ref DisplayMode mode);
    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(nint monitor, int type, out uint x, out uint y);
    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")]
    private static extern nint GetShellWindow();
    [DllImport("user32.dll")]
    private static extern bool GetClientRect(nint window, out Rect rect);
    [DllImport("user32.dll")]
    private static extern bool ClientToScreen(nint window, ref Point point);
    [DllImport("user32.dll")]
    private static extern unsafe int GetClassNameW(nint window, char* buffer, int length);
}
