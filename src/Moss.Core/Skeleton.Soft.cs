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
        bool moving = pose.Action is Act.Walk or Act.Run or Act.Bound ||
            pose.TravelWeight > .01f && pose.Action is Act.Idle or Act.Sniff;
        float weight = pose.ReducedMotion ? .15f : pose.TravelWeight >= 0 ? pose.TravelWeight : Ease(pose.Speed / 50);
        Vector3 lean = Head - new Vector3(0, 61, 22);
        float stretch = 1 + .014f * breath + Math.Clamp(.009f * lean.Y, -.23f, .09f);
        float rest = sprout && pose.Action == Act.Lie ? curl : 0;
        if (rest > 0)
        {
            // Lower the hood onto its rim for a deliberate lie-down.
            float inhale = Sin(1.55f * time);
            stretch += rest * (.875f + .026f * inhale - stretch);
            lean = Lerp(lean, new Vector3(0, 0, 4), rest);
            yaw *= 1 - rest;
            pitch += rest * (-.245f - .016f * inhale - .25f * Mouth - pitch);
            tilt += rest * (.065f + .012f * inhale - tilt);
        }
        float air = 0;
        if (sprout && moving)
        {
            // A short compression and release precede a ballistic bounce.
            // Let the hands and the stalk trail the change in velocity.
            float u = pose.Phase / MathF.Tau;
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
            // Start from the same paddle stroke on both sides of a grip
            // transition. Grip blends the arm tips and head separately.
            float paddle = weight * (1 - wall);
            float wave = paddle * Sin(2 * pose.Phase);
            stretch += .05f * wave;
            lean.X += 3 * weight * Sin(pose.Phase);
            tilt += .08f * wave;
            pitch -= .10f * paddle;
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
                Ear += .23f * Sin(MathF.Tau * pose.Progress) * pose.Lift;
            }
        }
        if (!sprout && wall > 0 && !pose.ReducedMotion)
            stretch += .035f * wall * Sin(2 * pose.Phase);
        // Keep the volume constant as the body squashes against the ground.
        float width = 1 / Sqrt(stretch);
        Squash = new(width, stretch, width);
        float center = sprout ? 32 * stretch : 11 + 29 * stretch;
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
                if (Doze > 0 || rest > 0 && i < 2)
                {
                    // Let the hood breathe above the planted palms.
                    var tucked = i < 2 ? new Vector3(17 * side, 7.2f, Head.Z + 27)
                        : new Vector3(10 * side, 6, Head.Z - 8);
                    tip = Lerp(tip, tucked, Max(Doze, rest));
                }
                else if (moving)
                    tip.Y -= weight * 4 * Sin(pose.Phase - .4f);
                else if (pose.Action == Act.Pat && i < 2)
                    tip = Lerp(tip, Head + new Vector3(side * 19, -9, 32), Blush);
                else if (pose.Action == Act.Groom)
                {
                    float hold = Ease(pose.Progress * 5) * Ease((1 - pose.Progress) * 5);
                    if (side == (pose.Direction < 0 ? -1 : 1))
                    {
                        Vector3 raised = new(side * 14, 5, 41);
                        raised += new Vector3(hand.X - side * 23, hand.Y - 44, 0) * .7f;
                        tip = Lerp(tip, Head + raised, hold);
                    }
                }
                else if (pose.Action is not (Act.Sit or Act.Wave or Act.Lie or Act.Yawn or Act.Sleep or Act.Wake or Act.Stretch))
                    tip += delta * new Vector3(.8f, .68f, .6f);
            }
            else
            {
                tip = ArmTip(i, pose, time, weight);
                if (i < 2)
                {
                    if (pose.Action == Act.Pat)
                        tip = Lerp(tip, Head + new Vector3(side * 20, -11, 23), Blush);
                    else
                        tip += delta * new Vector3(.65f, .70f, .51f);
                }
                if (i >= 2 && pose.Action == Act.Pounce) tip.Y += air;
            }
            tip.Y = Max(6, tip.Y);
            Feet[i] = Lerp(tip, hand, ContactWeight(i, pose));
        }
        if (!sprout)
            for (int i = 4; i < 8; i++)
                Tips[i] = ArmTip(i, pose, time, weight) + air * UnitY;
    }

    void WaveBean(int paw, float sweep, float lift)
    {
        // Unfold around the cheek, then rock the paw from the wrist.
        // A shallow depth keeps the raised palm visible in three-quarter view.
        int side = Side(paw);
        var raised = new Vector3(side * (49 - 6 * sweep), 25 + 5 * sweep, 12);
        Feet[paw] = Lerp(Feet[paw], Head + raised, lift)
            + Sin(PI * lift) * new Vector3(side * 8, -3, 5);
        Roots[paw] = Lerp(Roots[paw], Head + new Vector3(side * 27, -4, 12), lift);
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
        float wave = pose.ReducedMotion ? 0 : (1 - Doze) * Sin(3 * time + angle);
        var tip = ray * (30 + 1.4f * wave - 5 * curl) + UnitY * ((i < 2 ? 16 : 10) + 1.6f * wave);
        tip.Y += Doze * (6 - tip.Y);
        if (pose.Action is Act.Walk or Act.Run or Act.Bound or Act.Drag ||
            pose.TravelWeight > .01f && pose.Action is Act.Idle or Act.Sniff)
        {
            // A low ripple passes under the mantle. The short curls paddle
            // in sequence without splaying out as the cursor accelerates.
            var step = Step((pose.Phase + angle) / MathF.Tau, .55f, 8, 18);
            float paddle = pose.Action == Act.Drag ? weight * (1 - Abs(lead)) : weight;
            tip += paddle * (step + UnitY * (6 - tip.Y));
        }
        else if (pose.Action == Act.Dance)
            tip.Y += 10 * Max(0, Sin(4 * MathF.Tau * pose.Progress + angle));
        if (pose.Action == Act.Jump) tip.Y += 12 * pose.Lift;
        return tip;
    }

    // The front and side pairs trade short holds, leaving the back pair
    // and the remaining curls tucked under the body. The wall is 33 units
    // away and a full stroke advances 53 units in screen space.
    void Grip(Pose pose)
    {
        float phase = pose.ReducedMotion ? 0 : pose.Phase;
        int side = pose.Direction < 0 ? -1 : 1;
        float tug = Sin(2 * phase);
        Vector3 raised = new(0, 43 + 2 * tug, -4 + tug);
        Head = Lerp(Head, raised, wall);
        Chest = Lerp(Chest, raised - 10 * UnitY, wall);
        Hip = Chest - 5 * UnitZ;
        yaw += wall * (-pose.Heading - .14f * side - yaw);
        pitch -= wall * .13f;
        tilt += wall * (.09f * side + .07f * Sin(phase));
        var local = Quaternion.CreateFromAxisAngle(UnitY, -pose.Heading);
        for (int i = 0; i < 8; i++)
        {
            float a = ArmAngle(i);
            float bob = pose.ReducedMotion ? 0 : Sin(phase + a);
            var tucked = Head + new Vector3(23 * Sin(a), -23 + 2 * bob, 23 * Cos(a));
            float hold = Grasp(i, pose, out float u);
            float y = (i < 2 ? 42 : 25) + (.15f - u) * 53 / .927f;
            // Even the far arm curls around the near lip, leaving its pad
            // visible beside the cheek as the other arm lets go.
            var grip = Transform(new Vector3(27 * side, y, 17 - side * Side(i) * 3), local);
            var tip = Lerp(tucked, grip, hold);
            if (i < 4) Feet[i] = Lerp(Feet[i], tip, wall);
            else Tips[i] = Lerp(Tips[i], tip, wall);
        }
    }

    static float Grasp(int i, in Pose pose, out float u)
    {
        float phase = pose.ReducedMotion ? 0 : pose.Phase;
        u = phase / MathF.Tau + (i & 1) * .5f + (i >= 4 ? .25f : 0);
        const float reach = .16f;
        u -= Floor(u + reach);
        if (i is not (0 or 1 or 4 or 5)) return 0;
        // On quick cursor chases the pads trail in short swimming strokes.
        // A planned wall climb keeps its full .30-cycle stationary hold.
        float extension = 1 - .8f * Ease((pose.Speed - 250) / 400);
        return extension * Ease(1 + u / reach) * Ease(1 + (.30f - u) / reach);
    }

    void Tentacles(Pose pose, float time, float support)
    {
        for (int i = 0; i < 8; i++)
        {
            float angle = ArmAngle(i);
            var radial = Transform(new Vector3(Sin(angle), 0, Cos(angle)), BodyRotation);
            var tangent = Transform(new Vector3(Cos(angle), 0, -Sin(angle)), BodyRotation);
            var down = Transform(-UnitY, BodyRotation);
            float bend = pose.ReducedMotion ? 0 : (1 - Doze) * Sin(3 * time + angle - .8f);
            Arms[i] = Head + 14 * Squash.X * radial + 17 * Squash.Y * down;
            Tips[i] = i < 4 ? Feet[i] : Transform(Tips[i], BodyRotation) + UnitY * support;
            Tips[i].Y = Max(6, Tips[i].Y);
            Elbows[i] = Lerp(Arms[i], Tips[i], .42f) + 6 * down + 2 * bend * tangent;
            Wrists[i] = Lerp(Arms[i], Tips[i], .83f) + (9 + bend) * down - 4 * tangent + 3 * radial;
            float stroke = HandReach(i);
            if (stroke > 0)
            {
                // One unbroken curve from mantle to suction cup. The
                // returning curl opens as the tip gets farther away.
                Arms[i] = Lerp(Arms[i], Roots[i], stroke);
                var delta = Tips[i] - Arms[i];
                float slack = 1 - Ease(delta.Length() / 75);
                float high = Ease((-reach.Aim.Y - 4) / 14);
                var bow = (10 + 14 * slack) * radial + UnitZ * 12;
                bow = Lerp(bow, Side(i) * 28 * UnitX - 5 * UnitY, high);
                Elbows[i] = Lerp(Elbows[i], Arms[i] + .42f * delta + bow, stroke);
                var hook = Side(i) * (6 + 6 * slack + 11 * high) * UnitX + UnitZ * 5;
                Wrists[i] = Lerp(Wrists[i], Arms[i] + .86f * delta + hook, stroke);
            }
            if (wall > 0)
            {
                float reach = wall * Grasp(i, pose, out _);
                var side = (pose.Direction < 0 ? -1 : 1) * UnitX;
                var wrist = Tips[i] - 3 * side - 8 * UnitY;
                Elbows[i] = Lerp(Elbows[i], Lerp(Arms[i], wrist, .6f) - 4 * UnitY, reach);
                Wrists[i] = Lerp(Wrists[i], wrist, reach);
            }
            Elbows[i].Y = Max(7, Elbows[i].Y);
            Wrists[i].Y = Max(6, Wrists[i].Y);
        }
    }
}
