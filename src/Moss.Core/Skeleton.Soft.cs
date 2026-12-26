using System.Numerics;
using static Moss.Core.Choreography;
using static System.MathF;
using static System.Numerics.Vector3;

namespace Moss.Core;

public sealed partial class Skeleton
{
    void SoftBody(Species pet, Pose pose, float time, float breath)
    {
        bool sprout = pet == Species.Bean;
        bool moving = pose.Travel == TravelMode.Ground && pose.Action is Act.Walk or Act.Run or Act.Bound;
        float weight = pose.ReducedMotion ? .15f : Ease(pose.Speed / 50);
        Vector3 lean = Head - new Vector3(0, 61, 22);
        float stretch = 1 + .014f * breath + Math.Clamp(.009f * lean.Y, -.23f, .09f);
        float air = 0;
        if (sprout && moving)
        {
            // A short compression and release precede a ballistic bounce.
            // Let the hands and the stalk trail the change in velocity.
            float u = pose.Phase / Tau;
            u -= Floor(u);
            float t = Math.Clamp((u - .21f) / .79f, 0, 1);
            float height = 12 + 15 * Ease(pose.Speed / 410);
            air = weight * height * 4 * t * (1 - t);
            stretch += weight * (.19f * Pulse(u, .12f, .27f, .64f) - .24f * Pulse(u, 0, .085f, .21f));
            pitch += weight * (.14f * Sin(pose.Phase) + .15f);
            tilt -= weight * .17f * pose.Turn;
            Ear += weight * .19f * Cos(pose.Phase);
        }
        else if (!sprout && moving)
        {
            float wave = weight * Sin(2 * pose.Phase);
            stretch += .06f * wave;
            lean.X += 4 * weight * Sin(pose.Phase);
            tilt += .11f * wave;
        }
        if (pose.Action == Act.Pounce)
        {
            float t = Math.Clamp((pose.Progress - .31f) / .37f, 0, 1);
            air = (pose.ReducedMotion ? 3 : 21) * 4 * t * (1 - t);
        }
        if (pose.Action == Act.Sniff)
            pitch -= .46f * Ease(pose.Progress * 5) * Ease((1 - pose.Progress) * 5);
        if (pose.Action == Act.Jump)
        {
            stretch += (pose.ReducedMotion ? .02f : .11f) * pose.Lift;
            if (sprout && pose.Travel == TravelMode.Hop && !pose.ReducedMotion)
            {
                stretch += .18f * Pulse(pose.Progress, .12f, .24f, .53f)
                    - .16f * Pulse(pose.Progress, 0, .09f, .16f);
                Ear += .23f * Sin(Tau * pose.Progress) * pose.Lift;
            }
        }
        if (!sprout && wall > 0 && !pose.ReducedMotion)
            stretch += .09f * wall * Sin(2 * pose.Phase);
        // Keep the volume constant as the body squashes against the ground.
        float width = 1 / Sqrt(stretch);
        Squash = new(width, stretch, width);
        float center = sprout ? 32 * stretch : 14 + 29 * stretch;
        Head = new(lean.X * .72f, center + air, lean.Z * .58f);
        Chest = Head - UnitY * (10 * stretch);
        Hip = Chest - UnitZ * 5;
        for (int i = 0; i < 4; i++)
        {
            int side = Side(i);
            Vector3 hand = Feet[i];
            var delta = hand - (i < 2 ? new Vector3(side * 11, 6, 18) : new Vector3(side * 14, 6, -13));
            Vector3 tip;
            if (sprout)
            {
                tip = Head + Squash * (i < 2 ? new Vector3(side * 15.5f, -16, 28) : new Vector3(side * 10, -19, -8));
                if (moving)
                    tip.Y -= weight * 4 * Sin(pose.Phase - .4f);
                else if (pose.Action is Act.Wave or Act.Groom)
                {
                    float hold = Ease(pose.Progress * 5) * Ease((1 - pose.Progress) * 5);
                    if (side == (pose.Direction < 0 ? -1 : 1))
                    {
                        Vector3 raised = pose.Action == Act.Wave ? new(side * 39, 12, 37) : new(side * 14, 5, 41);
                        raised += new Vector3(hand.X - side * 23, hand.Y - 44, 0) * .7f;
                        tip = Lerp(tip, Head + raised, hold);
                    }
                }
                else if (pose.Action is not (Act.Sit or Act.Lie or Act.Yawn or Act.Sleep or Act.Wake or Act.Stretch))
                    tip += delta * new Vector3(.8f, .68f, .6f);
            }
            else
            {
                tip = ArmTip(i, pose, time, weight);
                if (i < 2) tip += delta * new Vector3(.8f, .86f, .6f);
                if (i >= 2 && pose.Action == Act.Pounce) tip.Y += air;
            }
            tip.Y = Max(6, tip.Y);
            Feet[i] = Lerp(tip, hand, ContactWeight(i, pose));
        }
        if (!sprout)
            for (int i = 4; i < 8; i++)
                Tips[i] = ArmTip(i, pose, time, weight) + air * UnitY;
    }

