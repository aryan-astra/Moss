using System.Numerics;
using Moss.Core;
using Moss.Windows;
using static PortraitChecks;

internal static class LiveCatChecks
{
    public static void Run(PetRenderer art, Preferences options, string label)
    {
        int[] Frame(Pose pose) => Copy(art.Render(options, pose, .56f));
        var walk = new Pose(Act.Walk, Time: .25f, Phase: 1.2f, Speed: 96,
            StrideDistance: 24, TravelWeight: 1, Seated: 0, Resting: 0);
        CheckLampReach(art, options, label);

        // A screen diagonal and its equivalent studio angle must plant
        // the same foot, even when facing away or crossing the yaw seam.
        foreach (float heading in new[] { .73f, -.81f, 2.3f, -2.4f })
        {
            Frame(walk with { Heading = heading });
            var paw = art.Contact;
            var head = art.Head;
            float angle = MathF.Atan2(.62f * MathF.Sin(heading), MathF.Cos(heading));
            Frame(walk with { Heading = angle, StrideDistance = 0 });
            if (!Near(paw, art.Contact) || !Near(head, art.Head))
                throw new Exception($"Inconsistent diagonal projection for {label} at {heading}");
        }
        if (!options.Anime)
        {
            if (Roster.Current(options).Id == "midnight") CheckTurn(art, options, walk);
            CheckStance(art, options, walk with { Heading = .73f }, label);
            CheckStance(art, options, walk with
                { Action = Act.Run, Heading = -2.4f, Speed = 390, StrideDistance = 48 }, label);
        }

        // A gait change may arrive mid-stride. The integrated movement
        // weights control leg extension and posture across that boundary.
        var moving = walk with { Heading = 1.32f, TravelWeight = .63f };
        var idle = moving with { Action = Act.Idle, Speed = 0 };
        var standing = idle with { TravelWeight = 0 };
        if (!Frame(moving).AsSpan().SequenceEqual(Frame(idle)) ||
            Frame(idle).AsSpan().SequenceEqual(Frame(standing)) ||
            Frame(standing).AsSpan().SequenceEqual(Frame(standing with { Seated = 1 })) ||
            Frame(standing).AsSpan().SequenceEqual(Frame(standing with { Resting = .85f })))
            throw new Exception($"Lost gait or rest blend for {label}");

        var still = walk with { ReducedMotion = true };
        if (!Frame(still).AsSpan().SequenceEqual(Frame(still with
            { Time = 1.55f, Turn = -.9f, Phase = 4.3f, StrideDistance = 48, Push = 1 })))
            throw new Exception($"Moving legs or lean in reduced motion for {label}");

        static bool Near(PointF a, PointF b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) < .01f;
    }

    static void CheckLampReach(PetRenderer art, Preferences options, string label)
    {
        // At 56% size the parked bulb's lower lip is 21 px from the top.
        // Reserve four model units for the sticker above the painted ears.
        foreach (float heading in new[] { -2.05f, 2.05f })
        foreach (bool still in new[] { false, true })
        {
            var grip = new Pose(Act.Drag, Time: .6f, Progress: 1, Heading: heading,
                AimX: 37 * MathF.Sin(heading), AimY: 37 * MathF.Cos(heading),
                StrideDistance: 24, TravelWeight: 0, Seated: 0, Resting: 0, ReducedMotion: still);
            art.Render(options, grip, .56f);
            var lowerPaw = art.Contact;
            var head = art.Head;
            art.Render(options, grip with { Overhead = 1 }, .56f);
            float height = art.Contact.Y - art.Bounds.Top;
            if (height > 33 || art.Contact.Y >= lowerPaw.Y || art.Head.Y <= head.Y)
                throw new Exception($"Lamp reach clipped or unbraced for {label} at {heading} ({height:F2})");
        }
    }

    static void CheckTurn(PetRenderer art, Preferences options, Pose walk)
    {
        var origin = new Vector2(-920, 715);
        var first = walk with { Floor = origin, Heading = .95f, Phase = 2f, Time = 2f };
        art.Render(options, first, .56f);
        var planted = art.Contact;

        // Studio shares the drawing engine and can render between desktop ticks.
        art.Render(new Preferences(), new Pose(Act.Sleep), 1f);
        var step = new Vector2(.66f, .22f);
        var next = first with { Floor = origin + step, Heading = .82f, Phase = 2.18f, Time = 2.02f };
        art.Render(options, next, .56f);
        var paw = art.Contact;
        var drift = new Vector2(paw.X - planted.X, paw.Y - planted.Y) + step * 2.36f;
        if (drift.Length() > .02f)
            throw new Exception($"Midnight slipped while turning: {drift.Length():F3}");
        art.Render(options, next with { Floor = null }, .56f);
        if (art.Contact == paw) throw new Exception("Desktop contact leaked into a preview");
    }

    static void CheckStance(PetRenderer art, Preferences options, Pose pose, string label)
    {
        // Advance the window by one projected stride while watching the
        // painted forepaw. It should stay put in world space during stance,
        // then clear the ground for the return stroke.
        const int samples = 16;
        var direction = Vector2.Normalize(new(MathF.Sin(pose.Heading), MathF.Cos(pose.Heading) / .62f));
        var step = direction * new Vector2(1, .62f) * (pose.StrideDistance * 2.36f / samples);
        var previous = Vector2.Zero;
        int planted = 0;
        for (int i = 0; i <= samples; i++)
        {
            art.Render(options, pose with { Phase = MathF.Tau * i / samples, Time = pose.Time + i / 60f }, .56f);
            var next = new Vector2(art.Contact.X, art.Contact.Y) + step * i;
            if (i > 0 && Vector2.Distance(previous, next) < .05f) planted++;
            previous = next;
        }
        if (planted < (pose.Action == Act.Walk ? 6 : 2) || planted > 12)
            throw new Exception($"{label} planted a paw for {planted}/{samples} intervals during {pose.Action}");
    }
}
