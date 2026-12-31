using System.Runtime.InteropServices;

namespace Moss.Windows;

// Keep the four painted circles separate. A single enclosing rectangle
// would intercept clicks on the desktop between drifting bubbles.
internal readonly record struct ToyAreas(Rectangle First, Rectangle Second = default,
    Rectangle Third = default, Rectangle Fourth = default)
{
    public const int Capacity = 4;
    public Rectangle this[int index] => index switch
    {
        0 => First, 1 => Second, 2 => Third, 3 => Fourth,
        _ => throw new ArgumentOutOfRangeException(nameof(index))
    };

    public bool IsEmpty => First.IsEmpty && Second.IsEmpty && Third.IsEmpty && Fourth.IsEmpty;

    public int HitIndex(Point point)
    {
        for (int i = 0; i < Capacity; ++i)
            if (Inside(this[i], point)) return i;
        return -1;
    }

    public static bool Inside(Rectangle box, Point p)
    {
        if (!box.Contains(p)) return false;
        float u = (2f * (p.X - box.X) + 1 - box.Width) / box.Width;
        float v = (2f * (p.Y - box.Y) + 1 - box.Height) / box.Height;
        return u * u + v * v <= 1;
    }

    public bool Intersects(Rectangle bounds) => bounds.IntersectsWith(First) || bounds.IntersectsWith(Second)
        || bounds.IntersectsWith(Third) || bounds.IntersectsWith(Fourth);
}

// One transparent hit surface per toy or head. Hook only this HWND so a
// press elsewhere on the desktop can never turn into a grab on the way past.
internal sealed class PlayTarget : Overlay
{
    private const int WmNcHitTest = 0x84, WmCancelMode = 0x1F, WmCaptureChanged = 0x215;
    private const int WmMouseMove = 0x200, WmLeftDown = 0x201, WmLeftUp = 0x202, WmDoubleClick = 0x203;
    private const int WmRightDown = 0x204, WmRightUp = 0x205, WmRightDoubleClick = 0x206;
    private const int WmContextMenu = 0x7B, MkRightButton = 0x0002;
    private readonly Action<Point, bool> onButton;
    private readonly Action? cancel;
    private readonly bool horizontalGrip;
    private Rectangle shown;
    private Shape shape;
    private bool retiring;
    private Point last;
    private Rectangle tapBox;
    private long tapUntil;
    private bool tapped, bodyPress, pendingUp, rightHeld, pendingRightUp;

    public bool Held { get; private set; }
    public bool HoldingPocket => Held && bodyPress;
    public int PocketReveals { get; private set; }
    public Rectangle Bounds => retiring ? Rectangle.Empty : shown;

    public PlayTarget(Action<Point, bool> onButton, Action? cancel = null, bool horizontalGrip = false)
        : base(interactive: true)
    {
        this.onButton = onButton;
        this.cancel = cancel;
        this.horizontalGrip = horizontalGrip;
    }

