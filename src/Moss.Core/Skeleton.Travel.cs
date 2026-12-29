using System.Numerics;
using static Moss.Core.Choreography;
using static System.MathF;
using static System.Numerics.Vector3;

namespace Moss.Core;

public sealed partial class Skeleton
{
    // The wall is 42 screen units from the pivot. Keep the contact patch
    // just inside it. Account for the camera's foreshortening so a planted
    // paw stays fixed on the wall as the body moves up or down past it.
    static Vector3 WallStep(Pose pose, float cycle, float x, float y, float radius, float travel)
    {
        float toward = Sin(pose.Heading);
        float depth = (42 - radius - MathF.Sign(toward) * x * Cos(pose.Heading)) / Max(.88f, Abs(toward));
        if (pose.ReducedMotion) return new(x, y, depth);
        var step = Step(cycle, .54f, 13, travel / .927f);
        return new(x, y + step.Z, depth - step.Y);
    }

    void Climb(Species pet, Pose pose)
    {
        bool scramble = pose.Travel == TravelMode.Scramble;
        bool small = pet is Species.Mouse or Species.Hedgehog;
        bool heavy = pet is Species.Bear or Species.Panda;
        float phase = pose.ReducedMotion ? 0 : pose.Phase;
        float rock = Sin(phase);
        float pull = Sin(2 * phase);
        float side = pose.Direction < 0 ? -1 : 1;
        float sway = (wings ? 6 : heavy ? 5 : 3) * rock;
        float high = small ? 56 : wings ? 65 : heavy ? 71 : 77;
        float reach = wings ? 9 : 5;

        // Shift weight onto the higher arm before lifting the opposite foot.
        Head = Lerp(Head, new(-sway, high + 2 * pull, -2), wall);
        Chest = Lerp(Chest, new(-sway, high - (small ? 15 : 21) + 3 * pull, reach + 2 * pull), wall);
        Hip = Lerp(Hip, new(.8f * sway, (small ? 21 : 29) - 2 * pull, 1 - 3 * pull), wall);
        yaw -= wall * side * (wings ? .64f : .38f);
        pitch -= wall * (.39f + .07f * pull);
        tilt -= wall * .025f * sway;
        Ear += wall * .12f * pull;
        if (pet == Species.Dog) Mouth = .5f * wall;
        for (int i = 0; i < 4; i++)
        {
            bool fore = i < 2;
            float cycle = phase / MathF.Tau + (i & 1) * .5f;
            if (!fore) cycle += scramble ? .29f : .45f;
            float x = Side(i) * (wings && fore ? 25 : small ? 11 : heavy ? 19 : 15);
            float y = fore ? high - (scramble ? 10 : 1) : small ? 19 : 29;
            // Small paws take two shorter steps over the same distance.
            if (small) cycle = phase / PI + (i & 1) * .5f + (fore ? 0 : .36f);
            float radius = wings ? (fore ? 7 : 13) : scramble ? (small ? 10 : 12)
                : small ? 6 : heavy ? 10 : 8;
            Feet[i] = Lerp(Feet[i], WallStep(pose, cycle, x, y, radius, small ? 36 : 72), wall);
        }
    }

    void Listen(Species pet, Pose pose)
    {
        float beat = Math.Clamp(pose.Beat, 0, 1) * (1 - Doze);
        float bounce = beat * (pet switch
        {
            Species.Finch or Species.Bird or Species.Bean => 1.23f,
            Species.Panda or Species.Bear => .75f,
            _ => 1
        });
        float sway = beat * Sin(3.4f * pose.Time);
        Head += new Vector3(4 * sway, -5 * bounce, 2 * bounce);
        Chest += new Vector3(2.4f * sway, -2.5f * bounce, 0);
        Hip -= UnitX * (1.8f * sway);
        pitch += .17f * bounce;
        tilt -= .15f * sway;
        Ear += .23f * bounce;
        // Secondary motions share the pulse without moving a planted foot.
        switch (pet)
        {
            case Species.Bird or Species.Finch or Species.Duck or Species.Aviator or Species.Penguin:
                for (int i = 0; i < 2; i++)
                    Feet[i] += new Vector3(Side(i) * 4 * bounce, 4 * bounce + Side(i) * 3 * sway, 0);
                if (pet is Species.Bird or Species.Finch) Mouth = Max(Mouth, .48f * beat);
                break;
            case Species.Dog or Species.Rabbit or Species.Mouse:
                Ear += .19f * sway;
                break;
            case Species.BlackCat or Species.Cat or Species.Fox:
                yaw += .12f * sway;
                break;
            case Species.Bear or Species.Panda or Species.Hedgehog:
                Lid = Max(Lid, .3f * beat * beat);
                break;
            case Species.Bean or Species.Octopus:
                Mouth = Max(Mouth, .76f * beat);
                break;
        }
    }
}
