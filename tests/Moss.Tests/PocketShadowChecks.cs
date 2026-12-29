using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Moss.Windows;

internal static class PocketShadowChecks
{
    public static void Run()
    {
        // Use a nonactivating stand-in outside the virtual desktop. Showing
        // the real interactive form would take focus from the user's app.
        var screen = SystemInformation.VirtualScreen;
        Point origin = new(screen.Left - 1300, screen.Top - 1100);
        using var panel = new Overlay();
        using var tile = new Bitmap(1, 1);
        tile.SetPixel(0, 0, Color.White);
        panel.Show(tile, origin, 255);
        nint active = GetActiveWindow();
        using var shadow = new PocketShadow();
        const int transparent = 0x20, layered = 0x80000, noActivate = 0x08000000;
        const int styles = transparent | layered | noActivate;
        if ((GetWindowLongPtrW(shadow.Handle, -20) & styles) != styles ||
            SendMessageW(shadow.Handle, 0x84, 0, 0) != -1)
            throw new Exception("The pocket shadow can intercept input");

        foreach (float dpi in new[] { 1f, 1.25f, 2f, 1f })
        {
            int Px(int n) => (int)MathF.Round(n * dpi);
            var bounds = new Rectangle(origin, new Size(Px(292), Px(116)));
            CheckFrame(bounds.Size, dpi);
            Place(87);
            bounds.Y -= Px(6);
            Place(255);
            bounds.Height = Px(312);
            Place(255);
            shadow.Hide();
            if (IsWindowVisible(shadow.Handle)) throw new Exception("Dismissed pocket left its shadow behind");

            void Place(byte opacity)
            {
                shadow.ShowBehind(panel.Handle, bounds, dpi, opacity);
                int pad = PocketShadow.Margin(dpi);
                if (!IsWindowVisible(shadow.Handle) || GetActiveWindow() != active ||
                    GetWindow(shadow.Handle, 3) != panel.Handle || !GetWindowRect(shadow.Handle, out var box) ||
                    Rectangle.FromLTRB(box.Left, box.Top, box.Right, box.Bottom) != Rectangle.Inflate(bounds, pad, pad))
                    throw new Exception($"Pocket shadow lost its position behind the panel at {dpi}x");
            }
        }
    }

    private static void CheckFrame(Size size, float dpi)
    {
        int pad = PocketShadow.Margin(dpi);
        int w = size.Width + 2 * pad, h = size.Height + 2 * pad;
        using var frame = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        PocketShadow.Paint(frame, dpi);
        int Alpha(int x, int y) => frame.GetPixel(x, y).A;
        int bottom = h - pad;
        int top = Alpha(w / 2, pad - 1), side = Alpha(pad - 1, h / 2), contact = Alpha(w / 2, bottom);
        if (Alpha(w / 2, h / 2) != 0 || Alpha(w / 2, h - 1) != 0 || Alpha(0, h / 2) != 0 ||
            top <= 0 || top >= side || side >= contact || contact > 60 || Alpha(pad, bottom) >= contact ||
            Alpha(w / 2, bottom + (int)(10 * dpi)) == 0)
            throw new Exception($"Pocket shadow does not softly follow the rounded paper at {dpi}x");
        for (int y = bottom + 1; y < h; y++)
            if (Alpha(w / 2, y) > Alpha(w / 2, y - 1))
                throw new Exception("Pocket shadow darkened away from the paper");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern nint GetActiveWindow();
    [DllImport("user32.dll")] private static extern nint GetWindowLongPtrW(nint window, int index);
    [DllImport("user32.dll")] private static extern nint GetWindow(nint window, uint direction);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint window, out Rect rect);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] private static extern nint SendMessageW(nint window, int message, nint wp, nint lp);
}
