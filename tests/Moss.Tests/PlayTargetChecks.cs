using System.Runtime.InteropServices;
using Moss.Windows;

// Address only our own offscreen HWNDs. No cursor movement or desktop input.
internal static class PlayTargetChecks
{
    private const int Down = 0x201, Up = 0x202, Move = 0x200, Hit = 0x84;

    public static void Run()
    {
        var desktop = SystemInformation.VirtualScreen;
        var box = new Rectangle(desktop.Left - 700, desktop.Top - 500, 52, 52);
        var center = new Point(box.Left + 26, box.Top + 26);
        var active = GetActiveWindow();
        var focus = GetFocus();
        var edges = new List<(Point Position, bool Down)>();
        using var toy = new PlayTarget((p, down) => edges.Add((p, down)));
        using var head = new PlayTarget((p, down) => edges.Add((p, down)));
        nint handle = toy.Handle;
        Check(GetCapture() == 0, "Test thread already had mouse capture");
        toy.Show(box);
        const int expected = 0x08000000 | 0x80000 | 0x80 | 0x8;
        var styles = GetWindowLongPtrW(handle, -20);
        Check((styles & expected) == expected && (styles & 0x20) == 0, "Incorrect hit window styles");
        Check(IsWindowVisible(handle) && toy.Bounds == box, "Toy target missing");
        Check(SendMessageW(handle, 0x21, 0, 0) == 3, "Mouse press may activate the target");
        Check(toy.HitTest(center) && Send(handle, Hit, center.X, center.Y) == 1, "Center missed");
        Check(!toy.HitTest(box.Location) && Send(handle, Hit, box.X, box.Y) == -1,
            "Empty corner blocked a click");
        Send(handle, Down, 0, 0);
        Check(!toy.Held && edges.Count == 0, "A transparent pixel grabbed the pointer");
        Send(handle, 0x204, 26, 26); // WM_RBUTTONDOWN
        Send(handle, 0x205, 26, 26);
        Check(!toy.TakePocketReveal() && !toy.Held && GetCapture() == 0 && edges.Count == 0,
            "A toy intercepted a secondary click as a pocket request or grab");

        // Complete two clicks without running a frame or reading physical buttons.
        Send(handle, Down, 26, 26);
        Check(toy.Held && GetCapture() == handle, "Press did not acquire native capture");
        Send(handle, Down, 26, 26);
        Send(handle, Up, 26, 26);
        Send(handle, 0x203, 26, 26); // second press may be WM_LBUTTONDBLCLK
        Send(handle, Up, 26, 26);
        Check(edges.SequenceEqual([(center, true), (center, false), (center, true), (center, false)]),
            "Lost or duplicated a between-frame click");
        Check(!toy.Held && GetCapture() == 0, "Click retained capture");

        Send(handle, Down, 26, 26);
        box.Offset(160, 65);
        toy.Show(box);
        Check(GetWindowRect(handle, out var moved) && moved.Left == box.X && moved.Top == box.Y &&
            !toy.HitTest(center), "Hit area did not follow a moving toy");
        Send(handle, Up, -84, 100);
        Check(edges[^1] == (new Point(box.X - 84, box.Y + 100), false) && !toy.Held,
            "Release outside the target lost signed screen coordinates");

        Send(handle, Down, 26, 26);
        toy.Show(Rectangle.Empty);
        Check(toy.Held && GetCapture() == handle && toy.Bounds.IsEmpty,
            "A popped bubble abandoned the press");
        Send(handle, Up, 22, 15);
        Check(!IsWindowVisible(handle) && GetCapture() == 0 &&
            edges[^1] == (new Point(box.X + 22, box.Y + 15), false), "Bubble release leaked");

        var oval = new Rectangle(box.X - 120, box.Y, 76, 34);
        CheckHeadsetResizes(head, oval.Location);
        head.Show(oval);
        Check(head.HitTest(new Point(oval.X + 2, oval.Y + 17)) &&
            !head.HitTest(new Point(oval.X + 2, oval.Y + 2)), "Head target is not an ellipse");
        Send(head.Handle, Down, 38, 17);
        Send(head.Handle, Move, -8, 5);
        toy.Show(box);
        Send(handle, Down, 13, 13); // transfers capture, sending WM_CAPTURECHANGED
        Check(!head.Held && toy.Held && GetCapture() == handle &&
            edges[^2] == (new Point(oval.X - 8, oval.Y + 5), false), "Capture transfer lost a release");
        toy.Reconcile(center, true);
        Check(toy.Held, "Polling cancelled a live drag");
        toy.Reconcile(center, false);
        int count = edges.Count;
        Send(handle, Up, 13, 13);
        Check(edges.Count == count && edges[^1] == (center, false) && GetCapture() == 0,
            "Polling duplicated or missed an off-window release");

        Send(handle, Down, 26, 26);
        Send(handle, 0x1F, 0, 0); // WM_CANCELMODE
        Check(!toy.Held && GetCapture() == 0, "System cancellation retained capture");
        Send(handle, Down, 26, 26);
        toy.Hide();
        Check(!toy.Held && !IsWindowVisible(handle) && GetCapture() == 0, "Hidden target retained capture");
        Send(head.Handle, Down, 38, 17);
        nint headHandle = head.Handle;
        head.Dispose();
        Check(GetCapture() == 0 && !IsWindow(headHandle), "Disposed head left a live handle or capture");
        Check(GetActiveWindow() == active && GetFocus() == focus, "Target changed focus");
    }