    // One surface covers both the cheek and the visible earcups. Punch
    // through it where a toy overlaps, independent of window z-order.
    readonly record struct Shape(Rectangle Area, HeadsetTarget Headset, ToyAreas Exclude, CottageLip Lip,
        bool Grip, PocketHit Pocket) : IHitMask
    {
        // The view moves in place. Snapshot its origin separately from the
        // pocket bounds, which also include the badge and drop entry.
        readonly Rectangle body = Pocket.View?.Silhouette ?? default;

        public CompanionView? BodyOnly(Rectangle bounds) => body == bounds && !Grip && Headset.Mask == null &&
            Exclude.IsEmpty && Lip == default && !Pocket.Receiving && !Pocket.Enabled && Pocket.Badge.IsEmpty
            ? Pocket.View : null;

        public bool CanMoveFrom(in Shape previous, int dx, int dy)
        {
            if (!Exclude.IsEmpty || !previous.Exclude.IsEmpty || Lip != default || previous.Lip != default)
                return false;
            if (Headset.Bounds.IsEmpty && previous.Headset.Bounds.IsEmpty && Pocket.View == null && previous.Pocket.View == null)
                return true;

            // An unchanged frame can follow the pointer between renders.
            // A badge clamped to the screen edge may move independently.
            return Headset.Mask == previous.Headset.Mask && Headset.Revision == previous.Headset.Revision &&
                Pocket.Receiving == previous.Pocket.Receiving &&
                Pocket.View == previous.Pocket.View && Pocket.Revision == previous.Pocket.Revision &&
                Follows(Area, previous.Area) && Follows(Headset.Bounds, previous.Headset.Bounds) &&
                Follows(body, previous.body) && Follows(Pocket.Badge, previous.Pocket.Badge) &&
                Follows(Pocket.Entry, previous.Pocket.Entry);

            bool Follows(Rectangle current, Rectangle old)
            {
                if (!old.IsEmpty) old.Offset(dx, dy);
                return current == old;
            }
        }

        public bool Contains(Point p)
        {
            bool hit = Grip ? Area.Contains(p) : Pocket.View == null ? ToyAreas.Inside(Area, p) :
                Pocket.Contains(p) || body.Contains(p) && Pocket.CanReveal(p);
            return (hit || Headset.Contains(p)) && (Exclude.IsEmpty || Exclude.HitIndex(p) < 0) && !Lip.Contains(p);
        }
    }

    // Without accessories or occluders, the entire scan is inside the
    // silhouette. Test the presented alpha directly for each pixel.
    readonly record struct BodyMask(CompanionView View) : IHitMask
    {
        public bool Contains(Point p) => View.Painted(p, PocketHit.RevealThreshold);
    }

    public void Show(Rectangle ellipse, HeadsetTarget headset = default, ToyAreas exclude = default,
        CottageLip lip = default, PocketHit pocket = default)
    {
        ObjectDisposedException.ThrowIf(Handle == 0, this);
        Rectangle bounds = headset.Bounds.IsEmpty ? ellipse :
            ellipse.IsEmpty ? headset.Bounds : Rectangle.Union(ellipse, headset.Bounds);
        if (pocket.Enabled)
            bounds = bounds.IsEmpty ? pocket.Bounds : Rectangle.Union(bounds, pocket.Bounds);
        if (pocket.View is { } view && !pocket.Receiving)
            bounds = bounds.IsEmpty ? view.Silhouette : Rectangle.Union(bounds, view.Silhouette);
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            // A bubble can pop inside the down callback. Retire its hit area,
            // but keep the original HWND until Windows delivers the matching up.
            if (!Held) Hide();
            else if (!retiring)
            {
                retiring = true;
                // Zero the layered window too, so other processes can hit
                // the old spot even before we receive the matching release.
                ShowMask(new Rectangle(shown.Location, new Size(1, 1)), default(Shape));
            }
            return;
        }

