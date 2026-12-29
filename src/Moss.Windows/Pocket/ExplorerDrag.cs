using System.Runtime.InteropServices;

namespace Moss.Windows;

internal static class ExplorerDrag
{
    // A press in a folder view may also start a selection. Only the OLE
    // drop target can confirm that the pointer is carrying files.
    public static bool MayStartAt(Point screen) => IsFileList(WindowFromPoint(screen));

    internal static uint FileThread(Point screen)
    {
        nint list = WindowFromPoint(screen);
        return IsFileList(list) ? GetWindowThreadProcessId(list, 0) : 0;
    }

    private static unsafe bool IsFileList(nint window)
    {
        const uint Parent = 1, Root = 2;
        const int Capacity = 64;
        char* buffer = stackalloc char[Capacity];
        ReadOnlySpan<char> ClassOf(nint handle) => new(buffer, GetClassNameW(handle, buffer, Capacity));

        // Modern Explorer also uses DirectUIHWND outside the file list.
        // The desktop uses a classic list under the same shell view.
        if (window == 0 || ClassOf(window) is not ("DirectUIHWND" or "SysListView32")) return false;
        nint view = GetAncestor(window, Parent);
        if (view == 0 || ClassOf(view) is not "SHELLDLL_DefView") return false;
        nint root = GetAncestor(view, Root);
        return root != 0 && ClassOf(root) is "CabinetWClass" or "ExploreWClass" or "Progman" or "WorkerW";
    }

    [DllImport("user32.dll")] private static extern nint WindowFromPoint(Point point);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, nint process);
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint window, uint flags);
    [DllImport("user32.dll")] private static extern unsafe int GetClassNameW(nint window, char* buffer, int size);
}
