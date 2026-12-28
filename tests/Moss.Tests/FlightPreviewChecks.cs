using Moss.Core;
using Moss.Windows;

internal static class FlightPreviewChecks
{
    public static void Run()
    {
        var rig = new Skeleton();
        double[] airborne = [], grounded = [];
        foreach (var companion in Roster.Companions)
        {
            var options = companion.Select(new());
            bool flies = companion.Id is "lark" or "ayush" or "waffle" or "skipper" or "ducky" or "quire" or "vesper";
            foreach (var action in Enum.GetValues<Act>())
            {
                float duration = Choreography.Duration(action);
                Pose Sample(float t) => Choreography.Preview(options, action, t, .32f);
                void Check(bool ok, string reason)
                {
                    if (!ok) throw new InvalidOperationException($"{companion.Name} {action} preview {reason}");
                }

                var cruise = Sample(duration / 2);
                if (!flies || action is not (Act.Run or Act.Bound))
                {
                    Check(cruise == Choreography.Preview(action, duration / 2, .32f), "changed an unrelated action");
                    continue;
                }

                Check(cruise is { Travel: TravelMode.Fly, Lift: 1 } && cruise.Action == action, "missed flight");
                Check(Sample(.08f).Lift is > 0 and < 1 && Sample(duration - .08f).Lift is > 0 and < 1,
                    "skipped takeoff or landing");
                Check(Sample(duration / 2 + .05f).Phase != cruise.Phase && Sample(duration / 2) == cruise,
                    "lost wingbeat timing when seeking");
                rig.Solve(options.Pet, cruise, options.Breed);
                Check(rig.Flight == 1, "kept the sculpted wings folded");

                // Isolate the travel flag so a different shadow, heading or blink cannot pass.
                int a = LiveArt.Record(options, cruise, ref airborne);
                int b = LiveArt.Record(options, cruise with { Travel = TravelMode.Ground }, ref grounded);
                Check(a > 0 && b > 0 && !airborne.AsSpan(0, a).SequenceEqual(grounded.AsSpan(0, b)),
                    "did not change the live drawing in flight");

                var reduced = Choreography.Preview(options with { ReducedMotion = true }, action, duration / 2, .32f);
                foreach (var rest in new[] { Sample(0), Sample(duration), reduced })
                {
                    rig.Solve(options.Pet, rest, options.Breed);
                    Check(rest is { Travel: TravelMode.Ground, Lift: 0 } && rig.Flight == 0,
                        "remained airborne at rest");
                }
            }
        }
    }
}
