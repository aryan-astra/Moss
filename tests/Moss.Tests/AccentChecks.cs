using Moss.Core;
using Moss.Windows;
using System.Drawing.Drawing2D;

internal static class AccentChecks
{
    public static void Run()
    {
        using var sheet = new Bitmap(220, 220);
        var settings = new Preferences { Effects = true };
        PointF head = new(110, 108);
        RectangleF face = new(75, 78, 70, 60);
        RectangleF body = new(70, 60, 80, 88);

        Point[] Marks(Pose pose, PointF paw)
        {
            using (var g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Accents.Draw(g, settings, pose, head, paw, body, face);
            }
            var pixels = PortraitChecks.Copy(sheet);
            return Enumerable.Range(0, pixels.Length).Where(i => pixels[i] != 0)
                .Select(i => new Point(i % sheet.Width, i / sheet.Width)).ToArray();
        }

        // In a rear or side view, the projected paw can be opposite the
        // direction implied by the heading. Check both sides of the face.
        foreach (int side in new[] { -1, 1 })
        foreach (var action in new[] { Act.Wave, side < 0 ? Act.Left : Act.Right })
        {
            float angle = action == Act.Wave ? MathF.PI : -side * MathF.PI / 2;
            var pose = new Pose(action, Heading: angle, Direction: side, Progress: .4f);
            var paw = new PointF(head.X + side * 37, head.Y);
            var marks = Marks(pose, paw);
            if (marks.Length == 0 || marks.Any(m => side * (m.X - head.X) <= face.Width / 2) ||
                marks.Min(m => side * (m.X - paw.X)) > 20)
                throw new Exception($"{action} marks crossed the face or lost the paw on side {side}");
            if (Marks(pose, head).Length != 0)
                throw new Exception($"{action} marks appeared over a hidden paw");
        }

        var profile = new Pose(Act.Wave, Heading: MathF.PI / 2, Direction: 1, Progress: .4f);
        if (Marks(profile, new(130, 108)).Length != 0 || Marks(profile, new(130, 66)).Length == 0)
            throw new Exception("A profile wave failed to follow the paw over the head");

        var sleep = Marks(new(Act.Sleep, Time: MathF.PI / 4), head);
        if (sleep.Length == 0 || sleep.Any(m => m.Y >= body.Top))
            throw new Exception("Sleeping letters touched the top of the silhouette");

        foreach (bool anime in new[] { false, true })
        {
            settings = settings with { Anime = anime, Outline = true };
            foreach (float crown in new[] { 24.5f, 33, 41, 58, 74 })
            {
                body = RectangleF.FromLTRB(70, crown, 150, 148);
                var call = Marks(new(Act.Speak, Progress: .46f), head);
                if (call.Length < 350 || call.Any(m => m.Y < 1 || m.Y >= crown - 4))
                    throw new Exception($"A callout hit the frame or covered the ears at {crown}");
            }
            // Bounds exclude the outer sticker rim. Include it in the clearance
            // check throughout the beat, including the notes' widest swing.
            body = RectangleF.FromLTRB(48, 60, 170, 148);
            for (int i = 0; i < 24; i++)
            {
                var marks = Marks(new(Act.Dance, Time: i / 12f, Progress: i / 24f), head);
                if (marks.Length == 0 || marks.Any(m => m.X > body.Left - 5 && m.X < body.Right + 5))
                    throw new Exception("Music notes touched a dancing paw");
            }
        }
    }
}
