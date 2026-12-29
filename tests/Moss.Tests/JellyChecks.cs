using Moss.Core;
using Moss.Windows;
using static PortraitChecks;

internal static class JellyChecks
{
    public static void Run()
    {
        using var art = new PetRenderer();
        foreach (bool anime in new[] { false, true })
        {
            var options = new Preferences
            {
                Pet = Species.Cat, Sculpted = true, Anime = anime,
                Outline = false, Effects = false, Softness = 100
            };
            Coat(art, options);
            Motion(art, options);
        }
    }

    static void Coat(PetRenderer art, Preferences soft)
    {
        // Above the supersampling threshold each covered sample represents
        // one surface. A paw over a belly must be as clear as the belly.
        var pose = new Pose();
        const float scale = 1.5f;
        int[] Render(Preferences options) => Copy(art.Render(options, pose, scale));
        var original = Render(soft with { Softness = 0 });
        var middle = Render(soft with { Softness = 55 });
        var coat = Render(soft);
        int alpha = 0, covered = 0;
        for (int i = 0; i < coat.Length; ++i)
        {
            int pixel = coat[i], a = pixel >>> 24;
            if ((pixel & 255) > a || (pixel >> 8 & 255) > a || (pixel >> 16 & 255) > a)
                throw new Exception("Soft coat has invalid premultiplied color");
            if (original[i] >>> 24 != 255 || a == 255) continue;
            if (alpha == 0) alpha = a;
            if (a < 200 || a != alpha || middle[i] >>> 24 <= a || middle[i] >>> 24 == 255)
                throw new Exception("Coat transmission varied with overlap or ignored softness");
            covered++;
        }
        if (covered < original.Count(c => c >>> 24 == 255) / 2)
            throw new Exception("Softness missed the main coat");

        // Changing pigment identifies the actual eye and garment samples,
        // including the iris painted directly onto the sculpted cat's face.
        CheckOpaque("eyes", coat, Render(soft with { EyeColor = "#16ee91" }));
        var sweater = soft with { Outfit = Outfit.Sweater, Mittens = true };
        CheckOpaque("clothing", Render(sweater), Render(sweater with { Thread = ThreadColor.Berry }));
        var matching = soft with { CoatColor = "#278772", Mittens = true };
        CheckOpaque("matching mittens", Render(matching), Render(matching with { Thread = ThreadColor.Berry }));
        var aviator = soft with { Pet = Species.Aviator };
        CheckOpaque("goggles", Render(aviator), Render(aviator with { EarColor = "#2184bc" }));
        // The frog's eye whites share a pigment with the folded mitten cuff.
        var frog = soft with { Pet = Species.Rabbit, Guest = true, Breed = "frog" };
        var bare = Render(frog);
        var dressed = Render(frog with { Mittens = true });
        int brow = (int)(art.Head.Y * scale) * (int)(220 * scale);
        if (!bare.AsSpan(0, brow).SequenceEqual(dressed.AsSpan(0, brow)))
            throw new Exception("Mittens altered the frog's eyes");
        if (!original.AsSpan().SequenceEqual(Render(soft with { Softness = 0 })))
            throw new Exception("Material persisted after switching back to solid");

        static void CheckOpaque(string part, int[] first, int[] second)
        {
            int changed = 0;
            for (int i = 0; i < first.Length; ++i)
            {
                if (first[i] == second[i]) continue;
                if (first[i] >>> 24 != 255 || second[i] >>> 24 != 255)
                    throw new Exception($"Background visible through {part}");
                changed++;
            }
            if (changed < 10) throw new Exception($"Lost {part} on a soft coat");
        }
    }

    static void Motion(PetRenderer art, Preferences soft)
    {
        float RelativeHeight(Pose pose)
        {
            art.Render(soft with { Softness = 0 }, pose, .56f);
            var solid = art.HeadBounds;
            var contact = art.Contact;
            art.Render(soft, pose, .56f);
            var head = art.HeadBounds;
            if (art.Contact != contact || !RectangleF.Inflate(art.Bounds, 2, 2).Contains(head) ||
                MathF.Abs(head.Left + head.Width / 2 - art.Head.X) > .001f ||
                MathF.Abs(head.Top + head.Height / 2 - art.Head.Y) > .001f)
                throw new Exception($"Soft head or paw target drifted during {pose.Action}");
            return head.Height / solid.Height;
        }

        var landing = new Pose(Act.Land, Progress: .2f, Heading: .56f);
        float impact = RelativeHeight(landing);
        float rebound = RelativeHeight(landing with { Progress = .65f });
        if (impact is < .91f or >= .98f || rebound <= 1 || rebound - 1 >= 1 - impact ||
            RelativeHeight(landing with { Progress = 1 }) != 1 ||
            RelativeHeight(landing with { ReducedMotion = true }) != 1)
            throw new Exception("Landing should compress once, rebound and settle");

        var run = new Pose(Act.Run, Heading: .93f, Phase: 0, Speed: 290);
        float load = RelativeHeight(run);
        if (load >= 1 || RelativeHeight(run with { Phase = MathF.PI / 2 }) <= 1 ||
            RelativeHeight(run with { Speed = 70 }) <= load || RelativeHeight(run with { TravelWeight = 0 }) != 1)
            throw new Exception("Softness lost stride phase, speed or weight");

        foreach (var press in new[] { Act.Left, Act.Right, Act.Both })
        {
            var tap = new Pose(press, Progress: .1f, Heading: .8f, AimX: 22, AimY: -18);
            if (RelativeHeight(tap) is < .96f or >= .995f ||
                RelativeHeight(tap with { Progress = .35f }) <= 1 ||
                RelativeHeight(tap with { Progress = 1 }) != 1 ||
                RelativeHeight(tap with { ReducedMotion = true }) != 1)
                throw new Exception($"Unbalanced soft press during {press}");
        }
        var drag = run with { Action = Act.Drag, Progress = 1 };
        if (RelativeHeight(drag) >= 1 || RelativeHeight(drag with { Speed = 0 }) != 1 ||
            RelativeHeight(drag with { TravelWeight = 0 }) != 1)
            throw new Exception("A motionless grip should stay still");

        var first = Copy(art.Render(soft, landing, .56f));
        art.Render(soft, run with { Listening = true }, 1.5f);
        if (!first.AsSpan().SequenceEqual(Copy(art.Render(soft, landing, .56f))))
            throw new Exception("A previous pose changed the replayed landing");
    }
}
