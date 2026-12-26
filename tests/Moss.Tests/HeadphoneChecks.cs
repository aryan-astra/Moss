using Moss.Core;
using Moss.Windows;
using static System.MathF;

public static class HeadphoneChecks
{
    public static void Run()
    {
        using var renderer = new PetRenderer();
        foreach (var pet in Enum.GetValues<Species>())
        {
            var options = new Preferences { Pet = pet, Effects = false };
            var still = new Pose(Heading: .72f);
            int clean = Fingerprint(renderer.Render(options, still, .56f));
            var paw = renderer.Contact;
            int worn = Fingerprint(renderer.Render(options, still with { Listening = true }, .56f));
            if (clean == worn || paw != renderer.Contact)
                throw new Exception($"Missing headphones or shifted paw for {pet}");
            if (Fingerprint(renderer.Render(options, still, .56f)) != clean || !renderer.Headphones.IsEmpty)
                throw new Exception($"Stale headphones for {pet}");

            for (int i = 0; i < 8; i++)
            {
                var pose = new Pose(Heading: i * Tau / 8, Time: .85f, Listening: true, Beat: .72f);
                CheckTarget(renderer, options, pose, .56f);
            }
            foreach (var act in new[] { Act.Run, Act.Left, Act.Drag, Act.Pounce, Act.Roll, Act.Dance })
            {
                var pose = Choreography.Preview(act, Choreography.Duration(act) * .43f, -1.14f);
                CheckTarget(renderer, options, pose with { Listening = true, Beat = 1 }, .56f);
            }
            CheckTarget(renderer, options, still with { Listening = true }, 1.75f);
        }

        // A fixed side view isolates the illuminated meters from head motion.
        var prefs = new Preferences { Effects = false };
        var profile = new Pose(Act.Wave, Heading: PI / 2, Listening: true);
        int quiet = Fingerprint(renderer.Render(prefs, profile, 1.75f));
        if (Fingerprint(renderer.Render(prefs, profile with { Beat = 1 }, 1.75f)) == quiet)
            throw new Exception("Headphone meters ignored the beat");
        prefs = prefs with { ReducedMotion = true };
        if (Fingerprint(renderer.Render(prefs, profile, 1.75f)) !=
            Fingerprint(renderer.Render(prefs, profile with { Beat = 1 }, 1.75f)))
            throw new Exception("Headphone meters moved with reduced motion enabled");
    }

    static void CheckTarget(PetRenderer renderer, Preferences options, Pose pose, float scale)
    {
        renderer.Render(options, pose, scale);
        var hit = renderer.Headphones;
        var body = RectangleF.Inflate(renderer.Bounds, 2, 2);
        if (!body.Contains(hit) || hit.Width < 8 || hit.Height < 8 ||
            hit.Left < 4 || hit.Top < 4 || hit.Right > 216 || hit.Bottom > 216)
            throw new Exception($"Headphone target for {options.Pet} during {pose.Action} at {scale}x: {hit}");
    }

    static int Fingerprint(Bitmap frame)
    {
        int hash = 0;
        for (int y = 0; y < frame.Height; y += 3)
            for (int x = 0; x < frame.Width; x += 3)
                hash = unchecked(hash * 31 + frame.GetPixel(x, y).ToArgb());
        return hash;
    }
}
