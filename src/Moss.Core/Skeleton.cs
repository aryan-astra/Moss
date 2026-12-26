using System.Numerics;
using static Moss.Core.Choreography;
using static System.MathF;
using static System.Numerics.Vector3;

namespace Moss.Core;

/// <summary>
/// Samples an animation in model space. A sample depends only on the supplied
/// pose, so the inspector can scrub it and a slow frame cannot change it.
/// Limb order is front left, front right, rear left, rear right (left = -X).
/// </summary>
public sealed class Skeleton
{
    public Vector3 Head { get; private set; }
    public Vector3 Chest { get; private set; }
    public Vector3 Hip { get; private set; }
    public Quaternion HeadRotation { get; private set; }
    public Quaternion BodyRotation { get; private set; }
    public Vector3[] Feet { get; } = new Vector3[4];
    public Vector3[] Knees { get; } = new Vector3[4];
    public Vector3[] Roots { get; } = new Vector3[4];
    public Vector3[] Tail { get; } = new Vector3[15];
    public float Lid { get; private set; }
    public float Mouth { get; private set; }
    public float Ear { get; private set; }

    float yaw, pitch, tilt, roll, curl;
    bool wings;

    public void Solve(Species pet, Pose pose)
    {
        wings = pet is Species.Bird or Species.Duck or Species.Penguin;
        float time = pose.ReducedMotion ? 0 : pose.Time;
        float breath = Sin(2.5f * time);
        float height = pet switch
        {
            Species.Octopus or Species.Axolotl => -10,
            Species.Bean or Species.Panda or Species.Bear => -5,
            Species.Rabbit => -3,
            _ => 0
        };
        Head = new(0, 61 + height + breath, wings ? 8 : 22);
        Chest = new(0, (wings ? 39 : 35) + height + breath, wings ? 2 : 12);
        Hip = new(0, wings ? 26 : 32 + height, wings ? -4 : -15);
        for (int i = 0; i < 4; i++)
        {
            int side = Side(i);
            Feet[i] = wings && i < 2 ? new(side * 26, 24, -7) :
                i < 2 ? new(side * 11, 6, 18) : new(side * 14, 6, wings ? 4 : -13);
        }
        yaw = .45f * pose.Gaze;
        pitch = -.22f + .026f * breath;
        tilt = -.12f * pose.Gaze + .045f * Sin(1.6f * time);
        roll = curl = 0;
        Lid = Math.Clamp(pose.Blink, 0, 1);
        Ear = pose.ReducedMotion ? 0 : .35f * pose.Twitch;
        Mouth = 0;

        float p = Math.Clamp(pose.Progress, 0, 1);
        switch (pose.Action)
        {
            case Act.Walk or Act.Run or Act.Bound:
                StrideCycle(pet, pose);
                break;
            case Act.Sit:
                Sit(Ease(p / .12f), breath);
                break;
            case Act.Lie or Act.Sleep or Act.Wake or Act.Stretch:
                Rest(pose.Action, p, breath);
                break;
            case Act.Left or Act.Right or Act.Both or Act.Drag:
                Reach(pose, p, time);
                break;
            case Act.Roll or Act.Tumble:
                Fall(pose, p);
                break;
            case Act.Busy:
                yaw += .32f * Sin(3.5f * time);
                tilt += .16f * Sin(3.5f * time - .2f);
                Feet[1] += UnitY * (8 * Max(0, Sin(10.5f * time)));
                break;
            case Act.Purr:
                float rub = Ease(p / .2f) * Ease((1 - p) / .25f);
                float sway = rub * Sin(2 * Tau * p);
                Lid = Max(Lid, rub);
                pitch -= .3f * rub;
                tilt += .21f * sway;
                Head += new Vector3(5 * sway, 2 * rub, 0);
                Feet[0] += UnitY * Max(0, 7 * sway);
                Feet[1] += UnitY * Max(0, -7 * sway);
                break;
            case Act.Speak:
                Mouth = Ease(p / .22f) * Ease((1 - p) / .55f);
                pitch -= .25f * Mouth;
                Head += UnitY * (4 * Mouth);
                Ear += .14f * Sin(Tau * p);
                break;
            case Act.Dance:
                float beat = 4 * Tau * p;
                float dance = pose.ReducedMotion ? .1f : Ease(p * 12) * Ease((1 - p) * 12);
                Head += dance * new Vector3(9 * Sin(beat), 5 * Sin(2 * beat), 0);
                Chest += UnitX * (dance * 6 * Sin(beat));
                Hip -= UnitX * (dance * 4 * Sin(beat));
                tilt += dance * .3f * Sin(beat + .6f);
                for (int i = 0; i < 2; i++)
                    Feet[i] += dance * Max(0, Side(i) * Sin(beat)) * new Vector3(Side(i) * 17, 26, 13);
                break;
        }

        ResolveLimbs();
        BodyRotation = Quaternion.CreateFromYawPitchRoll(pose.Heading, 0, roll);
        HeadRotation = BodyRotation * Quaternion.CreateFromYawPitchRoll(yaw, pitch, tilt);
        Orient();
        SweepTail(pet, time, pose);
    }

