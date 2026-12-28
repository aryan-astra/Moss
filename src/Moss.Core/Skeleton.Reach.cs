using System.Numerics;
using static Moss.Core.Choreography;
using static System.MathF;
using static System.Numerics.Vector3;

namespace Moss.Core;

public sealed partial class Skeleton
{
    readonly record struct ReachPose(Vector2 Aim, float Lift, float Hold);
    ReachPose reach;
    float lead;

    // Match the two stages in Live's gripWeights. The follower has
    // already eased pickup. Move the arriving hand before giving it load.
    const float Join = .64f;
    static float Pickup(Pose pose) => float.IsFinite(pose.SupportPaw)
        ? 1 - Math.Clamp(Abs(pose.SupportPaw), 0, 1) : 1;

    float HandShare(int i) => Min(1, 1 + Side(i) * lead);
    internal float HandReach(int i) => i < 2 ? (reach.Lift + reach.Hold) * HandShare(i) : 0;
    internal Vector3 GripContact(Pose pose)
    {
        float phase = Pickup(pose);
        if (phase == 1) return (Feet[0] + Feet[1]) * .5f;
        int first = pose.SupportPaw < 0 ? 0 : 1;
        float load = Max(0, (phase - Join) / (1 - Join));
        return Lerp(Feet[first], Feet[1 - first], load / (1 + load));
    }
    internal Vector2 Focus => reach.Aim * ((reach.Hold + .5f * reach.Lift) / 23);

    float HighReach(Species pet) => pet is Species.Bean or Species.Octopus
        ? Ease((-reach.Aim.Y - 4) / 14) : Ease((-reach.Aim.Y - 2) / 12);

    // In profile the hands meet slightly ahead of the nose. Give the
    // pointer priority as the catch moves out to either side.
    float Ahead(float sideways) => (1 - Abs(lead)) * (1 - sideways * sideways)
        * Transform(UnitZ, BodyRotation).X;

