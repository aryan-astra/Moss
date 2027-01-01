using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;
using Moss.Core;

namespace Moss.Windows;

// The renderer lends out its bitmap and contact points until the next
// render. Only the UI thread may present them and release that slot.
internal sealed class CompanionView : IDisposable
{
    readonly record struct Sample(FollowerFrame Frame, Vector2 Cursor, Rectangle Work,
        float Dpi, Preferences Options, double Time, float Inside, WorkFrame Desk, DesktopReaction Reaction);
    readonly record struct Drawing(Pose Pose, int Size, float Detail, float Inside,
        WorkFrame Desk, DesktopReaction Reaction, Preferences Options);

    readonly PetOverlay window = new();
    readonly PetRenderer renderer = new();
    readonly HeadsetMask headset = new();
    int revision;
    Task<Bitmap>? job;
    Bitmap? enlarged;
    Sample latest;
    double submitted = double.NegativeInfinity;
    bool stale, shown, queued, dispatched, submittedFullRate;
    float scale, presentedGrowth = 1, submittedGrowth = 1;
    Drawing previous;
    PointF paw;
    RectangleF bounds, headphones, head;
    Point position;
    public event Action? Presented;
    public LampLight Light { get; set; }
    public PocketPose Pocket { get; set; }
    float Growth => Pocket.Scale > 0 ? Pocket.Scale : 1;
    internal int Revision => revision;
    internal bool Painting => job != null;
    internal bool PresentedFullRate { get; private set; }
    internal bool Painted(Point p, byte threshold = 112) =>
        shown && window.PixelAt(p.X - position.X, p.Y - position.Y) >> 24 > threshold;
    public nint Handle => shown ? window.Handle : 0;
    public Rectangle Headphones => HitBounds(headphones);
    public HeadsetTarget Headset => Headphones.IsEmpty ? default : new(Headphones, headset, revision);
    public Rectangle Head => HitBounds(head);
    public Rectangle Silhouette => ScreenRect(bounds);

    // Snap both edges to the same pixel grid as the finished frame.
    Rectangle HitBounds(RectangleF box) => !shown || box.IsEmpty ? Rectangle.Empty : Rectangle.FromLTRB(
        position.X + (int)MathF.Round(box.Left * scale), position.Y + (int)MathF.Round(box.Top * scale),
        position.X + (int)MathF.Round(box.Right * scale), position.Y + (int)MathF.Round(box.Bottom * scale));

    Rectangle ScreenRect(RectangleF box)
    {
        if (!shown || box.IsEmpty) return Rectangle.Empty;
        return Rectangle.FromLTRB(position.X + (int)MathF.Floor(box.Left * scale),
            position.Y + (int)MathF.Floor(box.Top * scale),
            position.X + (int)MathF.Ceiling(box.Right * scale),
            position.Y + (int)MathF.Ceiling(box.Bottom * scale));
    }

    public void Invalidate()
    {
        stale = Painting;
        queued = false;
        submitted = double.NegativeInfinity;
    }

    public void Hide()
    {
        window.Hide();
        shown = false;
        Invalidate();
    }

    public void Update(FollowerFrame next, Vector2 cursor, Rectangle work, float dpi,
        Preferences options, double now, float inside = 0, WorkFrame desk = default,
        DesktopReaction reaction = default)
    {
        if (Pocket.Lift != 0)
            next = next with { Origin = next.Origin - new Vector2(0, dpi * Pocket.Lift) };
        latest = new(next, cursor, work, dpi, options, now, inside, desk, reaction);
        if (job != null)
        {
            // A slow render may span several input ticks. Keep just the
            // newest sample and never rewind to an older pointer position.
            queued = true;
            if (!dispatched && job.IsCompleted) Complete(job);
            else Move();
            return;
        }

        // Normally the new pose and its origin move together. Dragging
        // stays pinned even while the next paw is being drawn.
        if (!TryRender() || next.Contact > 0) Move();
    }

