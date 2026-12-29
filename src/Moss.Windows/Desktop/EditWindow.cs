using System.Runtime.InteropServices;

namespace Moss.Windows;

// The WinForms thread can revoke a stale result immediately, even when
// another process has stopped responding to automation requests.
internal readonly record struct EditWindow(nint Foreground, nint Focus, int Process)
{
    public static bool OnInputDesktop()
    {
        const int UoiIo = 6;
        nint desktop = GetThreadDesktop(GetCurrentThreadId());
        return desktop != 0 && GetUserObjectInformationW(desktop, UoiIo, out int input, sizeof(int), out _)
            && input != 0;
    }

    public static EditWindow Current(out Rectangle caret)
    {
        caret = Rectangle.Empty;
        if (!OnInputDesktop()) return default;
        nint window = GetForegroundWindow();
        var info = new ThreadInfo { Size = Marshal.SizeOf<ThreadInfo>() };
        // The blinking bit is harmless. Skip menus, window moves and resizes.
        if (window == 0 || !GetGUIThreadInfo(0, ref info) || info.Active != window ||
            info.Focus == 0 || (info.Flags & ~1) != 0 ||
            GetWindowThreadProcessId(window, out int pid) == 0 ||
            GetWindowThreadProcessId(info.Focus, out int owner) == 0) return default;
        var target = Match(window, info.Focus, pid, owner, pid != owner && IsChild(window, info.Focus));
        if (target == default) return default;

        // Caret geometry is an optional avoidance zone, never proof of typing.
        var box = info.Box;
        if (info.Caret == info.Focus && box.End.Y > box.Start.Y &&
            (MapWindowPoints(info.Caret, 0, ref box, 2) != 0 || Marshal.GetLastPInvokeError() == 0))
        {
            caret = new(box.Start.X, box.Start.Y, Math.Max(1, box.End.X - box.Start.X), box.End.Y - box.Start.Y);
        }
        return target;
    }

    // A hosted browser can own a child HWND in another process. Require a
    // real parent chain in that case and validate UIA against the process
    // that actually owns keyboard focus, never either process interchangeably.
    internal static EditWindow Match(nint window, nint focus, int host, int owner, bool child) =>
        host > 0 && owner > 0 && host != Environment.ProcessId && owner != Environment.ProcessId &&
        (host == owner || child) ? new(window, focus, owner) : default;

    [StructLayout(LayoutKind.Sequential)]
    struct ThreadInfo
    {
        public int Size, Flags;
        public nint Active, Focus, Capture, Menu, Move, Caret;
        public CaretRect Box;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct CaretRect
    {
        public Point Start, End;
    }

    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern nint GetThreadDesktop(uint thread);
    [DllImport("user32.dll")] static extern bool GetUserObjectInformationW(nint desktop, int index,
        out int result, int length, out int needed);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool IsChild(nint parent, nint window);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint window, out int process);
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread, ref ThreadInfo info);
    [DllImport("user32.dll", SetLastError = true)]
    static extern int MapWindowPoints(nint from, nint to, ref CaretRect box, uint count);
}
