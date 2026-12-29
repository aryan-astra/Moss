using Moss.Core;
using Moss.Windows;
using static PortraitChecks;

internal static class AnimeChecks
{
    public static void Run()
    {
        using var art = new PetRenderer();
        var residents = new List<int[]>();
        foreach (var pet in Enum.GetValues<Species>())
        {
            var original = new Preferences { Sculpted = true, Softness = 0, Pet = pet, Outline = false, Effects = false };
            var anime = original with { Anime = true };
            var front = new Pose();
            var before = Copy(art.Render(original, front, .56f));
            var portrait = Copy(art.Render(anime, front, .56f));
            // Compare opaque pixels so a change to the sticker or a few
            // antialiased edges alone cannot pass as a new drawing style.
            int changed = 0;
            for (int i = 0; i < portrait.Length; i++)
                if (portrait[i] >>> 24 == 255 && portrait[i] != before[i]) changed++;
            if (changed <= before.Count(p => p >>> 24 == 255) / 4 ||
                residents.Any(p => p.AsSpan().SequenceEqual(portrait)))
                throw new Exception($"Indistinct anime portrait for {pet}");
            residents.Add(portrait);
            if (portrait.AsSpan().SequenceEqual(Copy(art.Render(anime, new Pose(Blink: 1), .56f))))
                throw new Exception($"Anime eyes did not blink for {pet}");

            var coats = new List<int[]> { portrait };
            foreach (var coat in Enum.GetValues<Coat>())
            {
                if (coat == Coat.Natural) continue;
                var swatch = Copy(art.Render(anime with { Coat = coat }, front, .56f));
                bool same = coats.Any(p => p.AsSpan().SequenceEqual(swatch));
                if (same != (pet == Species.Finch))
                    throw new Exception($"Unexpected anime coat for {pet} in {coat}");
                coats.Add(swatch);
            }
            if (pet == Species.Finch)
            {
                var rear = Copy(art.Render(anime, new Pose(Heading: MathF.PI), .56f));
                if (!Yellow(portrait, .65f) || !Yellow(rear, .85f))
                    throw new Exception("Anime canary lost its yellow plumage");
            }

            foreach (var act in new[] { Act.Left, Act.Right, Act.Drag, Act.Sleep, Act.Dizzy, Act.Roll })
            {
                var pose = Choreography.Preview(act, .43f * Choreography.Duration(act), -.75f);
                art.Render(original, pose, .56f);
                var anchors = (art.Head, art.Contact);
                var originalBounds = art.HeadBounds;
                CheckCranium();
                art.Render(anime with { Outline = true, Effects = true }, pose, .56f);
                CheckCranium();
                // SoftCatFace and CatFace have different skull radii, but the
                // projected center and the reaching paw must stay registered.
                if (anchors != (art.Head, art.Contact) ||
                    (pet is Species.Cat or Species.BlackCat ? art.HeadBounds.Width <= originalBounds.Width
                        : originalBounds != art.HeadBounds))
                    throw new Exception($"Anime head or paw shifted for {pet} during {act}");

                void CheckCranium()
                {
                    var skull = art.HeadBounds;
                    if (skull.IsEmpty || !RectangleF.Inflate(art.Bounds, 2, 2).Contains(skull) ||
                        !skull.Contains(art.Head))
                        throw new Exception($"Misaligned head target for {pet} during {act}");
                }
            }

            CheckHeadset(art, anime);
            if (!before.AsSpan().SequenceEqual(Copy(art.Render(original, front, .56f))) ||
                art.Headset != null || !art.Headphones.IsEmpty ||
                !portrait.AsSpan().SequenceEqual(Copy(art.Render(anime, front, .56f))))
                throw new Exception($"Stale frame after switching anime mode for {pet}");
        }

        var run = Choreography.Preview(Act.Run, .7f, MathF.PI / 2);
        foreach (bool reduced in new[] { false, true })
        {
            var anime = new Preferences { Sculpted = true, Anime = true, ReducedMotion = reduced };
            var plain = Copy(art.Render(anime with { Effects = false }, run, .56f));
            var streaks = Copy(art.Render(anime, run, .56f));
            if (plain.AsSpan().SequenceEqual(streaks) != reduced)
                throw new Exception($"Anime speed lines ignored motion settings (reduced={reduced})");
        }

        // Above the supersampling cutoff, with the sticker and effects off,
        // only ground shadows have partial alpha. At the apex, leave a
        // clear gap under the tucked feet and a faint cast on the floor.
        foreach (var pet in Enum.GetValues<Species>())
        {
            var anime = new Preferences { Sculpted = true, Softness = 0, Pet = pet, Anime = true, Effects = false, Outline = false };
            var ground = Copy(art.Render(anime, new Pose(), 1.5f));
            var frame = art.Render(anime, new Pose(Act.Jump, Progress: .58f, Lift: 1), 1.5f);
            var jump = Copy(frame);
            int floor = (int)((147 + Choreography.JumpHeight) * 1.5f);
            int first = (int)MathF.Ceiling(art.Bounds.Bottom * 1.5f);
            if (!ground.Any(Shadow) || !jump.Any(p => p >>> 24 == 255) ||
                jump.Take((first + 5) * frame.Width).Any(Shadow) ||
                jump.Skip(first * frame.Width).Any(p => p >>> 24 > 10) ||
                !jump.Skip(floor * frame.Width).Take(frame.Width).Any(p => p >>> 24 > 4))
                throw new Exception($"Anime floor shadow missing, too dark or airborne for {pet}");
        }
    }

    static bool Shadow(int pixel) => (pixel >>> 24) is > 0 and < 255;

    static bool Yellow(int[] frame, float fraction) =>
        frame.Count(Gold) > fraction * frame.Count(p => p >>> 24 == 255);

    internal static void CheckHeadset(PetRenderer art, Preferences anime)
    {
        art.Render(anime, new Pose(Listening: true), .56f);
        var target = Rectangle.Round(art.Headphones);
        var face = Point.Round(art.Head);
        if (art.Headset is not { } mask || !target.Contains(face) || mask.HitTest(target, face))
            throw new Exception($"Headphones blocked patting {anime.Pet}");
        for (int y = target.Top; y < target.Bottom; y++)
            for (int x = target.Left; x < target.Right; x++)
                if (mask.HitTest(target, new(x, y))) return;
        throw new Exception($"Unreachable headphones for {anime.Pet}");
    }
}
