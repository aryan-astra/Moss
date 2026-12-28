using Moss.Core;
using Moss.Windows;
using System.Numerics;
using static System.Numerics.Vector3;

internal static class WaveChecks
{
    public static void Run()
    {
        var rig = new Skeleton();
        using var art = new PetRenderer();
        foreach (var companion in Roster.Companions)
        foreach (int side in new[] { -1, 1 })
        {
            var pet = companion.Pet;
            int hand = side < 0 ? 0 : 1;
            var pose = new Pose(Act.Wave, Direction: side);
            void Sample(Pose frame) => rig.Solve(pet, frame, companion.Breed);
            Sample(new Pose(Act.Sit, Seated: 1));
            var rest = rig.Feet[hand];
            var support = rig.Feet[1 - hand];
            var previous = rest;
            float min = float.MaxValue, max = float.MinValue;
            for (int frame = 0; frame <= 126; frame++)
            {
                float p = frame / 126f;
                Sample(pose with { Progress = p });
                var tip = rig.Feet[hand];
                if (Distance(previous, tip) > 6 || (frame is 0 or 126 && Distance(rest, tip) > .01f))
                    throw new Exception($"{companion.Name} jumped during a wave at {p}");
                if (pet != Species.Bean && companion.Id != "inky" &&
                    (rig.Feet[1 - hand] != support || Distance(rig.Roots[hand], tip) > 32))
                    throw new Exception($"{companion.Name} moved its support or stretched during a wave at {p}");
                if (p is >= .24f and <= .78f)
                {
                    if (Distance(rig.Head, tip) < 32 || tip.Y - rest.Y < 11)
                        throw new Exception($"{companion.Name} lost the raised paw during a wave at {p}");
                    min = Math.Min(min, side * tip.X);
                    max = Math.Max(max, side * tip.X);
                }
                previous = tip;
            }
            if (max - min < 4 || min < 19) throw new Exception($"{companion.Name} did not sweep its raised paw");

            Sample(pose with { Progress = .25f, ReducedMotion = true });
            var held = rig.Feet[hand];
            Sample(pose with { Progress = .68f, ReducedMotion = true, Time = 4 });
            if (Distance(held, rig.Feet[hand]) > .01f) throw new Exception($"{companion.Name} waved in reduced motion");
        }

        foreach (var pet in new[] { Species.Cat, Species.BlackCat, Species.Bean, Species.Duck, Species.Bird, Species.Octopus })
        foreach (bool anime in new[] { false, true })
        foreach (int side in new[] { -1, 1 })
        {
            var options = new Preferences { Pet = pet, Anime = anime, Effects = false, Outline = false };
            Vector2 Contact(float p)
            {
                art.Render(options, new Pose(Act.Wave, Progress: p, Time: p * Choreography.Duration(Act.Wave),
                    Direction: side), .56f);
                if (!art.LiveFrame || art.Contact.IsEmpty) throw new Exception($"Missing live wave for {pet}");
                return new(art.Contact.X - art.Head.X, art.Contact.Y - art.Head.Y);
            }
            var first = Contact(.24f);
            var second = Contact(.32f);
            if (Math.Min(side * first.X, side * second.X) < 20 || Vector2.Distance(first, second) < 4)
                throw new Exception($"Missing live wave sweep for {pet}, anime={anime}, side={side}");
        }
    }
}
