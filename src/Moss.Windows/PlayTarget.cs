using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Moss.Windows;

// One transparent hit surface per toy or head. Hook only this HWND so a
// press elsewhere on the desktop can never turn into a grab on the way past.
internal sealed class PlayTarget : Overlay
{
    private const int WmNcHitTest = 0x84, WmCancelMode = 0x1F, WmCaptureChanged = 0x215;
    private const int WmMouseMove = 0x200, WmLeftDown = 0x201, WmLeftUp = 0x202, WmDoubleClick = 0x203;
    private readonly Action<Point, bool> onButton;
    private readonly Action? cancel;
    private Bitmap? mask;
    private Rectangle shown;
    private Shape shape;
    private bool retiring;
    private Point last;

    public bool Held { get; private set; }
    public Rectangle Bounds => retiring ? Rectangle.Empty : shown;

    public PlayTarget(Action<Point, bool> onButton, Action? cancel = null) : base(interactive: true)
    {
        this.onButton = onButton;
        this.cancel = cancel;
    }

    // One surface covers both the cheek and the visible earcups. Punch
    // through it where a toy overlaps, independent of window z-order.
    readonly record struct Shape(Rectangle Ellipse, HeadsetTarget Headset, Rectangle Exclude, CottageLip Lip)
    {
        public bool Plain => Headset.Bounds.IsEmpty && Exclude.IsEmpty && Lip == default;
        public bool Contains(Point p) =>
            (Inside(Ellipse, p) || Headset.Contains(p)) && !Inside(Exclude, p) && !Lip.Contains(p);

        static bool Inside(Rectangle box, Point p)
        {
            if (!box.Contains(p)) return false;
            float u = (2f * (p.X - box.X) + 1 - box.Width) / box.Width;
            float v = (2f * (p.Y - box.Y) + 1 - box.Height) / box.Height;
            return u * u + v * v <= 1;
        }
    }

    public void Show(Rectangle ellipse, HeadsetTarget headset = default, Rectangle exclude = default,
        CottageLip lip = default)
    {
        ObjectDisposedException.ThrowIf(Handle == 0, this);
        Rectangle bounds = headset.Bounds.IsEmpty ? ellipse :
            ellipse.IsEmpty ? headset.Bounds : Rectangle.Union(ellipse, headset.Bounds);
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            // A bubble can pop inside the down callback. Retire its hit area,
            // but keep the original HWND until Windows delivers the matching up.
            if (Held) retiring = true;
            else Hide();
            return;
        }

        retiring = false;
        var next = new Shape(ellipse, headset, bounds.IntersectsWith(exclude) ? exclude : Rectangle.Empty, lip);
        if (bounds == shown && next == shape) return;
        if (bounds.Size == shown.Size && next.Plain && shape.Plain) Move(bounds.Location);
        else
        {
            if (mask?.Size != bounds.Size)
            {
                mask?.Dispose();
                mask = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppPArgb);
            }
            PaintMask(mask, bounds, next);
            base.Show(mask, bounds.Location, 255);
        }
        shape = next;
        shown = bounds;
    }

    public bool HitTest(Point screen) => !retiring && shown.Contains(screen) && shape.Contains(screen);

    private static unsafe void PaintMask(Bitmap image, Rectangle bounds, Shape shape)
    {
        // Layered windows pass zero-alpha pixels through to other processes.
        // Match the exact same pixel centers as HitTest, with no antialias halo.
        var size = bounds.Size;
        var data = image.LockBits(new Rectangle(Point.Empty, size), ImageLockMode.WriteOnly, image.PixelFormat);
        try
        {
            for (int y = 0; y < size.Height; y++)
            {
                var row = (int*)((byte*)data.Scan0 + y * data.Stride);
                for (int x = 0; x < size.Width; x++)
                    row[x] = shape.Contains(new(bounds.Left + x, bounds.Top + y)) ? 0x01010101 : 0;
            }
        }
        finally { image.UnlockBits(data); }
    }

    // A background window's capture can be limited outside its visible area.
    // Reconcile missed releases with the host's existing physical button poll.
    public void Reconcile(Point screen, bool leftDown)
    {
        if (!Held) return;
        last = screen;
        if (!leftDown) Release(screen);
    }

    private void Release(Point screen, bool cancelled = false)
    {
        if (!Held) return;
        Held = false; // ReleaseCapture can synchronously deliver WM_CAPTURECHANGED.
        if (GetCapture() == Handle) ReleaseCapture();
        if (retiring) Hide();
        if (cancelled && cancel != null) cancel();
        else onButton(screen, false);
    }

    public override void Hide()
    {
        retiring = false;
        shown = Rectangle.Empty;
        Release(last, cancelled: true);
        base.Hide();
    }

    protected override void WndProc(ref Message message)
    {
        // Both packed coordinates are signed, including on left/top monitors.
        int packed = unchecked((int)message.LParam);
        Point point = new((short)packed, (short)(packed >> 16));
        if (message.Msg == WmNcHitTest)
        {
            message.Result = HitTest(point) ? 1 : -1; // HTCLIENT / HTTRANSPARENT
            return;
        }

        point.Offset(shown.Location);
        switch (message.Msg)
        {
            case WmLeftDown or WmDoubleClick:
                if (!Held && HitTest(point))
                {
                    last = point;
                    Held = true;
                    SetCapture(Handle);
                    onButton(point, true);
                }
                return;
            case WmMouseMove when Held:
                last = point;
                return;
            case WmLeftUp:
                Release(point);
                return;
            case WmCaptureChanged or WmCancelMode:
                Release(last, cancelled: true);
                return;
        }
        base.WndProc(ref message);
    }

    public override void Dispose()
    {
        base.Dispose();
        mask?.Dispose();
        mask = null;
    }

    [DllImport("user32.dll")]
    private static extern nint SetCapture(nint window);
    [DllImport("user32.dll")]
    private static extern nint GetCapture();
    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();
}
