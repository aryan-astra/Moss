using System.Drawing.Imaging;
using Moss.Windows;

internal static class PocketBadgeChecks
{
    const int Size = 48;

    public static void Run()
    {
        using var badge = new PocketBadge();
        foreach (float scale in new[] { 1f, 1.25f, 2f })
        {
            // Paint past the window bounds so clipping cannot hide an escaping sheet or spark.
            const int pad = 4;
            int size = (int)(Size * scale);
            int width = size + 2 * pad;
            using var frame = new Bitmap(width, width, PixelFormat.Format32bppPArgb);
            using var g = Graphics.FromImage(frame);
            g.TranslateTransform(pad, pad);
            g.ScaleTransform(scale, scale);
            var interior = new Rectangle(pad + 1, pad + 1, size - 2, size - 2);

            int[] Paint(int count, PocketPose pose, bool reduced = false)
            {
                g.Clear(Color.Transparent);
                badge.Draw(g, count, pose, reduced);
                int[] pixels = PortraitChecks.Copy(frame);
                int solid = 0;
                for (int i = 0; i < pixels.Length; i++)
                {
                    int alpha = pixels[i] >>> 24;
                    if (alpha == 0) continue;
                    int x = i % width, y = i / width;
                    if (!interior.Contains(x, y))
                        throw new Exception($"Pocket badge lost its margin at {x - pad},{y - pad} for {count} files at {scale}x, {pose}");
                    if (alpha >= 240) solid++;
                }
                if (solid < 100 * scale * scale)
                    throw new Exception($"Pocket badge missing for {count} files at {scale}x, {pose}");
                return pixels;
            }

            var motion = new PocketMotion();
            var rest = motion.Step(0, false);
            var empty = Paint(0, rest);
            var single = Paint(1, rest);
            var pair = Paint(2, rest);
            if (empty.SequenceEqual(single) || single.SequenceEqual(pair) || pair.SequenceEqual(Paint(3, rest)))
                throw new Exception("Pocket paper or count did not change with the selection");
            var full = Paint(100, rest);
            if (full.SequenceEqual(Paint(99, rest)) || !full.SequenceEqual(Paint(int.MaxValue, rest)) ||
                !pair.SequenceEqual(Paint(2, rest)))
                throw new Exception("Pocket count did not cap at 99+ or retained stale digits");

            void CheckAnimation(string action)
            {
                var previous = Paint(100, motion.Step(0, false));
                int changes = 0;
                // Both gestures finish within 750 ms and preserve the pocket contents.
                for (int i = 0; i < 15; i++)
                {
                    var current = Paint(100, motion.Step(.05f, false));
                    if (!previous.SequenceEqual(current)) changes++;
                    previous = current;
                }
                if (changes < 3) throw new Exception($"Pocket {action} skipped intermediate frames");
                if (!full.SequenceEqual(previous)) throw new Exception($"Pocket {action} did not settle");
            }

            motion.Hover(true);
            var hover = motion.Step(.18f, false);
            if (empty.SequenceEqual(Paint(0, hover)) || full.SequenceEqual(Paint(100, hover)))
                throw new Exception("Pocket ignored drag hover");
            motion.Catch();
            CheckAnimation("catch");
            motion.Send();
            CheckAnimation("send");

            motion.Catch();
            if (!full.SequenceEqual(Paint(100, motion.Step(.165f, true), true)))
                throw new Exception("Pocket catch animated with reduced motion");
            motion.Send();
            if (!full.SequenceEqual(Paint(100, motion.Step(.09f, true), true)))
                throw new Exception("Pocket send animated with reduced motion");
            motion.Hover(true);
            if (empty.SequenceEqual(Paint(0, motion.Step(.18f, true), true)))
                throw new Exception("Reduced motion hid the pocket drop target");
        }
    }

    public static void Export(string folder)
    {
        Run();
        Directory.CreateDirectory(folder);
        var motion = new PocketMotion();
        var rest = motion.Step(0, false);
        motion.Hover(true);
        var hover = motion.Step(.18f, false);
        motion.Catch();
        var caught = motion.Step(.04f, false);
        var sparkle = motion.Step(.42f, false);
        motion.Send();
        var send = motion.Step(.25f, false);
        (int Count, PocketPose Pose)[] frames =
        [
            (0, rest), (0, hover), (1, caught), (1, sparkle), (1, rest),
            (1, send), (2, rest), (99, rest), (100, rest)
        ];
        using var badge = new PocketBadge();
        using var board = new Bitmap(frames.Length * Size * 3, Size * 8);
        using var g = Graphics.FromImage(board);
        int y = 0;
        foreach (int scale in new[] { 1, 3 })
        foreach (var color in new[] { Color.FromArgb(245, 246, 238), Color.FromArgb(27, 33, 42) })
        {
            using var bg = new SolidBrush(color);
            g.FillRectangle(bg, 0, y, board.Width, Size * scale);
            var state = g.Save();
            g.TranslateTransform((board.Width - frames.Length * Size * scale) / 2, y);
            g.ScaleTransform(scale, scale);
            foreach (var (count, pose) in frames)
            {
                badge.Draw(g, count, pose, false);
                g.TranslateTransform(Size, 0);
            }
            g.Restore(state);
            y += Size * scale;
        }
        board.Save(Path.Combine(folder, "pocket-badge.png"), ImageFormat.Png);
    }
}
