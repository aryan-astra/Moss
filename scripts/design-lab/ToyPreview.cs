using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using Moss.Core;
using Moss.Windows;
using static System.MathF;

public static class ToyPreview
{
    public static Bitmap Render(Activity toy, int size, float seconds, bool held, bool popped)
    {
        float t = seconds % 4;
        if (t < 0) t += 4;
        float phase = Tau * t / 4;
        float span = toy switch
        {
            Activity.Yarn => 54,
            Activity.Football => 42,
            Activity.Butterfly => held ? 52 : 66,
            Activity.Bubble => 82,
            _ => throw new ArgumentOutOfRangeException(nameof(toy))
        };

        var image = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(image);
        g.Clear(Color.Transparent);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(size / 2f, size / 2f);
        g.ScaleTransform(size / span, size / span);
        var pose = new ToyPose(toy, t, 0, 1, 0, 0, 0, ReducedMotion: false, Effects: true, Held: held);
        switch (toy)
        {
            case Activity.Yarn:
                Yarn(g, pose, phase);
                break;
            case Activity.Football:
                Football(g, pose, phase);
                break;
            case Activity.Butterfly:
                Butterfly(g, pose, phase);
                break;
            case Activity.Bubble:
                Bubbles(g, pose, phase, popped);
                break;
        }
        return image;
    }

    static void Yarn(Graphics g, ToyPose pose, float phase)
    {
        float roll = (pose.Held ? 1 : 2.4f) * Sin(2 * phase);
        // Keep the desktop strand's sixteen links. The loose curl lags the ball.
        PointF[] tail = [
            new(0, 0), new(-4, 2), new(-8, 4.4f), new(-11.6f, 7), new(-14, 10.8f),
            new(-13, 15.1f), new(-9.5f, 18.1f), new(-5.1f, 19.1f), new(-.6f, 19.2f),
            new(3.8f, 18.5f), new(8.2f, 17.8f), new(12.5f, 16.6f), new(16.3f, 14.3f),
            new(18.6f, 10.4f), new(21.5f, 7), new(25.8f, 7.1f), new(27.5f, 11.2f)
        ];
        for (int i = 1; i < tail.Length; i++)
        {
            float u = i / (tail.Length - 1f);
            float sway = 2 * phase - 2.5f * u;
            tail[i].X += u * (Sin(sway) - roll);
            tail[i].Y += u * u * 1.6f * Cos(sway);
        }
        g.TranslateTransform(roll - 6, -2 + (pose.Held ? Sin(phase) : 0));
        ToyArt.Paint(g, pose with { Rotation = roll / 14, Strand = tail });
    }

    static void Football(Graphics g, ToyPose pose, float phase)
    {
        // A parabolic flight leaves 140 ms for compression and rebound.
        float distance = Abs(pose.Time - Round(pose.Time));
        float height = pose.Held ? 0 : 7.4f * Max(0, 1 - distance * distance / (.43f * .43f));
        float contact = pose.Held ? 0 : Max(0, (distance - .43f) / .07f);
        float squash = Sin(contact * PI / 2);
        g.TranslateTransform(0, pose.Held ? 0 : 2.8f - height);
        ToyArt.Paint(g, pose with
        {
            Rotation = pose.Held ? .12f * Sin(phase) : 2 * phase + .24f * Sin(2 * phase),
            Height = height,
            Impact = new(0, squash * squash)
        });
    }

    static void Butterfly(Graphics g, ToyPose pose, float phase)
    {
        // These two native glide poses are twenty wingbeats apart. Matching
        // the wing angle at the loop boundary also keeps frame seeking smooth.
        float clock = pose.Held ? .35f * Sin(phase) : .785457f + 1.003535f * pose.Time;
        float flight = pose.Held ? 0 : 1;
        g.TranslateTransform(2 * flight * Sin(phase), 5 + 2 * flight * Sin(2 * phase));
        ToyArt.Paint(g, pose with
        {
            Time = clock, Flight = flight, WingOpenness = flight,
            Rotation = .14f * flight * Cos(phase),
            Velocity = new(74 * flight * Cos(phase), 45 * flight * Cos(2 * phase))
        });
    }

    static void Bubbles(Graphics g, ToyPose pose, float phase, bool popped)
    {
        if (popped)
        {
            // Slow the native 480 ms burst to one second for inspection.
            float progress = (pose.Time + .25f) % 1;
            ToyArt.Paint(g, pose with { Celebration = .48f * (1 - progress) });
            return;
        }

        ReadOnlySpan<(float X, float Y, float Scale)> group =
            [(-17, -14, 1), (15, -20, .72f), (12, 12, 1.12f), (-21, 17, .86f)];
        for (int i = 0; i < group.Length; i++)
        {
            var (x, y, scale) = group[i];
            float draft = phase + 2.4f * i;
            var state = g.Save();
            g.TranslateTransform(x + 1.8f * Sin(draft), y + 2.5f * Cos(draft));
            g.ScaleTransform(scale, scale);
            ToyArt.Paint(g, pose with
            {
                Time = .6f * i + .7f * Sin(draft),
                Velocity = new(37 * Cos(draft), -46 / scale)
            });
            g.Restore(state);
        }
    }
}
