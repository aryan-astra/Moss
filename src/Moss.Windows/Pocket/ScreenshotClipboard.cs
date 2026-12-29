using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Moss.Windows;

// Only the owner of a *new* bitmap can identify it as a snip. No clipboard
// history, key hooks or guesses based on the foreground window.
internal sealed class ScreenshotClipboard : NativeWindow, IDisposable
{
    const uint BitmapFormat = 2;
    readonly Action<uint> notify;
    uint previous;

    internal ScreenshotClipboard(Action<uint> notify)
    {
        this.notify = notify;
        CreateHandle(new CreateParams { Parent = -3 }); // HWND_MESSAGE
        previous = GetClipboardSequenceNumber();
        if (!AddClipboardFormatListener(Handle)) DestroyHandle();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg != 0x031D) { base.WndProc(ref m); return; } // WM_CLIPBOARDUPDATE
        uint sequence = GetClipboardSequenceNumber();
        if (sequence == 0 || previous == sequence) return;
        previous = sequence;
        if (IsClipboardFormatAvailable(BitmapFormat)) notify(sequence);
    }

    // Called off the animation thread. Recheck both ownership and sequence
    // under the clipboard lock before asking Windows for any image data.
    internal static Bitmap? Read(uint sequence)
    {
        nint owner = GetClipboardOwner();
        if (owner == 0 || sequence != GetClipboardSequenceNumber()) return null;
        GetWindowThreadProcessId(owner, out uint pid);
        using var process = OpenProcess(0x1000, false, pid); // QUERY_LIMITED_INFORMATION
        var name = new StringBuilder(1024);
        int length = name.Capacity;
        if (process.IsInvalid || !QueryFullProcessImageNameW(process, 0, name, ref length) ||
            !IsSnippingTool(name.ToString())) return null;

        if (!OpenClipboard(0)) throw new IOException();
        try
        {
            GetWindowThreadProcessId(owner, out uint current);
            if (current != pid || GetClipboardOwner() != owner || sequence != GetClipboardSequenceNumber()) return null;
            nint image = GetClipboardData(BitmapFormat);
            int size = Marshal.SizeOf<BitmapInfo>();
            if (image == 0 || GetObjectW(image, size, out var info) != size ||
                !ScreenshotFolder.Fits(info.Width, info.Height)) return null;
            return Image.FromHbitmap(image);
        }
        finally { CloseClipboard(); }
    }

    internal static bool IsSnippingTool(string executable)
    {
        const StringComparison ignore = StringComparison.OrdinalIgnoreCase;
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if (executable.Equals(Path.Combine(Environment.SystemDirectory, "SnippingTool.exe"), ignore) ||
            executable.Equals(Path.Combine(windows, "SystemApps", "MicrosoftWindows.Client.CBS_cw5n1h2txyewy",
                "ScreenClippingHost.exe"), ignore)) return true;

        string apps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps") + "\\";
        if (!executable.StartsWith(apps, ignore)) return false;
        string[] parts = executable[apps.Length..].Split('\\');
        return parts[0].StartsWith("Microsoft.ScreenSketch_", ignore) &&
            parts[0].EndsWith("__8wekyb3d8bbwe", ignore) &&
            (parts.Length == 2 || parts.Length == 3 && parts[1].Equals("SnippingTool", ignore)) &&
            (parts[^1].Equals("SnippingTool.exe", ignore) || parts[^1].Equals("ScreenSketch.exe", ignore) ||
                parts[^1].Equals("ScreenClippingHost.exe", ignore));
    }

    public void Dispose()
    {
        if (Handle == 0) return;
        RemoveClipboardFormatListener(Handle);
        DestroyHandle();
    }

    [StructLayout(LayoutKind.Sequential)]
    struct BitmapInfo
    {
        public int Type, Width, Height, Stride;
        public ushort Planes, Depth;
        public nint Bits;
    }

    [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(nint window);
    [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(nint window);
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] static extern bool IsClipboardFormatAvailable(uint format);
    [DllImport("user32.dll")] static extern nint GetClipboardOwner();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint window, out uint pid);
    [DllImport("user32.dll")] static extern bool OpenClipboard(nint owner);
    [DllImport("user32.dll")] static extern bool CloseClipboard();
    [DllImport("user32.dll")] static extern nint GetClipboardData(uint format);
    [DllImport("gdi32.dll", ExactSpelling = true)] static extern int GetObjectW(nint image, int size, out BitmapInfo info);
    [DllImport("kernel32.dll")] static extern SafeProcessHandle OpenProcess(uint access, bool inherit, uint id);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern bool QueryFullProcessImageNameW(SafeProcessHandle process, uint flags, StringBuilder path, ref int length);
}
