using Moss.Core;
using Moss.Windows;

internal static class WorkArtChecks
{
    public static void Run()
    {
        // Only the focused Studio demo has a keyboard of its own. Each
        // QWERTY letter must point to a distinct cap on the correct leaf.
        var caps = new HashSet<(bool, int)>();
        foreach (var ch in "QWERTYUIOPASDFGHJKLZXCVBNM ")
        {
            var key = ch == ' ' ? Keys.Space : (Keys)ch;
            if (!PetScene.TryCap(key, out bool left, out int cap) || !caps.Add((left, cap)) || cap is < 1 or > 15 ||
                left != "QWERTASDFGZXCV ".Contains(ch))
                throw new Exception("Incorrect key position in the focused meadow");
        }
        foreach (var command in new[] { Keys.Tab, Keys.Alt | Keys.A, Keys.Control | Keys.X, Keys.F5, Keys.Escape })
            if (PetScene.TryCap(command, out _, out _))
                throw new Exception("The typing demo intercepted a command");
        using var renderer = new PetRenderer();
        var sit = new Pose(Act.Sit, Progress: 1, Seated: 1, Time: .5f, Listening: true);
        foreach (var companion in Roster.Companions)
        foreach (bool sculpted in new[] { false, true })
        {
            if (sculpted && companion.Guest) continue;
            foreach (bool anime in new[] { false, true })
            {
                var options = companion.Select(new()
                {
                    Sculpted = sculpted, Anime = anime, Mittens = anime,
                    Effects = false, Outline = !anime, Thread = ThreadColor.Berry
                });
                const float scale = .36f;
                var clean = renderer.Render(options, sit, scale);
                int cleanHash = Hash(clean);
                var anchors = (renderer.HeadBounds, renderer.Contact, renderer.Headphones);
                var work = renderer.Render(options, sit, scale, workFrame: new(1, 1));
                if (Hash(work) == cleanHash || anchors != (renderer.HeadBounds, renderer.Contact, renderer.Headphones))
                    throw new Exception($"Work pose missing or shifted an interaction target on {companion.Id}");
                float s = work.Width / 220f;
                foreach (var p in new Point[] { new(80, 150), new(132, 150), new(154, 150) })
                    if (!renderer.Bounds.Contains(p) || work.GetPixel((int)(p.X * s), (int)(p.Y * s)).A < 200)
                        throw new Exception($"Keyboard or mouse clipped on {companion.Id}");
                if (Hash(renderer.Render(options, sit, scale)) != cleanHash)
                    throw new Exception($"Closing the keyboard left old pixels on {companion.Id}");
            }
        }

        foreach (float scale in new[] { .36f, .56f, 1.2f, 1.21f, 1.62f })
        {
            var prefs = new Preferences { Effects = false };
            int Draw(WorkFrame work, bool reduced = false) => Hash(renderer.Render(
                prefs with { ReducedMotion = reduced }, sit, scale, workFrame: work));

            int idle = Draw(new(1));
            var area = renderer.Bounds;
            int left = Draw(new(1, 1)), right = Draw(new(1, 0, 1));
            int grip = Draw(new(1, Mouse: 1)), click = Draw(new(1, Mouse: 1, Click: 1));
            if (new HashSet<int> { idle, left, right, grip, click }.Count != 5 || area != renderer.Bounds)
                throw new Exception($"Missing tap, click or steady placement at {scale}");
            if (caps.Select(k => Draw(k.Item1 ? new(1, 1, LeftCap: k.Item2) :
                    new(1, 0, 1, RightCap: k.Item2))).Distinct().Count() != caps.Count)
                throw new Exception($"Two keycaps shared a pose at {scale}");
            if (Draw(new(1), true) != Draw(new(.5f, 1, 1, 1, 1, 1), true))
                throw new Exception("Reduced motion did not freeze the keyboard");
            // Seek both sides of the instant the cover turns edge-on.
            for (int i = -4; i <= 4; i++) Draw(new(.52f + i * .002f));
            if (Draw(new(1)) != idle) throw new Exception("Work drawing retained a previous pose");
        }
    }

    static int Hash(Bitmap frame)
    {
        int hash = 0;
        int firstRow = frame.Height * 100 / 220, lastRow = frame.Height * 170 / 220;
        for (int y = firstRow; y < lastRow; y++)
            for (int x = frame.Width * 66 / 220; x < frame.Width * 172 / 220; x++)
                hash = unchecked(hash * 31 + frame.GetPixel(x, y).ToArgb());
        return hash;
    }
}
