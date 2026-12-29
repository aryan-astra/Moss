using System.Numerics;
using Moss.Core;
using Moss.Windows;
using static PortraitChecks;

internal static class SculptedChecks
{
    public static void Run()
    {
        using var art = new PetRenderer();
        CheckLooks(art);
        foreach (var companion in Roster.Companions)
        foreach (bool anime in new[] { false, true })
        {
            string pet = companion.Id;
            var options = companion.Select(new Preferences { Sculpted = true, Anime = anime, Outline = false, Effects = false });
            var pose = new Pose(Heading: .5f);
            var plain = Copy(art.Render(options, pose, .56f));
            var anchors = (art.Head, art.HeadBounds, art.Contact);
            foreach (var outfit in new[] { Outfit.Tee, Outfit.Sweater, Outfit.Scarf, Outfit.None })
            {
                var dressed = options with { Outfit = outfit, Mittens = outfit == Outfit.None };
                var pine = Copy(art.Render(dressed, pose, .56f));
                var berry = Copy(art.Render(dressed with { Thread = ThreadColor.Berry }, pose, .56f));
                if (art.LiveFrame || plain.AsSpan().SequenceEqual(pine) || berry.AsSpan().SequenceEqual(pine) ||
                    anchors != (art.Head, art.HeadBounds, art.Contact))
                    throw new Exception($"Sculpted wardrobe missing or shifted {pet} in {outfit}, anime={anime}");
            }
            if (!plain.AsSpan().SequenceEqual(Copy(art.Render(options, pose, .56f))))
                throw new Exception($"Sculpted wardrobe persisted on {pet}");
            if (!anime) CheckPickup(art, options);
            foreach (var action in new[] { Act.Left, Act.Right, Act.Both, Act.Drag })
            foreach (var direction in new[] { Vector2.UnitX, -Vector2.UnitX, -Vector2.UnitY })
                CheckAim(art, options, action, direction);
        }
    }

    static void CheckLooks(PetRenderer art)
    {
        var missing = new List<string>();
        foreach (bool anime in new[] { false, true })
        foreach (var companion in Roster.Companions)
        {
            var options = companion.Select(new Preferences { Sculpted = true, Anime = anime, Outline = false });
            var pose = new Pose(Heading: .38f, Time: .51f);
            var original = Copy(art.Render(options, pose, .78f));
            Check("coat", options with { CoatColor = "#4c629d" });
            Check("eyes", options with { EyeColor = "#619acf" });
            Check("ears", options with { EarColor = "#2184bc" });
            Check("eye size", options with { EyeSize = 1.2f });
            Check("ear size", options with { EarSize = 1.2f });
            if (!original.AsSpan().SequenceEqual(Copy(art.Render(options, pose, .78f))))
                missing.Add($"{companion.Id} leaked a customized look");
            void Check(string channel, Preferences changed)
            {
                var painted = Copy(art.Render(changed, pose, .78f));
                if (art.LiveFrame || original.AsSpan().SequenceEqual(painted))
                    missing.Add($"{companion.Id} {channel} (anime={anime})");
            }
        }
        if (missing.Count != 0) throw new Exception("Missing 3D controls for " + string.Join(", ", missing));
    }

    static void CheckPickup(PetRenderer art, Preferences options)
    {
        var rig = new Skeleton();
        foreach (int side in new[] { -1, 1 })
        foreach (var aim in new[] { new Vector2(0, -30), new Vector2(23, 2), Vector2.Zero })
        {
            int first = side < 0 ? 0 : 1;
            var strike = new Pose(first == 0 ? Act.Left : Act.Right, Time: .35f, Progress: .55f,
                Heading: .52f, Speed: 90, Phase: .75f, AimX: aim.X, AimY: aim.Y);
            rig.Solve(options.Pet, strike, options.Breed);
            var leading = rig.Feet[first];
            var resting = rig.Feet[1 - first];
            foreach (var action in new[] { Act.Drag, Act.Both })
            {
                var pose = strike with { Action = action, SupportPaw = side };
                rig.Solve(options.Pet, pose, options.Breed);
                if (rig.Feet[first] != leading || rig.Feet[1 - first] != resting)
                    throw new Exception($"Sculpted {options.Pet} snapped into {action} from {strike.Action}");
                var prior = resting;
                for (int i = 1; i <= 32; i++)
                {
                    var step = pose with { SupportPaw = side * (1 - i / 32f) };
                    rig.Solve(options.Pet, step, options.Breed);
                    var hand = rig.Feet[1 - first];
                    if (Vector3.Distance(prior, hand) > 12)
                        throw new Exception($"Sculpted {options.Pet} skipped the joining hand at frame {i}");
                    prior = hand;
                    if (i is not (8 or 26 or 32) || aim != new Vector2(0, -30)) continue;
                    art.Render(options, step, .56f);
                    var tip = Canvas3D.Project(rig.Feet[first]);
                    var middle = Canvas3D.Project((rig.Feet[first] + hand) * .5f);
                    if (i == 8 && art.Contact != tip || i == 32 && art.Contact != middle ||
                        i == 26 && (art.Contact == tip || art.Contact == middle))
                        throw new Exception($"Sculpted {options.Pet} lost the {action} contact during pickup");
                }
            }
        }
    }

    static void CheckAim(PetRenderer art, Preferences options, Act action, Vector2 direction)
    {
        const float scale = .56f;
        var body = new Vector2(-940, 525);
        var pointer = body + direction * (56 * scale + 26);
        var aim = (pointer - body) / (2.36f * scale);
        var pose = new Pose(action, Progress: action == Act.Drag ? 1 : .43f, AimX: aim.X, AimY: aim.Y);
        var image = art.Render(options, pose, scale);
        var contact = new Vector2(art.Contact.X, art.Contact.Y);
        var frame = new FollowerFrame(body + scale * (5 * direction + 40 * Vector2.UnitY), pose, 0);
        var position = CompanionView.Place(frame, pointer, new(-1920, 0, 1920, 1080), scale, art.Contact, art.Bounds);
        float error = Vector2.Distance(new Vector2(position.X, position.Y) + contact * scale, pointer);
        // A cat takes a low step to reach a high pointer. Its wrist should
        // stay in front of the chest on the floor, not extend over its ears.
        bool grounded = options.Pet is Species.Cat or Species.BlackCat;
        if (error > 5 || (!grounded && Vector2.Dot(contact - new Vector2(110, 105), direction) < 26)
            || (grounded && contact.Y < art.Head.Y - 2))
            throw new Exception($"Sculpted {options.Pet} missed {action} toward {direction} by {error:F1}px at {contact}");
        // Permit a small gap between two closed hands, but never a marker
        // floating in the air away from the painted limb.
        var point = Point.Round(new PointF(contact.X * scale, contact.Y * scale));
        for (int y = point.Y - 2; y <= point.Y + 2; y++)
        for (int x = point.X - 2; x <= point.X + 2; x++)
            if (image.GetPixel(x, y).A >= 192) return;
        throw new Exception($"Unpainted {action} contact for Sculpted {options.Pet}");
    }
}
