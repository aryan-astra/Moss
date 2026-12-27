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
            if (Roster.Companions.Count != 40) throw new InvalidDataException("Incomplete pet catalog.");
            foreach (var pet in Roster.Companions)
            {
                var options = pet.Select(new Preferences());
                Verify(options, new Pose(Act.Idle, Time: .75f));
                Verify(options with { Anime = true }, new Pose(Act.Wave, Time: .3f, Progress: .4f));
            }
            foreach (var action in Enum.GetValues<Act>())
                Verify(Settings.Default.Pet with { CoatColor = "#306C53", EarSize = 1.15f },
                    new Pose(action, Time: .5f, Progress: .45f, Heading: 1.5593563f, Listening: action == Act.Idle));
            Console.WriteLine("Verified 40 companions in both styles and all preview actions.");

            void Verify(Preferences value, Pose pose)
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
            }
        }
        finally
        {
            cairo_destroy(cr);
            cairo_surface_destroy(image);
        }
    }
}
