using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;
using Moss.Core;

namespace Moss.Windows;

// Windows retains the last DIB. Position it at input rate while a single
// background job paints the next pose. Never enqueue a backlog of frames.
internal sealed class CompanionView : IDisposable
{
    readonly Overlay window = new();
    readonly PetRenderer renderer = new();
    readonly HeadsetMask headset = new();
    int revision;
    Task<Bitmap>? job;
    Bitmap? enlarged;
    double due;
    bool stale, shown;
    float scale, requestedScale;
    Act previous;
    PointF paw;
    RectangleF bounds, headphones, head;
    Point position;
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
        stale = job != null;
        due = 0;
    }

    public void Hide()
    {
        window.Hide();
        shown = false;
        Invalidate();
    }

    public void Update(FollowerFrame next, Vector2 cursor, Rectangle work, float dpi,
        Preferences options, double now, float inside = 0)
    {
        Bitmap? fresh = null;
        if (job is { IsCompleted: true })
        {
            var frame = job.GetAwaiter().GetResult();
            job = null;
            if (!stale)
            {
                int size = (int)MathF.Round(requestedScale * 220);
                scale = size / 220f;
                paw = renderer.Contact;
                bounds = renderer.Bounds;
                head = renderer.HeadBounds;
                headphones = renderer.Headphones;
                headset.CopyFrom(renderer.Headset);
                revision++;
                fresh = Fit(frame, size);
            }
            stale = false;
        }
        if (shown || fresh != null)
        {
            var point = Place(next, cursor, work, scale, paw, bounds);
            if (fresh != null)
            {
                window.Show(fresh, point, 255);
                shown = true;
            }
            else if (point != position) window.Move(point);
            position = point;
        }
        var act = next.Pose.Action;
        if (job != null || (now < due && act == previous)) return;
        float worldScale = options.Size * .01f * dpi;
        float roomScale = Math.Min(worldScale, Math.Min(work.Width / 288f, work.Height / 264f));
        requestedScale = worldScale + inside * (.92f * roomScale - worldScale);
        // Small frames resolve at double precision in Canvas3D. Avoid
        // a second resampling pass over whiskers and the rims of goggles.
        float detail = Math.Min(requestedScale, 1.62f);
        var pose = next.Pose;
        if (pose.StrideDistance > 0 && !options.ReducedMotion && inside == 0)
        {
            float units = MathF.Round(requestedScale * 220) / 220f * 2.36f;
            pose = pose with { Floor = next.Origin / units };
        }
        job = Task.Run(() => renderer.Render(options, pose, detail, inside));
        previous = act;
        due = now + (act switch
        {
            _ when next.Pose.Listening && !options.ReducedMotion => .026,
            Act.Sleep => .16,
            Act.Lie or Act.Sit when next.Pose.Progress > .4f => .066,
            Act.Idle when MathF.Abs(next.Pose.Turn) < .05f => .05,
            _ => .014
        });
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
                float weight = pose.Action == Act.Drag ? Ease(u) :
                    Ease((u - .08f) / .31f) * Ease((.96f - u) / .42f);
                weight *= Ease((162 - distance) / 52);
                // The follower already shifts the shoulders five units.
                var delta = new Vector2(110 - paw.X, 105 - paw.Y) + aim * Math.Max(0, 1 - 5 / distance);
                float step = Math.Min(1, 66 / Math.Max(1, delta.Length()));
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
        window.Dispose();
        job?.GetAwaiter().GetResult();
        renderer.Dispose();
        enlarged?.Dispose();
    }
}