    void Move()
    {
        if (!shown) return;
        var point = Place(latest.Frame, latest.Cursor, latest.Work, scale, paw, bounds);
        bool moved = point != position;
        position = point;
        window.Relight(position, Light, Head, Silhouette, moved);
    }

    internal static double RenderPeriod(Pose pose, bool reduced, bool propsChanged, ReactionKind reaction)
    {
        if (propsChanged) return 0;
        if (pose.Speed > 5 || MathF.Abs(pose.Turn) > .05f || pose.TravelWeight > .02f) return 0;
        double period = pose.Action switch
        {
            Act.Sleep => .18,
            Act.Lie or Act.Sit when pose.Progress > .4f => .08,
            Act.Idle => .066,
            _ => 0
        };
        if (period == 0) return 0;
        if (reduced) return .16;
        if (pose.Listening || reaction != ReactionKind.None) return Math.Min(period, .026);
        return period;
    }

    bool TryRender()
    {
        var (next, _, work, dpi, options, now, inside, desk, reaction) = latest;
        var pose = next.Pose;
        // Animate movement on every input tick, including short ticks
        // around the nominal 15 ms cadence. Throttle only settled poses.
        double interval = RenderPeriod(pose, options.ReducedMotion,
            desk != previous.Desk || reaction.Kind != previous.Reaction.Kind || Growth != presentedGrowth ||
            pose.Speech != previous.Pose.Speech, reaction.Kind);
        if (pose.Action == previous.Pose.Action && now < submitted + interval) return false;

        float worldScale = options.Size * .01f * dpi;
        float roomScale = Math.Min(worldScale, Math.Min(work.Width / 288f, work.Height / 264f));
        float requestedScale = (worldScale + inside * (.92f * roomScale - worldScale)) * Growth;
        int size = (int)MathF.Round(requestedScale * 220);
        // Small frames resolve at double precision in Canvas3D. Avoid
        // a second resampling pass over whiskers and the rims of goggles.
        float detail = Math.Min(requestedScale, 1.62f);
        if (pose.StrideDistance > 0 && !options.ReducedMotion && inside == 0)
        {
            float units = size / 220f * 2.36f;
            pose = pose with { Floor = next.Origin / units };
        }
        // A file picker or media panel can freeze even a running pose.
        // Reuse its pixels while Move still adjusts placement and lighting.
        // Compare after projecting the feet so a moving stride is never lost.
        var drawing = new Drawing(pose, size, detail, inside, desk, reaction, options);
        if (pose.Time == previous.Pose.Time && double.IsFinite(submitted) && drawing == previous) return false;
        previous = drawing;
        submittedFullRate = interval == 0;
        submittedGrowth = Growth;
        submitted = now;
        Submit(options, pose, detail, inside, desk, reaction, size);
        return true;
    }

    // Keep task and callback allocations off the common idle path where
    // the existing bitmap still matches the requested frame.
    void Submit(Preferences options, Pose pose, float detail, float inside,
        WorkFrame desk, DesktopReaction reaction, int size)
    {
        var render = Task.Run(() => Fit(renderer.Render(options, pose, detail, inside, desk, reaction), size));
        job = render;
        // Capture the running WinForms context. Hosts without a message
        // pump still collect the result on their next Update.
        dispatched = Application.MessageLoop && SynchronizationContext.Current is WindowsFormsSynchronizationContext;
        if (dispatched) render.GetAwaiter().OnCompleted(() => Complete(render));
    }

