using Moss.Core;
using Moss.Windows;

internal static class SpeechArtChecks
{
    public static void Run()
    {
        var follower = new Follower();
        var pointer = new PointerSample(new(600, 400));
        var settings = new Preferences();
        FollowerFrame Advance(bool speaking)
        {
            FollowerFrame next = default;
            for (int i = 0; i < 1800; i++)
                next = follower.Step(pointer with { Speaking = speaking }, settings, 1f / 60);
            return next;
        }
        if (Advance(false).Pose.Action != Act.Sleep ||
            follower.Step(pointer with { Speaking = true }, settings, 1f / 60).Pose.Action != Act.Wake ||
            Advance(true).Pose.Action != Act.Sit || Advance(false).Pose.Action != Act.Sleep)
            throw new Exception("Speech did not wake a resting pet, keep it seated, then allow another nap");

        using var renderer = new PetRenderer();
        var seated = new Pose(Act.Sit, Time: .5f, Progress: 1, Seated: 1);
        var tap = new WorkFrame(1, LeftTap: 1, LeftCap: 14);
        foreach (bool sculpted in new[] { false, true })
        {
            var options = new Preferences { Sculpted = sculpted, Effects = false };
            foreach (var companion in Roster.Companions)
            {
                var look = companion.Select(options);
                int idle = Draw(look, seated, tap);
                int speaking = Draw(look, seated with { Speech = 1 }, tap);
                if (renderer.LiveFrame == sculpted || idle == speaking)
                    throw new Exception($"No speaking expression while typing on {companion.Id} (sculpted={sculpted})");
                var reduced = look with { ReducedMotion = true };
                if (Draw(reduced, seated, tap) == Draw(reduced, seated with { Speech = .35f }, tap))
                    throw new Exception($"No reduced-motion expression on {companion.Id} (sculpted={sculpted})");
            }

            var voice = seated with { Speech = .88f, Listening = true };
            int left = Draw(options, voice, tap);
            if (renderer.Headphones.IsEmpty || left == Draw(options, voice, new(1, RightTap: 1, RightCap: 14)))
                throw new Exception("Speaking interrupted the keyboard or headphones");
            if (left == Draw(options, voice with { Speech = .23f }, tap) || left != Draw(options, voice, tap))
                throw new Exception("Speech did not track the current sample");

            var still = options with { Effects = true, ReducedMotion = true };
            if (Draw(still, voice, tap) != Draw(still, voice with { Speech = .32f }, tap))
                throw new Exception("Reduced motion animated the voice level");

            var effects = options with { Effects = true };
            var speakingPose = seated with { Speech = .9f };
            int face = Draw(options, speakingPose, tap);
            var anchors = (renderer.Bounds, renderer.HeadBounds, renderer.Contact);
            if (Draw(effects, speakingPose, tap) == face || anchors != (renderer.Bounds, renderer.HeadBounds, renderer.Contact))
                throw new Exception("Missing voice marks or changed pointer bounds");
            foreach (var action in new[] { Act.Sleep, Act.Yawn, Act.Lie, Act.Wake, Act.Speak })
            {
                var pose = seated with { Action = action, Progress = .45f };
                if (Draw(effects, pose) != Draw(effects, pose with { Speech = 1 }))
                    throw new Exception($"Voice replaced {action}");
            }
            var waiting = new DesktopReaction(ReactionKind.Waiting, .5f);
            if (Draw(effects, seated, reaction: waiting) != Draw(effects, seated with { Speech = 1 }, reaction: waiting))
                throw new Exception("Voice interrupted a desktop reaction");
        }

        // The renderer reuses its bitmap. Read each result before drawing again.
        int Draw(Preferences look, Pose pose, WorkFrame work = default, DesktopReaction reaction = default)
        {
            var frame = renderer.Render(look, pose, .56f, workFrame: work, reaction: reaction);
            int hash = 0;
            for (int y = 0; y < frame.Height; y++)
                for (int x = 0; x < frame.Width; x++)
                    hash = unchecked(hash * 31 + frame.GetPixel(x, y).ToArgb());
            return hash;
        }
    }
}
