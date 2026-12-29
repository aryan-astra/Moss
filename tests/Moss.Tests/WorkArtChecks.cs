using Moss.Core;
using Moss.Windows;

internal static class WorkArtChecks
{
    public static void Run()
    {
        CheckMapping();
        var caps = from left in new[] { true, false }
                   from cap in Enumerable.Range(1, WorkKey.Space)
                   select new WorkKey(left, cap);
        if (caps.Select(k => WorkArt.CapCenter(k.Left ? -1 : 1, k.Cap)).Distinct().Count() != 50)
            throw new Exception("Overlapping keys on the split keyboard");
        using var renderer = new PetRenderer();
        var sit = new Pose(Act.Sit, Progress: 1, Seated: 1, Time: .5f, Listening: true);
        foreach (var companion in Roster.Companions)
        foreach (bool sculpted in new[] { false, true })
        {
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
            if (caps.Select(k => Draw(k.Left ? new(1, 1, LeftCap: k.Cap) :
                    new(1, 0, 1, RightCap: k.Cap))).Distinct().Count() != 50)
                throw new Exception($"Two keycaps shared a pose at {scale}");
            if (Draw(new(1), true) != Draw(new(.5f, 1, 1, 1, 1, 1), true))
                throw new Exception("Reduced motion did not freeze the keyboard");
            // Seek both sides of the instant the cover turns edge-on.
            for (int i = -4; i <= 4; i++) Draw(new(.52f + i * .002f));
            if (Draw(new(1)) != idle) throw new Exception("Work drawing retained a previous pose");
        }
    }

    static void CheckSpacebar(float lastRow)
    {
        var left = WorkArt.CapCenter(-1, WorkKey.Space);
        var right = WorkArt.CapCenter(1, WorkKey.Space);
        if (left.Y <= lastRow || right.Y != left.Y || left.X >= right.X)
            throw new Exception("Space belongs below the letter rows");

        // Both paws can reach the same continuous bar across the open hinge.
        using var desk = new WorkArt();
        foreach (bool live in new[] { false, true })
        foreach (int scale in new[] { 1, 3 })
        {
            using var frame = new Bitmap(220 * scale, 220 * scale);
            desk.Draw(frame, new(), new(Act.Sit), new(1), live);
            for (int x = (int)(left.X * scale); x <= right.X * scale; x++)
            {
                var c = frame.GetPixel(x, (int)(left.Y * scale));
                if (c.R < 200 || c.G < 125 || c.B >= c.G)
                    throw new Exception("A gap divides the open spacebar");
            }
            // A new letter may release one paw before the other. A single
            // contact must still move the far end of the shared key.
            Color At(PointF p) => frame.GetPixel((int)(p.X * scale), (int)(p.Y * scale));
            var idle = (Left: At(left), Right: At(right));
            desk.Draw(frame, new(), new(Act.Sit), new(1, 1, LeftCap: WorkKey.Space), live);
            if (At(right) == idle.Right) throw new Exception("Left paw only pressed half the spacebar");
            desk.Draw(frame, new(), new(Act.Sit), new(1, 0, 1, RightCap: WorkKey.Space), live);
            if (At(left) == idle.Left) throw new Exception("Right paw only pressed half the spacebar");
        }
    }

    static void CheckMapping()
    {
        // Read the rows as laid out on a physical keyboard. The cap indices
        // start on the inner edge of each leaf, including B on the left.
        string[] rows = ["1234567890", "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM"];
        int[] scans = [0x02, 0x10, 0x1e, 0x2c];
        var previous = PointF.Empty;
        for (int row = 0; row < rows.Length; row++)
        for (int col = 0; col < rows[row].Length; col++)
        {
            var code = (Keys)rows[row][col];
            int cap = 6 * row + (col < 5 ? 5 - col : col - 4);
            Expect(code, 0, col < 5, cap);
            // Deliberately vary the virtual key to simulate another layout.
            Expect(Keys.Shift | Keys.A, scans[row] + col, col < 5, cap);
            var point = WorkArt.CapCenter(col < 5 ? -1 : 1, cap);
            if (col == 0 ? point.Y <= previous.Y : point.X <= previous.X || point.Y != previous.Y)
                throw new Exception($"Keyboard row reversed or misplaced at {code}");
            previous = point;
        }
        CheckSpacebar(previous.Y);
        Expect(Keys.Space, 0x39, true, 25);
        Expect(Keys.Back, 0x0e, false, 6);
        Expect(Keys.OemOpenBrackets, 0x1a, false, 12);
        Expect(Keys.CapsLock, 0x3a, true, 18);
        Expect(Keys.OemSemicolon, 0x27, false, 17);
        Expect(Keys.Enter, 0x1c, false, 18);
        Expect(Keys.Oemcomma, 0x33, false, 21);
        Expect(Keys.OemPeriod, 0x34, false, 22);
        Expect(Keys.OemQuestion, 0x35, false, 23);
        Expect(Keys.ShiftKey, 0x2a, true, 24);
        Expect(Keys.ShiftKey, 0x36, false, 24);
        foreach (var command in new[] { Keys.Tab, Keys.Shift | Keys.Tab, Keys.Alt | Keys.A,
            Keys.Control | Keys.X, Keys.F5, Keys.Escape, Keys.NumPad2 })
            if (WorkKey.TryMap(command, 0, out _))
                throw new Exception("The typing demo intercepted a command");
        if (WorkKey.TryMap(Keys.Control | Keys.X, 0x2d << 16, out _) ||
            WorkKey.TryMap(Keys.Divide, 0x135 << 16, out _) ||
            WorkKey.TryMap(Keys.Enter, 0x11c << 16, out _))
            throw new Exception("The typing demo mistook a shortcut or extended key for a letter");

        static void Expect(Keys code, int scan, bool left, int cap)
        {
            if (!WorkKey.TryMap(code, scan << 16, out var key) || key != new WorkKey(left, cap))
                throw new Exception($"Incorrect position for {code} / {scan:x}");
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