    Vector3 ElbowBend(Species pet, int i, Vector3 bend, float distanceSquared)
    {
        if (pet == Species.Octopus) return bend;
        float arch = reach.Hold * HandShare(i) * HighReach(pet);
        var lateral = Transform(UnitX, BodyRotation);
        if (pet == Species.Bean)
        {
            // The short sleeve starts level with the hood seam. Keep the
            // bend outside it, even when the far paw reaches across.
            var raised = new Vector3(Side(i) * 19, 2, -3);
            bend = Lerp(bend, raised, arch);
        }
        else if (arch > 0)
        {
            // Keep the elbow low and outside the cheek. As the shoulder
            // turns toward the camera, fold the forearm behind the face.
            float flare = Abs(lateral.X) * (16 - 7 * Abs(reach.Aim.X) / 23);
            float depth = 7 * lateral.X - 7 - 8 * lateral.Z * lateral.Z;
            var folded = new Vector3(Side(i) * flare, -7, 0)
                + Transform(UnitZ * depth, Quaternion.Conjugate(BodyRotation));
            bend = Lerp(bend, folded, arch);
        }
        float length = pet switch
        {
            Species.Bean => 56,
            Species.Mouse or Species.Hedgehog => 44,
            Species.Finch => 48,
            _ => 51
        };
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
        float range = pet == Species.Octopus && !shortTentacles ? 31 : 23;
        aim /= Max(1, aim.Length() / range);
        reach = reach with { Aim = aim };
        // Start the weight transfer during anticipation, before the
        // wrists extend. Keep the same load at pickup and release.
        float load = reach.Hold + .38f * reach.Lift;
        float high = HighReach(pet);
        float low = Ease((aim.Y - 4) / 16);
        float across = aim.X / range;
        bool small = pet is Species.Mouse or Species.Hedgehog;
        var inv = Quaternion.Conjugate(BodyRotation);
        var lean = Transform(new Vector3(16 * across, 0, 9 * low), inv);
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
            if (pet == Species.Bean)
                pitch -= .13f * load * (1 - high);
        }
        else
        {
            // Compress on the wind-up. Keep the chin forward of the
            // shoulder line through the turn.
            float wind = reach.Lift * high;
            bool feline = pet is Species.Cat or Species.BlackCat;
            float free = 1 - Abs(lead);
            float rise = small ? 7 : 2;
            var shoulders = .72f * lean + UnitY * (small ? 46 : 52);
            float headHeight = small ? 60 : 66;
            if (feline)
            {
                // Settle onto the haunches, leaving room to step while moving.
                // Lean over the planted forepaw until it joins the grip.
                float step = pose.ReducedMotion ? 0 : Ease(pose.Speed / 50);
                rise = 19 + 4 * step - Hip.Y;
                shoulders = (.32f + .48f * free) * lean + new Vector3(-2 * lead, 36 + 13 * free, 5);
                headHeight = 58 + 8 * free;
            }
            // Once the support is free both shoulders can follow the
            // catch. Counterbalance at the chin to clear the inside wrist.
            float sideways = Sin(across * PI / 2);
            float follow = free * sideways;
            shoulders += Transform(new Vector3(10 * follow + 8 * Ahead(sideways), free, 0), inv);
            float push = 4 * Ease(aim.Length() / range) * (1 - high);
            Hip += load * (.23f * lean + UnitY * (high * rise - 3 * low)) - 3 * wind * UnitY;
            Chest += load * (lean - 5 * low * UnitY + push * UnitZ);
            Chest = Lerp(Chest, shoulders, load * high) - 4 * wind * UnitY;
            Head += load * (.17f * lean - 7 * low * UnitY -
                (wings ? 3 : 9) * Ease(Abs(across) * 1.35f) * UnitZ);
            float away = across + lead * Cos(pose.Heading);
            float profile = Sin(pose.Heading);
            Head = Lerp(Head, new Vector3(0, headHeight, 4)
                + Transform(new Vector3(-3 * away - 2 * follow, 0, 24 + 5 * profile * profile), inv), load * high)
                - wind * Transform(new Vector3(3 * away, 2, 0), inv);
            if (!feline && lead != 0)
            {
                int other = lead < 0 ? 1 : 0;
                Feet[other] = Lerp(Feet[other], Chest + new Vector3(Side(other) * 15, -16, 12), load * high * Abs(lead));
            }
        }
        pitch += load * (.26f * low - .36f * high);
        yaw += load * .32f * across * Cos(pose.Heading);
        tilt -= load * .12f * across + .12f * lead * reach.Lift;
        Ear += .12f * high * load;
    }

    void ReachHands(Species pet)
    {
        float high = HighReach(pet);
        float brace = pet is Species.Bean or Species.Octopus ? 0 : high;
        bool small = pet is Species.Mouse or Species.Hedgehog;
        float span = pet switch
        {
            Species.Octopus => shortTentacles ? 48 : 74,
            Species.Bean => 47,
            Species.Mouse or Species.Hedgehog => 36,
            _ => wings ? 45 : 41 + 3 * high
        };
        var inv = Quaternion.Conjugate(BodyRotation);
        for (int i = 0; i < 2; i++)
        {
            if (HandReach(i) == 0) continue;
            var raised = pet switch
            {
                Species.Bean => Head + new Vector3(Side(i) * (20 + 7 * high), -13 + high * 16, 16 - 10 * high) * Squash,
                Species.Octopus => Head + new Vector3(Side(i) * (8 + 13 * high), -15 + high * 11, 14) * Squash,
                _ => Chest + new Vector3(Side(i) * (small ? 11 : wings ? 18 : 14), 2 * (1 - high), 6 * (1 - high))
            };
            Roots[i] = Lerp(Roots[i], raised, HandReach(i));
        }
        // A pair shares a single target and extension limit. Carry a little
        // of its width into screen height in profile, so both paws read.
        float spacing = pet switch
        {
            Species.Bear or Species.Panda => 9.75f,
            Species.Bean => 9.2f,
            Species.Octopus or Species.Mouse or Species.Hedgehog => 6.25f,
            _ => wings ? 5.5f : 8.65f
        };
        var lateral = Transform(UnitX, BodyRotation);
        var offset = (1 - Abs(lead)) * spacing * (lateral - lateral.Z * (.8f * UnitY + .24f * UnitZ));
        Vector3 Shoulder(int i) => Transform(Roots[i], BodyRotation) - Side(i) * offset;
        var root = Lerp(Shoulder(0), Shoulder(1), .5f * (1 + lead));

        // A low catch comes out in front of the breast. Keep both pads
        // under the chin until the arms can swing around the cheeks.
        float depth = root.Z + 22 + 8 * Ease(reach.Aim.Y / 19);
        float x = reach.Aim.X * 2.36f;
        float y = (40 - reach.Aim.Y * 2.36f + ModelDepth * depth) / .9270248f;
        if (pet != Species.Octopus)
            y = Min(root.Y + (pet == Species.Bean ? -2 : 3), y);
        var target = new Vector3(x, Max(7 + Abs(offset.Y), y), depth);
        var forward = Transform(UnitZ, BodyRotation);
        target += forward * Max(0, 12 - Dot(target - root, forward));
        if (pet == Species.Bean)
        {
            var hood = Transform(Head, BodyRotation);
            // Pass around the hood while lifting. The face projects
            // forward of the seam, so a straight lift crosses the eyes.
            var crown = hood + new Vector3(18 * reach.Aim.X / 23 + spacing * lead * lateral.X, 46, 10);
            target = Lerp(target, crown, high);
            target.Z -= 4 * high * (1 - high) * 26;
        }
        else if (brace > 0)
        {
            // Meet above the crown on the far side of the skull. Keep
            // the leading pad in place as the second paw closes the gap.
            float across = reach.Aim.X / 23;
            float sideways = Sin(across * PI / 2);
            float center = (58 - 12 * Abs(lead)) * sideways + 26 * Ahead(sideways);
            var crown = new Vector3(center + spacing * lead * lateral.X,
                (small ? 86 : 97) - 10 * across * across, -10);
            target = Lerp(target, crown, brace);
            target.Z -= 4 * brace * (1 - brace) * 15;
        }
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
                var limited = origin + delta * ((span - remaining * remaining / (4 * slack)) / distance);
                target = Lerp(target, limited, HandShare(i));
            }
        }
        for (int i = 0; i < 2; i++)
        {
            if (HandReach(i) == 0) continue;
            var wind = Roots[i] + new Vector3(Side(i) * (13 - 5 * brace), 4 - 3 * brace, 17 - 11 * brace);
            var hand = Transform(target + Side(i) * offset, inv);
            var stroke = Lerp(Lerp(Feet[i], wind, reach.Lift), hand, reach.Hold);
            Feet[i] = Lerp(Feet[i], stroke, HandShare(i));
            float t = reach.Hold * HandShare(i);
            // Ease the sideways detour to rest before the second wrist
            // takes weight. Its midpoint still clears the cheek.
            float arc = 4 * t * (1 - t);
            Feet[i] += arc * arc * brace * (Side(i) * 7 * UnitX - Transform(9 * UnitZ, inv));
        }
    }
}
