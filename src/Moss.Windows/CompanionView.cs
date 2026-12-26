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
    Task<Bitmap>? job;
    Bitmap? enlarged;
    double due;
    bool stale, shown;
    float scale, requestedScale;
    Act previous;
    PointF paw;
    RectangleF bounds, headphones;
    Point position;
    public nint Handle => shown ? window.Handle : 0;
    public Rectangle Headphones => ScreenRect(headphones);
    public Rectangle Silhouette => ScreenRect(bounds);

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
        Preferences options, double now)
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
                headphones = renderer.Headphones;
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
        requestedScale = options.Size * .01f * dpi;
        // Small frames resolve at double precision in Canvas3D. Avoid
        // a second resampling pass over whiskers and the rims of goggles.
        float detail = Math.Min(requestedScale, 1.62f);
        job = Task.Run(() => renderer.Render(options, next.Pose, detail));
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
    }

    public void Dispose()
    {
        window.Dispose();
        job?.GetAwaiter().GetResult();
        renderer.Dispose();
        enlarged?.Dispose();
    }
}
