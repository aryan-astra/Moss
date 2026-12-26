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

        var sleepy = standing with { Action = Act.Yawn, Progress = 1, Resting = .92f, Blink = 1 };
        Frame(sleepy);
        var sleepingHead = art.Head;
        Frame(sleepy with { Action = Act.Sleep });
        if (!Near(sleepingHead, art.Head))
            throw new Exception($"Head lifted between yawning and sleep for {label}");

        var still = walk with { ReducedMotion = true };
        if (!Frame(still).AsSpan().SequenceEqual(Frame(still with
            { Time = 1.55f, Turn = -.9f, Phase = 4.3f, StrideDistance = 48, Push = 1 })))
            throw new Exception($"Moving legs or lean in reduced motion for {label}");

        static bool Near(PointF a, PointF b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) < .01f;
    }
}
