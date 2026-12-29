using System.Numerics;
using Moss.Core;
using static System.MathF;
using static System.Numerics.Vector3;

namespace Moss.Windows;

internal sealed partial class Canvas3D
{
    void Robot(Skeleton rig, Pose pose)
    {
        const int red = 0xe33943, lacquer = 0x8d1939, brass = 0xffbf44;
        const int ink = 0x181933 | Enamel, chrome = 0xf8fdff, ivory = 0xfff4da;
        var q = rig.HeadRotation;
        var s = rig.Squash * new Vector3(.93f, 1, .91f);
        // Duck under an overhead catch without moving the contact points.
        float hover = Min(rig.HandReach(0), rig.HandReach(1));
        float clearance = Choreography.Ease((Min(rig.Feet[0].Y, rig.Feet[1].Y) - rig.Head.Y) / 36);
        float suspension = 8 - 5 * rig.Seat - 3 * rig.Doze - 13 * hover * clearance;
        var center = rig.Head + Transform(UnitY * suspension, rig.BodyRotation);
        int shell = dye.Fur;
        int shade = Blend(shell, dye.Stripe, .62f);
        int edge = Blend(shell, chrome, .63f);
        Vector3 At(float x, float y, float z) => center + Transform(new Vector3(x, y, z) * s, q);
        void Part(float x, float y, float z, float rx, float ry, float rz, int color) =>
            Oval(At(x, y, z), new Vector3(rx, ry, rz) * s, q, color);

        Shadow(rig.Hip, 39, .28f);
        Oval(At(0, 9, 0), new Vector3(36, 20, 26) * s, q, shell, Mark.PlainHead);
        // The lower rim runs all the way around the casing. A dark reveal
        // between its two lips is visible even in a rear three-quarter turn.
        Part(0, -5, 0, 34, 9, 24, shade);
        Part(0, -12, 0, Shirt ? 29 : 14, Shirt ? 9 : 5, Shirt ? 21 : 13, dye.Stripe);
        Part(0, -4, 0, 36, 5, 26, dye.Stripe);
        Part(0, -6.4f, 0, 36, 4, 26, edge);
        Part(0, 0, 0, 36, 6.7f, 26.5f, shell);

        // F1 balances on a short jet while both boots are busy. The nozzle
        // tilts with the housing, but the thrust still points at the floor.
        if (hover > 0)
        {
            var nozzle = At(0, -16, 0);
            float length = hover * (12 + 8 * clearance + (pose.ReducedMotion ? 0 : 2 * Sin(19 * pose.Time)));
            Stroke(nozzle, nozzle - UnitY * length, 7 * hover, .75f * hover, 0x3fc4ff | Shine);
            var core = nozzle + Toward * (3 * hover);
            Stroke(core, core - UnitY * (.76f * length), 5 * hover, .6f * hover, 0xdbffff | Shine);
        }

        for (int i = -1; i <= 1; i++)
        {
            float z = i == 0 ? -26 : -25.6f;
            Stroke(At(-8, 10 + 4 * i, z), At(8, 10 + 4 * i, z), 1.18f, 1.18f, dye.Stripe);
        }

        float beat = pose.ReducedMotion || !float.IsFinite(pose.Beat) ? 0 : Math.Clamp(pose.Beat, 0, 1);
        int lamp = earInk < 0 ? red : earInk;
        Part(0, 27, 0, 16, 3, 13, dye.Stripe);
        Part(0, 28.4f, 0, 15, 2.5f, 12, edge);
        Part(0, 29, 0, 12 * earScale, 7.8f * earScale, 10 * earScale,
            Blend(Blend(lamp, lacquer, rig.Doze * .78f), 0xffdd86, .72f * beat));
        Part(-4 * earScale, 29 + 5 * earScale, 6 * earScale,
            3.1f * earScale, 1.3f, 1.3f, Blend(0xffffff, lamp, .66f * rig.Doze) | Shine);

        float stride = pose.TravelWeight >= 0 ? pose.TravelWeight : Choreography.Ease(pose.Speed / 50);
        if (pose.ReducedMotion || pose.Action is not (Act.Walk or Act.Run or Act.Bound or Act.Idle))
            stride = 0;
        for (int side = -1; side <= 1; side += 2)
        {
            Lens(side);
            Leg(side);
        }
        float mouth = rig.Mouth;
        if (mouth > .08f)
        {
            Part(0, -6.2f, 26.5f, 5.3f, 1 + mouth * 3.4f, 1.85f, ink);
            Part(0, -6.7f - 1.5f * mouth, 28, 3.2f, 1.6f * mouth, .63f, 0xff828e);
        }
        else
            for (int side = -1; side <= 1; side += 2)
            {
                var corner = At(side * 3.1f, -6.6f, 26.9f);
                Stroke(At(0, -7.1f, 26.9f), corner, 1.12f, 1.06f, ink);
                Stroke(corner, At(side * 5.1f, -4.8f, 26.6f), 1.06f, .84f, ink);
            }
        Neckwear(rig);

        void Lens(int side)
        {
            float x = side * 15.3f;
            float open = 1 - rig.Lid;
            float eye = 1 + .45f * (eyeScale - 1);
            Part(x, 10, 19, 15.2f, 15.5f, 12, dye.Stripe);
            Part(x, 10, 21, 14.5f, 14.8f, 12, edge);
            Part(x, 10, 24, 13, 13.4f, 10, dye.Stripe);
            if (open < .14f)
            {
                float arc = pose.Action is Act.Purr or Act.Pat or Act.Groom ? 2 : -2;
                for (int i = -1; i <= 1; i += 2)
                    Stroke(At(x, 10 + arc, 34), At(x + i * 7, 10, 32.4f), 1.35f, 1.04f, ink);
                return;
            }
            Part(x, 10, 27, 10.9f * eye, 11 * eye * open, 8.5f, chrome | Solid);
            float look = 3 * Math.Clamp(pose.Gaze + rig.Focus.X, -1, 1) - side * 1.35f;
            float rise = -2.3f * rig.Focus.Y;
            if (pose.Action == Act.Dizzy && !pose.ReducedMotion)
            {
                float spin = 3 * MathF.Tau * pose.Progress;
                look += 3 * Sin(spin);
                rise += 3 * Cos(spin);
            }
            float cx = x + look, cy = 10 + (rise + .65f) * open;
            float r = (anime ? 8.5f : 7.8f) * eyeScale;
            Part(cx, cy, 33.8f, r, r * open, 3.4f, ink);
            Part(cx, cy, 34.8f, .89f * r, .91f * r * open, 3.2f, dye.Iris | Enamel);
            Part(cx, cy + .55f * open, 36, .68f * r, .72f * r * open, 3, ink);
            Part(cx - .28f * r, cy + .38f * r * open, 38.7f, 2.2f, 2.2f * open, 1, 0xffffff | Shine);
            Part(cx + .38f * r, cy - .34f * r * open, 38.5f, .92f, .92f * open, .63f, chrome | Shine);
        }

        void Leg(int side)
        {
            int index = side < 0 ? 0 : 1;
            var body = rig.BodyRotation;
            var hand = rig.Feet[index];
            float reach = rig.HandReach(index);
            if (side == (pose.Direction < 0 ? -1 : 1))
                reach = pose.Action switch
                {
                    Act.Wave => Choreography.Ease((hand.Y - rig.Head.Y + 16) / 30),
                    Act.Groom or Act.Kick or Act.Build => Choreography.Ease(pose.Progress * 5)
                        * Choreography.Ease((1 - pose.Progress) * 5),
                    _ => reach
                };

            // The sprout rig rests its hands on its chest. Spread the boots
            // onto the floor, then give each active limb back its exact tip
            // as it catches the cursor, a prop or the edge of the screen.
            float phase = pose.Phase + (side < 0 ? PI : 0);
            float lift = Max(0, Sin(phase));
            var step = new Vector3(side * (33 - 5 * rig.Seat - 3 * rig.Doze), 8 + 13 * lift * lift * stride,
                9 - 16 * Cos(phase) * stride);
            var planted = Transform(step, body) + new Vector3(rig.Head.X, 0, rig.Head.Z);
            if (pose.Action is Act.Roll or Act.Tumble or Act.Dance or Act.Jump or Act.Pounce or Act.Busy or Act.Pat)
                planted = hand + Transform(new Vector3(side * 17, -8, -18), body);
            planted.Y = Max(8, planted.Y);
            if (pose.Travel is TravelMode.Climb or TravelMode.Scramble or TravelMode.Grip)
                reach = Max(reach, Choreography.Ease(pose.Lift));
            var foot = Lerp(planted, hand, reach);
            Shadow(foot, 16, .32f);

            var hip = At(side * 35, 6, 5);
            var outside = Transform(UnitX * side, body);
            var forward = Transform(UnitZ, body);
            var knee = Lerp(hip, foot, .47f) + outside * (8 + 4 * reach)
                - forward * (4 - 7 * reach);
            var ankle = foot + Transform(new Vector3(0, 5, -3), body) * (1 - reach);
            Stroke(hip, knee, 4.1f, 3.8f, lacquer);
            Stroke(hip, Lerp(hip, knee, .68f), 4.5f, 4.1f, red);
            Stroke(knee, ankle, 3.2f, 3.2f, shade);
            Stroke(knee, Lerp(knee, ankle, .65f), 4, 3.8f, red);
            Hinge(hip, q, 8.1f);
            Hinge(knee, body, 5.9f);
            if (mittens)
            {
                Mitten(knee, foot, 10.6f);
                return;
            }
            // Turn the sole out as this boot becomes a waving hand.
            float raised = reach * Choreography.Ease((foot.Y - rig.Head.Y + 8) / 20);
            var boot = body * Quaternion.CreateFromYawPitchRoll(.14f * side, -1.79f * raised - .28f * lift * stride, 0);
            Vector3 Shoe(float y, float z) => foot + Transform(new Vector3(0, y, z), boot);
            Oval(Shoe(-4.7f, 1), new(11.3f, 3.65f, 14.3f), boot, dye.Stripe);
            if (raised > 0)
            {
                Oval(Shoe(-7.4f, 1), new(8.1f, 1.6f, 9.7f), boot, brass);
                Oval(Shoe(-8.5f, 1), new(6.2f, 1.3f, 7.3f), boot, lacquer);
                Oval(Shoe(-9.3f, 1), new(4.7f, 1.3f, 5.5f), boot, red);
            }
            Oval(Shoe(-3.1f, 1), new(11.7f, 3.8f, 14.6f), boot, brass);
            Oval(Shoe(2, -3), new(10.5f, 9, 10.7f), boot, brass);
            Oval(Shoe(.6f, 4.4f), new(11.3f, 8.5f, 11.5f), boot, ivory);
            Oval(Shoe(7.9f, -3.7f), new(9.4f, 4.6f, 8.6f), boot, edge);
        }

        void Hinge(Vector3 pivot, Quaternion rotation, float radius)
        {
            var axle = Transform(UnitZ * radius, rotation);
            Oval(pivot, new(radius), rotation, lacquer);
            Oval(pivot + axle * .23f, new(.95f * radius), rotation, red);
            Oval(pivot + axle * 1.02f, new(.55f * radius), rotation, dye.Stripe);
            Oval(pivot + axle * 1.18f, new(.43f * radius), rotation, brass);
        }
    }
}