    // Convert the paw-first array order to a walk around the mantle.
    static float ArmAngle(int i) => Side(i) * ((i / 2) switch
    {
        0 => PI / 8,
        1 => 7 * PI / 8,
        2 => 3 * PI / 8,
        _ => 5 * PI / 8
    });

    Vector3 ArmTip(int i, Pose pose, float time, float weight)
    {
        float angle = ArmAngle(i);
        Vector3 ray = new(Sin(angle), 0, Cos(angle));
        float wave = pose.ReducedMotion ? 0 : Sin(3 * time + angle);
        var tip = ray * (44 + 2 * wave - 10 * curl) + UnitY * ((i < 2 ? 16 : 9) + 2 * wave);
        if (pose.Travel == TravelMode.Ground && pose.Action is Act.Walk or Act.Run or Act.Bound or Act.Drag)
        {
            // Two short steps per stride. Adjacent arms release in sequence
            // while the weight stays on the planted tips.
            float cycle = 2 * pose.Phase / Tau + angle / Tau;
            var step = Step(cycle, .55f, 12, Stride(pose.Action) / 2);
            tip.Y = 6;
            tip += weight * step;
        }
        else if (pose.Action == Act.Dance)
            tip.Y += 15 * Max(0, Sin(4 * Tau * pose.Progress + angle));
        if (pose.Action == Act.Jump) tip.Y += 12 * pose.Lift;
        return tip;
    }

    void Tentacles(Pose pose, float time, float support)
    {
        for (int i = 0; i < 8; i++)
        {
            float angle = ArmAngle(i);
            var radial = Transform(new Vector3(Sin(angle), 0, Cos(angle)), BodyRotation);
            var tangent = Transform(new Vector3(Cos(angle), 0, -Sin(angle)), BodyRotation);
            var down = Transform(-UnitY, BodyRotation);
            if (wall > 0)
            {
                // Turn the whole arm toward the wall, including the curl of
                // the wrist, so it can peel away and reattach tip first.
                var spread = Transform(new Vector3(Sin(angle), Cos(angle), 0), BodyRotation);
                radial = Lerp(radial, spread, wall);
                tangent = Lerp(tangent, Transform(new Vector3(Cos(angle), -Sin(angle), 0), BodyRotation), wall);
                down = Lerp(down, Transform(UnitZ, BodyRotation), wall);
            }
            float bend = pose.ReducedMotion ? 0 : Sin(3 * time + angle - .8f);
            Arms[i] = Head + (16 - 4 * wall) * Squash.X * radial + (17 + 6 * wall) * Squash.Y * down;
            Tips[i] = i < 4 ? Feet[i] : Transform(Tips[i], BodyRotation) + UnitY * support;
            Tips[i].Y = Max(6, Tips[i].Y);
            Elbows[i] = Lerp(Arms[i], Tips[i], .39f) + 7 * down + (3 + 2 * bend) * tangent;
            Wrists[i] = Lerp(Arms[i], Tips[i], .84f) + (12 + 2 * bend) * down - 6 * tangent;
            if (wall > 0)
            {
                Elbows[i] += wall * (10 * radial - 14 * down);
                Wrists[i] += wall * (7 * radial - 16 * down);
            }
            Elbows[i].Y = Max(7, Elbows[i].Y);
            Wrists[i].Y = Max(6, Wrists[i].Y);
        }
    }
}