    void Complete(Task<Bitmap> render)
    {
        // A completion already posted before Dispose must do nothing.
        if (job != render) return;
        var frame = render.GetAwaiter().GetResult();
        job = null;
        if (!stale)
        {
            scale = frame.Width / 220f;
            presentedGrowth = submittedGrowth;
            // A queued pose may already be submitted by the time Presented fires.
            PresentedFullRate = submittedFullRate;
            paw = renderer.Contact;
            bounds = renderer.Bounds;
            head = renderer.HeadBounds;
            headphones = renderer.Headphones;
            headset.CopyFrom(renderer.Headset);
            position = Place(latest.Frame, latest.Cursor, latest.Work, scale, paw, bounds);
            shown = true;
            window.ShowPet(frame, position, Light, Head, Silhouette);
            revision++;
        }
        bool presented = !stale;
        stale = false;
        if (queued)
        {
            queued = false;
            TryRender();
        }
        if (presented) Presented?.Invoke();
    }

    Bitmap Fit(Bitmap frame, int size)
    {
        if (frame.Width == size) return frame;
        if (enlarged?.Width != size)
        {
            enlarged?.Dispose();
            enlarged = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
        }
        using var g = Graphics.FromImage(enlarged);
        g.CompositingMode = CompositingMode.SourceCopy;
        g.InterpolationMode = frame.Width > size ? InterpolationMode.HighQualityBilinear : InterpolationMode.Bilinear;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(frame, 0, 0, size, size);
        return enlarged;
    }

    internal static Point Place(FollowerFrame frame, Vector2 pointer, Rectangle work,
        float scale, PointF paw, RectangleF bounds)
    {
        Vector2 start = frame.Origin - new Vector2(110, 145) * scale;
        var pose = frame.Pose;
        if (!pose.ReducedMotion && pose.Action is Act.Left or Act.Right or Act.Both or Act.Drag)
        {
            // The user's cursor gap can exceed the length of an arm. Finish
            // the reach with one short step, independent of the drag lock.
            // Studio demonstrations have no aim and stay in place.
            Vector2 aim = new Vector2(pose.AimX, pose.AimY) * 2.36f;
            float distance = aim.Length();
            if (distance > 1 && distance < 162)
            {
                float u = pose.Progress;
                // Start loading the hind legs before the elbow unfolds.
                // Separating those peaks avoids a lurch at full extension.
                float weight = pose.Action == Act.Drag ? Ease(u) :
                    Ease((u - .035f) / .389f) * Ease((.995f - u) / .45f);
                weight *= Ease((162 - distance) / 52);
                // The follower already shifts the shoulders five units.
                var delta = new Vector2(110 - paw.X, 105 - paw.Y) + aim * Math.Max(0, 1 - 5 / distance);
                // A grounded paw can be below the chest even when reaching
                // up-screen. Let the body close the pointer gap as well as
                // the projected wrist offset. The reach envelope above
                // still fades to zero for distant, unrelated clicks.
                float step = Math.Min(1, (distance + 66) / Math.Max(1, delta.Length()));
                start += delta * (scale * weight * step * frame.StepScale);
            }
        }
        // Clamp visible anatomy, not the transparent margin. At a physical
        // edge give the grabbed item priority over keeping the whole pet in view.
        float left = work.Left - (bounds.Left - 4) * scale;
        float top = work.Top - (bounds.Top - 4) * scale;
        float right = work.Right - (bounds.Right + 4) * scale;
        float bottom = work.Bottom - (bounds.Bottom + 4) * scale;
        start.X = Math.Clamp(start.X, left, Math.Max(left, right));
        start.Y = Math.Clamp(start.Y, top, Math.Max(top, bottom));
        Vector2 anchored = pointer - new Vector2(paw.X, paw.Y) * scale;
        Vector2 pos = Vector2.Lerp(start, anchored, frame.Contact);
        return new((int)MathF.Round(pos.X), (int)MathF.Round(pos.Y));

        static float Ease(float value)
        {
            float t = Math.Clamp(value, 0, 1);
            return t * t * (3 - 2 * t);
        }
    }

    public void Dispose()
    {
        var pending = job;
        job = null;
        shown = false;
        window.Dispose();
        pending?.GetAwaiter().GetResult();
        renderer.Dispose();
        enlarged?.Dispose();
    }
}
