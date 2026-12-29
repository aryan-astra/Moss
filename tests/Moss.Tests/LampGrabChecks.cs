using System.Numerics;
using Moss.Core;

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
            void Check(bool ok, string message)
            {
                if (!ok) throw new InvalidOperationException($"{pet.Name} bulb hold (reduced={reduced}): {message}");
            }

            // Returning from an outing normally ignores held buttons. A
            // captured globe must still reach immediately from that origin.
            follower.Resume(point + new Vector2(-320, 235), options.Size * .01f * dpi);
            var frame = follower.HoldAt(point, options, dt, dpi);
            Check(frame.Pose.Action == Act.Left && follower.Grip == 0, "skipped the initial reach");
            for (int i = 0; i < 10; ++i)
            {
                frame = follower.HoldAt(point, options, dt, dpi);
                Check(frame.Pose.Action == Act.Left && follower.Grip == 0, "grabbed before the long click");
            }
            for (int i = 0; i < 90; ++i) frame = follower.HoldAt(point, options, dt, dpi);
            Check(frame.Pose.Action == Act.Drag && frame.Pose.SupportPaw == 0 && follower.Grip == 1 &&
                Vector2.Distance(point, follower.GripPoint) < .01f, "missed a stationary hand");

            for (int i = 0; i < 60; ++i)
            {
                point += new Vector2(i < 30 ? 3 : -3, 4);
                frame = follower.HoldAt(point, options, dt, dpi);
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
    }
}
