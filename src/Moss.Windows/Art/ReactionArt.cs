using System.Drawing.Drawing2D;
using Moss.Core;
using static System.MathF;

namespace Moss.Windows;

internal enum ReactionKind { None, Waiting, Weary, Relieved, Welcome }

internal readonly record struct DesktopReaction(ReactionKind Kind, float Progress)
{
    public bool Visible(Preferences options, Pose pose) =>
        Kind != ReactionKind.None && Progress is > 0 and < 1 &&
        options.Reactions && !options.ReducedMotion && !pose.ReducedMotion && !pose.Listening &&
        (Kind == ReactionKind.Welcome ? pose.Action == Act.Wake : pose.Action is Act.Idle or Act.Sit);

    // Use the same eye, ear and head controls as the live and sculpted rigs.
    // The display copy can glance away without turning a planted body.
    public Pose Apply(Preferences options, Pose pose)
    {
        if (!Visible(options, pose)) return pose;
        var pet = Personality.For(options);
        float energy = Math.Clamp((pet.Speed - .72f) / .61f, 0, 1);
        float p = Progress;
        float side = pose.AimX < 0 ? -1 : 1;
        float look = 0, ear = 0, lid = 0;
        switch (Kind)
        {
            case ReactionKind.Waiting:
                // Quick foragers check the pointer twice. Sleepier residents
                // take one long look, then let their lids soften.
                look = (.36f + .36f * energy) * Pulse(p, 0, .24f, .85f);
                if (pet.Habit == Act.Sniff) look += .31f * Pulse(p, .58f, .78f, 1);
                ear = (.48f + .47f * energy) * Pulse(p, .05f, .18f, .4f);
                lid = (.63f - .4f * energy) * Pulse(p, .56f, .73f, .96f);
                break;
            case ReactionKind.Weary:
                look = -.32f * Pulse(p, 0, .51f, 1);
                lid = (.77f - .28f * energy) * Pulse(p, .03f, .39f, 1);
                lid = Max(lid, Pulse(p, .4f, .51f, .75f));
                ear = .64f * Pulse(p, .64f, .79f, .95f);
                break;
            case ReactionKind.Relieved:
                look = .22f * Pulse(p, .38f, .7f, 1);
                lid = Pulse(p, 0, .29f, .78f);
                ear = (.45f + .4f * energy) * Pulse(p, .33f, .55f, 1);
                break;
            case ReactionKind.Welcome:
                look = (.31f + .28f * energy) * Pulse(p, .15f, .63f, 1);
                ear = Pulse(p, 0, .33f, .62f) + energy * Pulse(p, .56f, .76f, 1);
                break;
        }
        return pose with
        {
            Gaze = Math.Clamp(pose.Gaze + side * look, -1, 1),
            Twitch = Max(pose.Twitch, ear),
            Blink = Max(pose.Blink, lid)
        };
    }

    static float Pulse(float t, float start, float peak, float end)
    {
        float x = Math.Clamp(Min((t - start) / (peak - start), (end - t) / (end - peak)), 0, 1);
        return x * x * (3 - 2 * x);
    }
}

internal static class ReactionArt
{
    // The expression works with effects disabled. These marks sit outside
    // the measured silhouette and never enlarge an interactive region.
    public static void Draw(Bitmap frame, Preferences options, Pose pose, DesktopReaction reaction,
        PointF head, RectangleF bounds)
    {
        if (!options.Effects || reaction.Kind is not (ReactionKind.Waiting or ReactionKind.Weary) ||
            !reaction.Visible(options, pose) || bounds.IsEmpty) return;
        float p = reaction.Progress;
        float size = Sin(PI / 2 * Math.Clamp(Min(p * 6, (1 - p) * 4), 0, 1));
        if (size < .2f) return;
        using var g = Graphics.FromImage(frame);
        g.ScaleTransform(frame.Width / 220f, frame.Height / 220f);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float top = Math.Clamp(bounds.Top - 12, 16, 198);
        if (reaction.Kind == ReactionKind.Waiting)
        {
            float x = Math.Clamp(head.X, 26, 194);
            for (int i = -1; i <= 1; i++)
            {
                float lift = Max(0, 1 - Abs(5 * (p - .43f) - .9f * i));
                float cx = x + 12 * i, cy = top - 5 * lift * lift;
                Circle(Brushes.FloralWhite, cx, cy, 5.6f);
                Circle(Brushes.DarkSlateGray, cx, cy, 4.2f);
                Circle(lift > .25f ? Brushes.MediumAquamarine : Brushes.FloralWhite, cx, cy, 2.6f);
            }
        }
        else
        {
            // A single bead rolls off the temple opposite the pointer.
            float side = pose.AimX < 0 ? 1 : -1;
            float x = Math.Clamp(head.X + side * 42, 14, 206);
            float y = Math.Clamp(top + 14 + 17 * p, 16, 204);
            Bead(Brushes.FloralWhite, 2.7f);
            Bead(Brushes.DarkSlateGray, 1.4f);
            Bead(Brushes.SkyBlue, 0);
            Circle(Brushes.White, x - 1.4f * size, y - .7f * size, 1.25f);

            void Bead(Brush brush, float rim)
            {
                Circle(brush, x, y, 4.9f + rim);
                Circle(brush, x + side * size, y - 3.6f * size, 3.3f + rim);
                Circle(brush, x + side * 1.8f * size, y - 6.3f * size, 1.9f + rim);
            }
        }

        void Circle(Brush brush, float x, float y, float radius)
        {
            float r = radius * size;
            g.FillEllipse(brush, x - r, y - r, 2 * r, 2 * r);
        }
    }
}
