using System.Numerics;
using static Moss.Core.Choreography;
using static System.MathF;
using static System.Numerics.Vector3;

namespace Moss.Core;

public sealed partial class Skeleton
{
    float overhead;

    void BraceCat(Pose pose)
    {
        // The pointer moves across the floor. Undo camera foreshortening
        // before measuring how far to the side of the nose it lies.
        var floor = new Vector3(reach.Aim.X, 0, reach.Aim.Y / ModelDepth);
        float across = Dot(floor, Transform(UnitX, BodyRotation)) / Max(23, floor.Length());
        reach = reach with { Aim = new(23 * across, reach.Aim.Length()) };

        // Load the opposite foreleg, then reach out from a low chest.
        // Unfold from a seat without changing the planted foot positions.
        float load = reach.Hold + .42f * reach.Lift;
        float walk = pose.ReducedMotion ? 0 :
            pose.TravelWeight >= 0 ? pose.TravelWeight : Ease(pose.Speed / 50);
        float sway = walk * Sin(pose.Phase);
        float bob = walk * Sin(2 * pose.Phase - .6f);
        Hip += load * new Vector3(2.5f * sway - 2 * across, 2 + 9 * Seat + 1.5f * bob, -3 * Seat - 2 * walk);
        Chest += load * new Vector3(5 * across - 2 * lead - sway, -6 - 3 * Seat + .6f * bob, 7 + 7 * Seat);
        Head += load * new Vector3(7 * across + 2 * lead - sway, -11 - 6 * Seat + .45f * bob, 10 + 14 * Seat);
        pitch += .34f * load;
        yaw += .26f * across * load;
        tilt -= .09f * across * load + .12f * lead * reach.Lift;
        Ear += .1f * load;

        // Keep the hocks braced and make room beside the cheek for
        // the wrists when reaching up to the bottom of the lamp.
        overhead = pose.Overhead;
        if (overhead > 0)
        {
            float side = Transform(UnitZ, BodyRotation).X;
            float lift = overhead * load;
            Head += lift * new Vector3(12 * side, -6, -15);
            Chest += lift * new Vector3(-9 * side, 0, 9);
            yaw -= .58f * side * lift;
            pitch -= .25f * lift;
        }

        // Alternate the hocks even in a fast pull. Keep one foot down
        // while the other folds up behind the rump and swings through.
        if (walk == 0) return;
        float fast = Ease((pose.Speed - 90) / 280);
        float travel = walk * (reach.Lift + reach.Hold);
        float stride = Min(72, ModelStride(pose));
        for (int i = 2; i < 4; i++)
        {
            float phase = pose.Phase / MathF.Tau + (i - 2) * .5f;
            var step = Step(phase, .5f, 6 + 5 * fast, stride);
            step.Z -= fast * (6 + .4f * step.Y);
            Feet[i] += travel * (step + new Vector3(Side(i) * (2 + fast), 0, 0));
        }
    }

    void ReachCatPaws()
    {
        // Keep the contact independent of breathing and hind-leg motion.
        // A small height stagger keeps both pads visible through profile.
        float profile = -Transform(UnitX, BodyRotation).Z;
        float span = 7 + 1.65f * (reach.Aim.Y / 23);
        float x = 11 * reach.Aim.X / 23 + (12 - span) * lead;
        for (int i = 0; i < 2; i++)
        {
            int side = Side(i);
            float share = HandShare(i);
            if (share == 0) continue;
            float height = 11 + profile * profile + side * 5.75f * profile;
            var target = new Vector3(x + side * span, height, 55);
            var wind = new Vector3(side * 16, 16, 24);
            if (overhead > 0)
            {
                target += overhead * new Vector3(-12 * profile, 34, 1);
                wind += overhead * new Vector3(0, 10, 6);
            }
            var stroke = Lerp(Lerp(Feet[i], wind, reach.Lift), target, reach.Hold);
            Feet[i] = Lerp(Feet[i], stroke, share);
        }
    }
}