    static int Side(int index) => (index & 1) == 0 ? -1 : 1;

    void StrideCycle(Species pet, Pose pose)
    {
        // Gradually synchronize diagonals for a trot, then gather each pair
        // for the airborne part of a bound. Rabbits hop even at low speed.
        float speed = pose.Speed;
        float trot = Ease((speed - 100) / 155);
        float bound = pet == Species.Rabbit ? 1 : Ease((speed - 290) / 155);
        float weight = pose.ReducedMotion ? .16f : Ease(speed / 50);
        float phase = pose.Phase;
        float rock = (wings ? 5 : 2) * Sin(phase) + 5 * pose.Turn;
        float rise = (1.55f + trot) * Sin(2 * phase - .55f);
        float arc = 6 * bound * Sin(phase - .4f);
        Head += weight * new Vector3(rock, rise + arc - 6 * trot, 6 * trot);
        Chest += weight * new Vector3(rock, rise + arc, 2 * trot);
        Hip += weight * new Vector3(-rock * .45f, rise - arc, -3 * trot);
        tilt -= weight * .036f * rock;
        pitch += weight * (.016f * arc + .12f * trot);
        Ear += weight * .07f * (rise - .45f * arc);
        if (pet == Species.Dog) Mouth = .65f * weight;

        float stance = .57f - .21f * trot - .13f * bound;
        for (int i = 0; i < 4; i++)
        {
            bool fore = i < 2;
            if (fore && wings)
            {
                float flap = 12 * Sin(2 * phase);
                Feet[i] += weight * new Vector3(Side(i) * (6 + 15 * trot), flap * trot, 6 * Sin(phase) * Side(i));
                continue;
            }

            float lag = (i & 1) * (wings ? .5f : .5f - .41f * bound);
            float u = phase / Tau + lag + (fore || wings ? 0 : .75f - .25f * trot);
            Feet[i] += weight * Step(u, stance, 9 + 6 * trot, Stride(pose.Action));
            if (wings) continue;
            Feet[i].X += weight * Side(i) * (fore ? -2 : 2) * trot;
            if (!fore)
            {
                // Pass the hind paw outside its forepaw as their paths cross.
                float pass = Ease(1 - Distance(Feet[i], Feet[i - 2]) / 21);
                Feet[i].X += Side(i) * 13 * pass;
            }
        }
    }

    static Vector3 Step(float cycle, float stance, float height, float length)
    {
        float u = cycle - Floor(cycle);
        float swing = Math.Clamp((u - stance) / (1 - stance), 0, 1);
        // The planted foot travels back at ground speed. Cubic swing
        // matches that velocity on both sides of the lifted interval.
        float forward = length * (stance * .5f - u + Ease(swing));
        float lift = Sin(PI * swing);
        return new(0, height * lift * lift, forward);
    }

    void Sit(float amount, float breath)
    {
        Hip = Lerp(Hip, new(0, 21, -10), amount);
        Chest = Lerp(Chest, new(0, 35 + breath, 4), amount);
        Head = Lerp(Head, new(0, 62 + breath, 8), amount);
        for (int i = 0; i < 4; i++)
            Feet[i] = Lerp(Feet[i], i >= 2 ? new(Side(i) * 19, 6, 0)
                : wings ? new(Side(i) * 25, 20, -4) : new(Side(i) * 9, 6, 14), amount);
        curl = amount;
    }

