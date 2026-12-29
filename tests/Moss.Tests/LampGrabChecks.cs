using System.Numerics;
using Moss.Core;
using Moss.Windows;

internal static class LampGrabChecks
{
    internal static void Run()
    {
        foreach (var pet in Roster.Companions)
        foreach (bool reduced in new[] { false, true })
        {
            const float dt = 1f / 60, dpi = 1.5f;
            var options = pet.Select(new Preferences { ReducedMotion = reduced });
            var follower = new Follower(71);
            var point = new Vector2(-1024, -840);
            var display = new Rectangle(-1920, -1080, 1920, 1080);
            void Check(bool ok, string message)
            {
                if (!ok) throw new InvalidOperationException($"{pet.Name} bulb hold (reduced={reduced}): {message}");
            }

            // Returning from an outing normally ignores held buttons. A
            // captured globe must still reach immediately from that origin.
            follower.Resume(point + new Vector2(-320, 235), options.Size * .01f * dpi);
            var frame = follower.HoldAt(point, options, dt, dpi, display);
            Check(frame.Pose.Action == Act.Left && follower.Grip == 0, "skipped the initial reach");
            for (int i = 0; i < 10; ++i)
            {
                frame = follower.HoldAt(point, options, dt, dpi, display);
                Check(frame.Pose.Action == Act.Left && follower.Grip == 0, "grabbed before the long click");
            }
            for (int i = 0; i < 90; ++i) frame = follower.HoldAt(point, options, dt, dpi, display);
            Check(frame.Pose.Action == Act.Drag && frame.Pose.SupportPaw == 0 && follower.Grip == 1 &&
                Vector2.Distance(point, follower.GripPoint) < .01f, "missed a stationary hand");

            for (int i = 0; i < 60; ++i)
            {
                point += new Vector2(i < 30 ? 3 : -3, 4);
                frame = follower.HoldAt(point, options, dt, dpi, display);
                Check(frame.Pose.Action == Act.Drag && follower.Grip == 1 &&
                    Vector2.Distance(point, follower.GripPoint) < .01f, "lost the moving hand");
            }

            frame = follower.Step(new(point), options, dt, dpi);
            Check(frame.Pose.Action == Act.Both && follower.Grip is > 0 and < 1, "abrupt release");
            for (int i = 0; i < 45; ++i) frame = follower.Step(new(point), options, dt, dpi);
            Check(frame.Contact == 0 && follower.Grip == 0, "remained attached after release");
            for (int i = 0; i < 30; ++i) frame = follower.Step(new(point, Buttons.Left), options, dt, dpi);
            Check(frame.Pose.Action == Act.Drag && follower.Grip == 0, "pinned an ordinary stationary click");
        }
        DockedGrab();
    }

    static void DockedGrab()
    {
        const float dt = 1f / 60;
        var display = new Rectangle(-1920, -1080, 1920, 1080);
        using var art = new PetRenderer();
        foreach (var pet in new[] { Species.Cat, Species.BlackCat, Species.Bean })
        foreach (bool sculpted in new[] { false, true })
        foreach (bool reduced in new[] { false, true })
        foreach (int side in new[] { -1, 1 })
        {
            var options = new Preferences { Pet = pet, Sculpted = sculpted, ReducedMotion = reduced };
            var point = new Vector2(side < 0 ? display.Left + 81 : display.Right - 19, display.Top + PullCord.Dock.Y);
            var follower = new Follower(31);
            for (int i = 0; i < 120; i++) follower.Step(new(point), options, dt);
            FollowerFrame frame = default;
            for (int i = 0; i < 90; i++) frame = follower.HoldAt(point, options, dt, 1, display);

            float scale = art.Render(options, frame.Pose, options.Size * .01f).Width / 220f;
            var origin = CompanionView.Place(frame with { Contact = follower.Grip }, follower.GripPoint,
                display, scale, art.Contact, art.Bounds);
            var paw = new Vector2(origin.X + art.Contact.X * scale, origin.Y + art.Contact.Y * scale);
            float head = origin.Y + (art.HeadBounds.Top + art.HeadBounds.Height * .5f) * scale;
            if (Vector2.Distance(point, paw) > PullCord.Radius || head < display.Top)
                throw new InvalidOperationException($"{pet} lost contact or hid above the dock (3D={sculpted})");

            // A sharp tug should turn smoothly out of the high grip.
            for (int i = 0; i < 42; i++)
            {
                if (i < 15) point.Y += 20;
                var last = frame.Pose;
                frame = follower.HoldAt(point, options, dt, 1, display);
                float Aim(Pose p) => MathF.Atan2(p.AimX, p.AimY);
                if (MathF.Abs(MathF.IEEERemainder(frame.Pose.Heading - last.Heading, MathF.Tau)) > .22f ||
                    MathF.Abs(MathF.IEEERemainder(Aim(frame.Pose) - Aim(last), MathF.Tau)) > .31f)
                    throw new InvalidOperationException($"{pet} flipped during a quick tug");
            }
            if (Vector2.Distance(point, follower.GripPoint) > .01f)
                throw new InvalidOperationException($"{pet} missed a pulled globe");
        }
    }
}
