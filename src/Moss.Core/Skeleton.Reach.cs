using System.Numerics;
using static Moss.Core.Choreography;
using static System.MathF;
using static System.Numerics.Vector3;

namespace Moss.Core;

public sealed partial class Skeleton
{
    readonly record struct ReachPose(Vector2 Aim, float Lift, float Hold, int Side);
    ReachPose reach;

    internal float HandReach(int i) => i < 2 && (reach.Side == 0 || reach.Side == Side(i))
        ? reach.Lift + reach.Hold : 0;
    internal Vector2 Focus => reach.Aim * ((reach.Hold + .5f * reach.Lift) / 23);

    // A frontal catch wraps around the cheeks. In profile the natural
    // elbow already clears the head, so release the lateral bend.
    Vector3 ElbowBend(Species pet, int i, Vector3 bend, float distanceSquared)
    {
        if (pet == Species.Octopus) return bend;
        float high = Ease((-reach.Aim.Y - 4) / 14);
        float front = Abs(Transform(UnitX, BodyRotation).X);
        float arch = reach.Hold * high * front * (1 - Ease(Abs(reach.Aim.X) / 18));
        (float width, float length) = pet switch
        {
            Species.Bean => (21, 56),
            Species.Mouse or Species.Hedgehog => (13, 44),
            Species.Finch => (13, 48),
            _ => (17, 51)
        };
        bend += arch * new Vector3(Side(i) * width, -3, 6);
        // Limit the length through the elbow as well as the direct
        // shoulder-to-pad distance. At full extension the bend vanishes.
        float limit = .25f * Max(0, length * length - distanceSquared);
        float d2 = bend.LengthSquared();
        return d2 > limit ? bend * Sqrt(limit / d2) : bend;
    }

    // Work in the camera plane so an overhead catch stays above the eyes
    // even when the follower is turning. The remaining travel belongs to
    // the step in CompanionView, never to a stretched shoulder.
    void Brace(Species pet, Pose pose)
    {
        var aim = reach.Aim;
        float range = pet == Species.Octopus ? 31 : 23;
        aim /= Max(1, aim.Length() / range);
        reach = reach with { Aim = aim };
        float load = reach.Hold + .25f * reach.Lift;
        float high = Ease((-aim.Y - 4) / 14);
        float low = Ease((aim.Y - 4) / 16);
        float across = aim.X / range;
        bool small = pet is Species.Mouse or Species.Hedgehog;
        var inv = Quaternion.Conjugate(BodyRotation);
        var lean = Transform(new Vector3(13 * across, 0, 9 * low), inv);
        if (pet is Species.Bean or Species.Octopus)
        {
            // The skirt stays wide as the mantle extends. The sprout
            // rises on its lower tufts and reaches from the hood seam.
            float stretch = Squash.Y + load * (.16f * high - .08f * low);
            Squash = new(1 / Sqrt(stretch), stretch, 1 / Sqrt(stretch));
            var offset = load * (.64f * lean + UnitY * (9 * high - 3 * low));
            Head += offset;
            Chest += offset;
            Hip += offset;
        }
        else
        {
            // Roll weight from the hindquarters through the sternum.
            // A free hand tucks against the chest as the other reaches.
            Hip += load * (.23f * lean + UnitY * (high * (small ? 7 : 2) - 3 * low));
            Chest += load * (lean - 5 * low * UnitY);
            Chest = Lerp(Chest, lean + new Vector3(0, small ? 51 : 57, 4), load * high);
            Head += load * (.17f * lean - 7 * low * UnitY -
                (wings ? 3 : 9) * Ease(Abs(across) * 1.35f) * UnitZ);
            Head = Lerp(Head, .22f * lean + new Vector3(0, small ? 58 : 67, 3)
                + Transform(UnitZ * 14, inv), load * high);
            if (reach.Side != 0)
            {
                int other = reach.Side < 0 ? 1 : 0;
                Feet[other] = Lerp(Feet[other], Chest + new Vector3(-reach.Side * 15, -16, 12), load * high);
            }
        }
        pitch += load * (.26f * low - .36f * high);
        yaw += load * .32f * across * Cos(pose.Heading);
        tilt -= load * .12f * across + .12f * reach.Side * reach.Lift;
        Ear += .12f * high * load;
    }

    void ReachHands(Species pet)
    {
        float high = Ease((-reach.Aim.Y - 4) / 14);
        bool small = pet is Species.Mouse or Species.Hedgehog;
        float span = pet switch
        {
            Species.Octopus => 74,
            Species.Bean => 47,
            Species.Mouse or Species.Hedgehog => 35,
            _ => wings ? 45 : 41
        };
        var inv = Quaternion.Conjugate(BodyRotation);
        for (int i = 0; i < 2; i++)
        {
            if (HandReach(i) == 0) continue;
            var raised = pet switch
            {
                Species.Bean => Head + new Vector3(Side(i) * 20, -10 + high * 15, 16) * Squash,
                Species.Octopus => Head + new Vector3(Side(i) * (8 + 13 * high), -15 + high * 11, 14) * Squash,
                _ => Chest + new Vector3(Side(i) * (small ? 11 : wings ? 18 : 14) * (1 + .17f * high), 2 + high * 7, 6)
            };
            Roots[i] = Lerp(Roots[i], raised, HandReach(i));
        }
        // A pair shares a single target and extension limit. Carry a little
        // of its width into screen height in profile, so both paws read.
        float spacing = pet switch
        {
            Species.Bear or Species.Panda => 9,
            Species.Octopus or Species.Mouse or Species.Hedgehog => 5.3f,
            _ => wings ? 4.8f : 7.3f
        };
        var lateral = Transform(UnitX, BodyRotation);
        var offset = reach.Side == 0 ? spacing * (lateral - .57f * lateral.Z * UnitY) : Zero;
        Vector3 Shoulder(int i) => Transform(Roots[i], BodyRotation) - Side(i) * offset;
        var root = reach.Side == 0 ? .5f * (Shoulder(0) + Shoulder(1)) : Shoulder(reach.Side < 0 ? 0 : 1);

        // Invert the orthographic camera at a shallow depth in front of
        // the shoulder. Lower catches flatten against the floor.
        float depth = root.Z + 10 + high * 2 + 19 * Ease(reach.Aim.Y / 19);
        float x = reach.Aim.X * 2.36f;
        float y = (40 - reach.Aim.Y * 2.36f + .375f * depth) / .9270248f;
        var target = new Vector3(x, Max(7 + Abs(offset.Y), y), depth);
        for (int i = 0; i < 2; i++)
        {
            if (HandReach(i) == 0) continue;
            var origin = Shoulder(i);
            var delta = target - origin;
            float distance = delta.Length();
            float slack = span * .125f;
            if (distance > span - slack)
            {
                float remaining = Max(0, span + slack - distance);
                target = origin + delta * ((span - remaining * remaining / (4 * slack)) / distance);
            }
        }
        for (int i = 0; i < 2; i++)
        {
            if (HandReach(i) == 0) continue;
            var wind = Roots[i] + new Vector3(Side(i) * 13, 4, 17);
            var hand = Transform(target + Side(i) * offset, inv);
            Feet[i] = Lerp(Feet[i], wind, reach.Lift);
            Feet[i] = Lerp(Feet[i], hand, reach.Hold);
        }
    }
}