    void Rest(Act action, float p, float breath)
    {
        if (action == Act.Stretch)
        {
            Sit(1 - Ease(p / .2f), breath);
            float bow = Ease((p - .16f) / .31f) * Ease((1 - p) / .32f);
            Hip = Lerp(Hip, new(0, 40, -17), bow);
            Chest = Lerp(Chest, new(0, 19, 14), bow);
            Head = Lerp(Head, new(0, 34, 33), bow);
            for (int i = 0; i < 2; i++)
                Feet[i] = Lerp(Feet[i], new(Side(i) * 14, 6, 48), bow);
            Lid = Max(Lid, bow);
            pitch += .25f * bow;
            Mouth = bow * Ease((.7f - p) / .2f);
            return;
        }
        float low = action switch
        {
            Act.Lie => Ease(p / .11f),
            Act.Wake => Ease((1 - p) / .6f),
            _ => 1
        };
        float tuck = action switch
        {
            Act.Sleep => Ease(p / .1f),
            Act.Wake => 1 - Ease(p / .4f),
            _ => 0
        };
        Hip = Lerp(Hip, new(-10 * tuck, 21, -12), low);
        Chest = Lerp(Chest, new(6 * tuck, 20 + breath, 10), low);
        Head = Lerp(Head, new(16 * tuck, 38 + .65f * breath - 9 * tuck, 28 - 15 * tuck), low);
        for (int i = 0; i < 4; i++)
        {
            int side = Side(i);
            Vector3 folded = i < 2 ? new(side * 12 + 8 * tuck, 6, 37 - 14 * tuck)
                : new(side * 18 - 10 * tuck, 6, -6);
            Feet[i] = Lerp(Feet[i], folded, low);
        }
        curl = low;
        yaw = yaw * (1 - tuck) - .62f * tuck;
        tilt += .34f * tuck;
        pitch += .32f * tuck;
        Lid = Max(Lid, tuck);
        if (action == Act.Wake)
        {
            Mouth = Ease(p * 3) * Ease((1 - p) * 2);
            pitch -= .32f * Mouth;
        }
    }

    void Reach(Pose pose, float p, float time)
    {
        bool drag = pose.Action == Act.Drag;
        int side = pose.Action == Act.Left ? -1 : pose.Action == Act.Right ? 1 : 0;
        float up = drag ? 0 : Ease(p / .125f) * (1 - Ease((p - .125f) / .125f));
        float hit = drag ? 1 : Ease((p - .125f) / .125f) * Ease((.95f - p) / .4f);
        Chest = Lerp(Chest, new(side * 4, 29, 25), hit);
        Head = Lerp(Head, new(side * 5, 54, 34), hit) + UnitY * (3 * up);
        Hip += new Vector3(-4 * side * hit, 3 * hit, 7 * hit);
        pitch += .29f * hit;
        tilt -= side * .19f * up;
        for (int i = 0; i < 2; i++)
        {
            int s = Side(i);
            if (side != 0 && side != s) continue;
            Feet[i] = Lerp(Feet[i], new(s * 21, 37, 34), up);
            Feet[i] = Lerp(Feet[i], new(s * (side == 0 ? 7 : 12), 11, 55), hit);
        }
        if (drag)
        {
            Hip += UnitX * (3 * Sin(7 * time));
            float weight = pose.ReducedMotion ? .16f : Ease(pose.Speed / 50);
            for (int i = 2; i < 4; i++)
                Feet[i] += weight * Step(pose.Phase / Tau + (i - 2) * .5f, .5f, 8, Stride(Act.Drag));
        }
    }

