using System.Numerics;
using Moss.Core;
using Moss.Windows;
using static PortraitChecks;

internal static class SculptedChecks
{
    public static void Run()
    {
        using var art = new PetRenderer();
        foreach (var pet in Enum.GetValues<Species>())
        foreach (bool anime in new[] { false, true })
        {
            var options = new Preferences { Pet = pet, Sculpted = true, Anime = anime, Outline = false, Effects = false };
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
            foreach (var action in new[] { Act.Left, Act.Right, Act.Both, Act.Drag })
            foreach (var direction in new[] { Vector2.UnitX, -Vector2.UnitX, -Vector2.UnitY })
                CheckAim(art, options, action, direction);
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
        if (error > 5 || Vector2.Dot(contact - new Vector2(110, 105), direction) < 26)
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
