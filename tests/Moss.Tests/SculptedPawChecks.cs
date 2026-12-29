using Moss.Core;
using Moss.Windows;

internal static class SculptedPawChecks
{
    const int Scale = 2;

    public static void Run()
    {
        using var art = new PetRenderer();
        foreach (var pet in new[] { Species.Cat, Species.BlackCat, Species.Dog, Species.Bean })
        foreach (bool anime in new[] { false, true })
        {
            // A cool recolor isolates the warm pads from the coat. Measure
            // at the actual click anchor, including when the pet turns away.
            var options = new Preferences
            {
                Pet = pet, Sculpted = true, Anime = anime, CoatColor = "#287486",
                Effects = false, Outline = false
            };
            var wave = Choreography.Preview(options, Act.Wave, .84f, 0);
            var front = Wave(options, wave);
            var anchor = art.Contact;
            var covered = Wave(options with { Mittens = true }, wave);
            if (art.Contact != anchor || covered != 0)
                throw new Exception($"Mittens shifted or exposed the waving paw of {pet} (anime={anime})");
            var back = Wave(options, wave with { Heading = MathF.PI });
            if (front < 30 || back != 0)
                throw new Exception($"Waving paw pads on {pet} (anime={anime}): front {front}, back {back}");

            if (pet == Species.Bean) continue;
            // In the three-quarter Studio hold the inner paw used to
            // disappear between an ear and the headphone band.
            var hold = Choreography.Preview(options, Act.Drag, .87f, 34 * MathF.PI / 180) with
            {
                AimX = 14, AimY = -42, Progress = 1, Speed = 0, Turn = 0, Listening = true
            };
            var rig = new Skeleton();
            rig.Solve(pet, hold);
            var frame = art.Render(options, hold, Scale);
            // A crouching cat cups the target with its pads turned in.
            // Changing only the mittens must still show at both contacts.
            if (pet is Species.Cat or Species.BlackCat)
            {
                using var bare = (Bitmap)frame.Clone();
                var dressed = art.Render(options with { Mittens = true }, hold, Scale);
                for (int i = 0; i < 2; i++)
                {
                    var point = Canvas3D.Project(rig.Feet[i]);
                    int cx = (int)(Scale * point.X), cy = (int)(Scale * point.Y);
                    int visible = 0;
                    for (int y = cy - 6; y <= cy + 6; y++)
                    for (int x = cx - 6; x <= cx + 6; x++)
                    {
                        var color = bare.GetPixel(x, y);
                        if (color.A > 200 && color != dressed.GetPixel(x, y)) visible++;
                    }
                    if (visible < 80)
                        throw new Exception($"Hidden grip on paw {i} of {pet} (anime={anime})");
                }
                continue;
            }
            for (int i = 0; i < 2; i++)
                if (Pads(frame, Canvas3D.Project(rig.Feet[i])) < 16)
                    throw new Exception($"Headphones hid paw {i} on {pet} (anime={anime})");
        }

        int Wave(Preferences options, Pose pose)
        {
            var frame = art.Render(options, pose, Scale);
            return Pads(frame, art.Contact);
        }

        static int Pads(Bitmap frame, PointF anchor)
        {
            int cx = (int)(Scale * anchor.X), cy = (int)(Scale * anchor.Y);
            int count = 0;
            for (int y = cy - 14; y <= cy + 14; y++)
            for (int x = cx - 14; x <= cx + 14; x++)
            {
                var c = frame.GetPixel(x, y);
                if (c.A > 200 && c.R > 155 && c.R > c.G + 52 && c.R > c.B + 40) count++;
            }
            return count;
        }
    }
}