    static void CheckHeadsetResizes(PlayTarget head, Point origin)
    {
        // Check the pixels Windows actually receives, including rows where
        // the DIB pitch exceeds the current head width.
        var dc = (nint)typeof(Overlay).GetField("dc", System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Instance)!.GetValue(head)!;
        const int bitmap = 7;
        nint surface = 0;
        var mask = new HeadsetMask();
        for (int i = 0; i < 128; i++)
        {
            var bounds = new Rectangle(origin.X, origin.Y, 79 - (i / 2) % 32, 57 - (i / 2) % 21);
            var halves = mask.Resize(2, 1);
            halves[0] = i % 2 == 0;
            halves[1] = !halves[0];
            head.Show(Rectangle.Empty, new(bounds, mask, i));
            if (i == 0) surface = GetCurrentObject(dc, bitmap);
            Check(surface != 0 && GetCurrentObject(dc, bitmap) == surface, "Headset replaced a reusable DIB");
            Check(GetWindowRect(head.Handle, out var rect) && rect.Right == bounds.Right &&
                rect.Bottom == bounds.Bottom, "Headset window retained its old size");
            int y = bounds.Height - 1;
            Check(GetPixel(dc, 0, y) == (halves[0] ? 0x010101 : 0) &&
                GetPixel(dc, bounds.Width - 1, y) == (halves[1] ? 0x010101 : 0),
                "Headset pixels shifted or survived a mask revision");
        }
    }

    private static nint Send(nint hwnd, int message, int x, int y) =>
        SendMessageW(hwnd, message, 0, unchecked((ushort)x | (y << 16)));

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("gdi32.dll")]
    private static extern nint GetCurrentObject(nint dc, int type);
    [DllImport("gdi32.dll")]
    private static extern int GetPixel(nint dc, int x, int y);
    [DllImport("user32.dll")]
    private static extern nint SendMessageW(nint hwnd, int message, nint wParam, nint lParam);
    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint hwnd, out Rect rect);
    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")]
    private static extern bool IsWindow(nint hwnd);
    [DllImport("user32.dll")]
    private static extern nint GetWindowLongPtrW(nint hwnd, int index);
    [DllImport("user32.dll")]
    private static extern nint GetCapture();
    [DllImport("user32.dll")]
    private static extern nint GetActiveWindow();
    [DllImport("user32.dll")]
    private static extern nint GetFocus();
}