        // A retired target has a transparent one-pixel DIB. Restore the
        // full mask even if a new toy appears at the previous coordinates.
        if (retiring) shown = Rectangle.Empty;
        retiring = false;
        var next = new Shape(ellipse, headset, exclude.Intersects(bounds) ? exclude : default, lip, horizontalGrip, pocket);
        if (bounds == shown && next == shape) return;
        if (bounds.Size == shown.Size && next.CanMoveFrom(shape, bounds.X - shown.X, bounds.Y - shown.Y))
        {
            if (bounds.Location != shown.Location) Move(bounds.Location);
        }
        else if (next.BodyOnly(bounds) is { } body) ShowMask(bounds, new BodyMask(body), shown);
        else ShowMask(bounds, next, shown);
        shape = next;
        shown = bounds;
    }

    public bool HitTest(Point screen) => !retiring && shown.Contains(screen) && shape.Contains(screen);

    public bool TakePocketTap()
    {
        bool result = tapped;
        tapped = false;
        return result;
    }

    public bool TakePocketReveal()
    {
        bool result = PocketReveals > 0;
        PocketReveals = 0;
        return result;
    }

    // A background window's capture can be limited outside its visible area.
    // Reconcile missed releases with the host's existing physical button poll.
    public void Reconcile(Point screen, bool leftDown, bool rightDown = false)
    {
        if (rightHeld)
        {
            if (!rightDown && pendingRightUp) ReleaseRight();
            else pendingRightUp = !rightDown;
        }
        if (!Held) return;
        last = screen;
        if (!tapBox.Contains(screen)) tapUntil = 0;
        // An input tick can beat WM_LBUTTONUP. Allow one message-pump
        // turn for the real up before treating the press as lost capture.
        if (!leftDown && tapUntil != 0 && !pendingUp)
        {
            pendingUp = true;
            return;
        }
        if (!leftDown) Release(screen);
    }

    private void ReleaseRight()
    {
        if (!rightHeld) return;
        rightHeld = pendingRightUp = false;
        if (GetCapture() == Handle) ReleaseCapture();
    }

    private void Release(Point screen, bool cancelled = false)
    {
        if (!Held) return;
        Held = false; // ReleaseCapture can synchronously deliver WM_CAPTURECHANGED.
        tapUntil = 0;
        bodyPress = pendingUp = false;
        if (GetCapture() == Handle) ReleaseCapture();
        if (retiring) Hide();
        if (cancelled && cancel != null) cancel();
        else onButton(screen, false);
    }

    public override void Hide()
    {
        retiring = false;
        tapped = false;
        PocketReveals = 0;
        shown = Rectangle.Empty;
        ReleaseRight();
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
            case 0x0020 when horizontalGrip: // WM_SETCURSOR
                Cursor.Current = Cursors.SizeWE;
                message.Result = 1;
                return;
            // Decide on native down, before the pointer can leave the pet.
            // Use the button, Shift and Ctrl flags from this event. Polling
            // the keyboard separately can reject an earlier clean click.
            case WmRightDown or WmRightDoubleClick when !Held && !rightHeld && message.WParam is 0 or MkRightButton &&
                shape.Pocket is { View: not null, Receiving: false } && HitTest(point):
                // Keep the matching up on this window even if the pet changes
                // pose or the pointer heads for the envelope before release.
                rightHeld = true;
                SetCapture(Handle);
                PocketReveals = Math.Min(2, PocketReveals + 1);
                return;
            case WmRightUp when rightHeld || shape.Pocket.View != null:
                ReleaseRight();
                return; // Don't ask DefWindowProc to open a context menu.
            case WmContextMenu when shape.Pocket.View != null:
                return;
            case WmLeftDown or WmDoubleClick:
                if (!Held && !rightHeld && HitTest(point))
                {
                    last = point;
                    Held = true;
                    if (!shape.Pocket.Receiving && ToyAreas.Inside(shape.Pocket.Badge, point) && !shape.Headset.Contains(point))
                    {
                        bodyPress = true;
                        var slop = SystemInformation.DragSize;
                        tapBox = new Rectangle(point, new Size(1, 1));
                        tapBox.Inflate(Math.Max(slop.Width, shape.Pocket.Badge.Width / 4),
                            Math.Max(slop.Height, shape.Pocket.Badge.Height / 4));
                        tapUntil = Environment.TickCount64 + Math.Max(1100, SystemInformation.DoubleClickTime);
                    }
                    SetCapture(Handle);
                    onButton(point, true);
                }
                return;
            case WmMouseMove when Held:
                last = point;
                if (!tapBox.Contains(point)) tapUntil = 0;
                return;
            case WmLeftUp:
                // A rub may finish right where it started. Only a native up
                // inside the original tap area can open the pocket.
                if (Held && !retiring && tapUntil > 0 && Environment.TickCount64 <= tapUntil && tapBox.Contains(point))
                    tapped = true;
                Release(point);
                return;
            case WmCaptureChanged when !rightHeld && !Held:
                // ReleaseCapture also notifies us synchronously on a normal
                // up. That must not erase a quick click before the next tick.
                return;
            case WmCaptureChanged or WmCancelMode:
                PocketReveals = 0;
                ReleaseRight();
                Release(last, cancelled: true);
                return;
        }
        base.WndProc(ref message);
    }

    [DllImport("user32.dll")]
    private static extern nint SetCapture(nint window);
    [DllImport("user32.dll")]
    private static extern nint GetCapture();
    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();
}
