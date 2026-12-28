using Moss.Core;

namespace Moss.Linux;

internal sealed partial class PetRenderer
{
    // Exercise the shipped JavaScript, Cairo paths, gesture anchors, custom
    // pigments and the near-profile headphone pose without capturing a screen.
    internal unsafe void VerifyFrames()
    {
        const int extent = 220;
        var image = cairo_image_surface_create(Argb32, extent, extent);
        var cr = cairo_create(image);
        try
        {
            Check(cairo_status(cr));
            if (Roster.Companions.Count != 47) throw new InvalidDataException("Incomplete pet catalog.");
            var resting = new uint[extent * extent];
            foreach (var pet in Roster.Companions)
            foreach (bool anime in new[] { false, true })
            {
                // Freeze incidental movement and disable particles so a puff
                // or a blink alone cannot pass for a wave or a targeted paw.
                var options = pet.Select(new Preferences { Anime = anime, Effects = false });
                var pose = new Pose(Act.Idle, Time: .75f, Progress: .4f, Heading: .48f);
                Verify(options, pose).CopyTo(resting);
                foreach (var act in new[] { Act.Wave, Act.Left, Act.Right, Act.Both })
                {
                    var gesture = pose with { Action = act, AimX = act == Act.Left ? -16 : 16, AimY = 6 };
                    if (Verify(options, gesture).SequenceEqual(resting))
                        throw new InvalidDataException($"Unchanged {act} frame for {pet.Id} (anime: {anime}).");
                }
                Verify(options, Choreography.Preview(options, Act.Run, .65f, 1.1f));
            }
            foreach (var action in Enum.GetValues<Act>())
                Verify(Settings.Default.Pet with { CoatColor = "#306C53", EarSize = 1.15f },
                    new Pose(action, Time: .5f, Progress: .45f, Heading: 1.5593563f, Listening: action == Act.Idle));
            Console.WriteLine($"Verified {Roster.Companions.Count} companions in both styles and all preview actions.");

            ReadOnlySpan<uint> Verify(Preferences value, Pose pose)
            {
                cairo_set_operator(cr, Clear);
                cairo_paint(cr);
                Draw(cr, value, pose, 110, 110, 1);
                cairo_surface_flush(image);
                var pixels = new ReadOnlySpan<uint>((void*)cairo_image_surface_get_data(image), extent * extent);
                int visible = 0;
                foreach (uint pixel in pixels) if (pixel >> 24 > 32) visible++;
                if (visible is < 100 or >= extent * extent || !Bounds.Contains(Head) || HeadBounds.IsEmpty || Contact.IsEmpty)
                    throw new InvalidDataException($"Invalid {pose.Action} frame for {Roster.Current(value).Id}.");
                return pixels;
            }
        }
        finally
        {
            cairo_destroy(cr);
            cairo_surface_destroy(image);
        }
    }
}