    void Fall(Pose pose, float p)
    {
        if (pose.ReducedMotion) return;
        int sign = pose.Direction < 0 ? -1 : 1;
        float fold = Ease(p * 6) * Ease((1 - p) * 5);
        if (pose.Action == Act.Roll)
            roll = -sign * Tau * Ease(p);
        else
        {
            // Tip over, linger on one side, then bounce back to standing.
            roll = -sign * (1.74f * Ease(p * 3) * Ease((.84f - p) * 3) - .18f * Sin(PI * Ease((p - .8f) * 5)));
            Mouth = fold * .65f;
        }
        Head = Lerp(Head, new(0, 41, 28), fold);
        Chest = Lerp(Chest, new(0, 27, 9), fold);
        Hip = Lerp(Hip, new(0, 25, -11), fold);
        for (int i = 0; i < 4; i++)
            Feet[i] = Lerp(Feet[i], new(Side(i) * 16, 10, i < 2 ? 28 : -3), fold);
        Lid = Max(Lid, fold);
        curl = fold;
    }

    void ResolveLimbs()
    {
        for (int i = 0; i < 4; i++)
        {
            int side = (i & 1) == 0 ? -1 : 1;
            bool fore = i < 2;
            Roots[i] = fore ? Chest + new Vector3(side * (wings ? 16 : 12), -2, 2)
                : Hip + new Vector3(side * 12, -2, 0);
            Vector3 span = Feet[i] - Roots[i];
            Vector3 pole = new(side * .45f, 0, fore ? -1 : 1);
            // Project the elbow / stifle away from the line of the leg.
            // Let the limb straighten near full reach instead of inverting.
            float d2 = span.LengthSquared();
            pole -= span * (Dot(span, pole) / Max(.01f, d2));
            float bend = .34f * Sqrt(Max(0, (fore ? 1024 : 900) - d2));
            Knees[i] = Lerp(Roots[i], Feet[i], .5f) + pole * bend;
            Knees[i].Y = Max(6, Knees[i].Y);
        }
    }

    void Orient()
    {
        Head = Transform(Head, BodyRotation);
        Chest = Transform(Chest, BodyRotation);
        Hip = Transform(Hip, BodyRotation);
        for (int i = 0; i < 4; i++)
        {
            Roots[i] = Transform(Roots[i], BodyRotation);
            Knees[i] = Transform(Knees[i], BodyRotation);
            Feet[i] = Transform(Feet[i], BodyRotation);
        }
        if (roll == 0) return;
        // Support the entire rolling animal on its lowest contact.
        float height = Min(Head.Y - 28, Min(Chest.Y - 20, Hip.Y - 21));
        for (int i = 0; i < 4; i++)
            height = Min(height, Min(Feet[i].Y, Knees[i].Y) - 6);
        Head -= UnitY * height;
        Chest -= UnitY * height;
        Hip -= UnitY * height;
        for (int i = 0; i < 4; i++)
        {
            Roots[i].Y -= height;
            Knees[i].Y -= height;
            Feet[i].Y -= height;
        }
    }

    void SweepTail(Species pet, float time, Pose pose)
    {
        // Integrate directions along the chain. A travelling bend trails the
        // hips, with a hooked tip when standing and a low wrap during rest.
        bool dog = pet == Species.Dog;
        float run = Ease(pose.Speed / 390);
        float pace = dog ? 11 : 1.9f;
        float step = dog ? 3.55f : 5;
        Tail[0] = Hip + Transform(new Vector3(-10 * curl, 3 - 8 * curl, -12), BodyRotation);
        for (int i = 1; i < Tail.Length; i++)
        {
            float u = (i - .5f) / (Tail.Length - 1);
            float wag = Sin(pace * time - 1.9f * u);
            float angle = dog ? .75f * wag : -1.15f + .19f * wag;
            angle = angle * (1 - run) + run * (-.42f + .29f * wag - .6f * pose.Turn);
            float lift = .08f + (dog ? 1.25f : 2.65f) * u * u + .13f * wag;
            lift *= 1 - .46f * run;
            angle += curl * (-1.23f - 3.26f * u - .12f * u * wag - angle);
            lift += curl * (-.51f * (1 - Ease(u * 1.8f)) - lift);
            var axis = new Vector3(Sin(angle) * Cos(lift), Sin(lift), -Cos(angle) * Cos(lift));
            var delta = Transform(axis, BodyRotation) * step;
            Tail[i] = Tail[i - 1] + delta;
            Tail[i].Y = Max(6, Tail[i].Y);
        }
    }
}
