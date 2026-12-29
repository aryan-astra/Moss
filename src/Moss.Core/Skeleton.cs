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
public sealed partial class Skeleton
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
    public Vector3 Squash { get; private set; } = One;

    // Inky's eight arms, from the mantle to the curled tips. The first four
    // tips double as the usual paw targets for cursor and prop interactions.
    public Vector3[] Arms { get; } = new Vector3[8];
    public Vector3[] Elbows { get; } = new Vector3[8];
    public Vector3[] Wrists { get; } = new Vector3[8];
    public Vector3[] Tips { get; } = new Vector3[8];
    public float Lid { get; private set; }
    public float Mouth { get; private set; }
    public float Ear { get; private set; }
    public float Flight { get; private set; }
    internal float Seat { get; private set; }
    internal float Doze { get; private set; }
    public float Blush { get; private set; }

    float yaw, pitch, tilt, roll, curl, wingBend, contact, wall;
    bool wings, shortTentacles;

    public void Solve(Species pet, Pose pose, string? breed = null)
    {
        if (pose.StrideDistance > 0 && pose.Travel == TravelMode.Ground)
        {
            // The heading supplied by the desktop is measured on screen.
            // Rotate the model on its floor so the projected paws advance
            // in that direction. A Studio turn already uses model angles.
            pose = pose with { Heading = Atan2(ModelDepth * Sin(pose.Heading), Cos(pose.Heading)) };
        }
        shortTentacles = breed is "axolotl" or "hermit";
        wings = pet is Species.Bird or Species.Finch or Species.Duck or Species.Aviator or Species.Penguin;
        float time = pose.ReducedMotion ? 0 : pose.Time;
        Doze = pose.Doze;
        float breath = Sin((pet switch
        {
            Species.Mouse or Species.Finch => 4.8f,
            Species.Dog or Species.Rabbit => 3.5f,
            Species.Panda or Species.Bear => 1.85f,
            _ => 2.5f
        }) * time);
        if (Doze > 0) breath += Doze * (.85f * Sin(1.55f * time) - breath);
        float height = pet switch
        {
            Species.Panda or Species.Bear => -5,
            Species.Rabbit => -3,
            Species.Cat or Species.BlackCat => -5,
            Species.Fox => 2,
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
        roll = curl = wingBend = contact = wall = lead = Flight = Seat = 0;
        reach = default;
        Squash = One;
        Lid = Math.Clamp(pose.Blink, 0, 1);
        Ear = pose.ReducedMotion ? 0 : .35f * pose.Twitch;
        Mouth = Blush = 0;

        float p = Math.Clamp(pose.Progress, 0, 1);
        switch (pose.Action)
        {
            case Act.Idle:
                if (!pose.ReducedMotion) Idle(pet, time);
                if (pose.TravelWeight > .01f && !pose.ReducedMotion)
                {
                    if (wings) Waddle(pet, pose);
                    else if (pet == Species.Rabbit) Hop(pose);
                    else if (pet is not (Species.Bean or Species.Octopus)) StrideCycle(pet, pose);
                }
                break;
            case Act.Walk or Act.Run or Act.Bound:
                if (pose.Travel is TravelMode.Climb or TravelMode.Scramble or TravelMode.Grip)
                    wall = Ease(pose.Lift);
                else if (pose.Travel == TravelMode.Fly && wings)
                    Fly(pet, Ease(pose.Lift), pose.Phase, true, pose.ReducedMotion);
                else if (pet == Species.Rabbit) Hop(pose);
                else if (wings) Waddle(pet, pose);
                else if (pet is not (Species.Bean or Species.Octopus)) StrideCycle(pet, pose);
                break;
            case Act.Sit:
                Sit(pose.Seated >= 0 ? pose.Seated : Ease(p / .12f), breath);
                break;
            case Act.Sleep or Act.Wake:
                float seat = pose.Action == Act.Sleep ? 1 : 1 - Ease(p);
                Sit(pose.Seated >= 0 ? pose.Seated : seat, breath);
                if (pose.Action == Act.Wake)
                {
                    Mouth = Ease(p * 3) * Ease((1 - p) * 2);
                    pitch -= .32f * Mouth;
                }
                break;
            case Act.Lie or Act.Stretch:
                Rest(pose.Action, p, breath);
                break;
            case Act.Left or Act.Right or Act.Both or Act.Drag:
                Reach(pet, pose, p, time);
                break;
            case Act.Roll or Act.Tumble:
                Fall(pose, p);
                break;
            case Act.Pat:
                Pat(pet, pose, p);
                break;
            case Act.Dizzy:
                Dizzy(pet, pose, p);
                break;
            case Act.Groom or Act.Sniff or Act.Wave or Act.Pounce or Act.Yawn
                or Act.Shake or Act.Build or Act.Jump or Act.Land or Act.Kick:
                Gesture(pose, p, breath);
                break;
            case Act.Busy:
                yaw += .32f * Sin(3.5f * time);
                tilt += .16f * Sin(3.5f * time - .2f);
                Feet[1] += UnitY * (8 * Max(0, Sin(10.5f * time)));
                break;
            case Act.Purr:
                float rub = Ease(p / .2f) * Ease((1 - p) / .25f);
                float sway = rub * Sin(2 * MathF.Tau * p);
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
                // The chin follows the small breath into a greeting. Keep
                // the feet planted while the weight moves over the wrists.
                float greet = pose.ReducedMotion ? 0 : Ease(p / .32f) * Ease((1 - p) / .45f);
                Chest += new Vector3(0, 1, 3) * greet;
                Head += UnitY * (4 * Mouth) + UnitZ * (4 * greet);
                Ear += .14f * Sin(MathF.Tau * p);
                break;
            case Act.Dance:
                float beat = 4 * MathF.Tau * p;
                float dance = pose.ReducedMotion ? .1f : Ease(p * 12) * Ease((1 - p) * 12);
                Head += dance * new Vector3(9 * Sin(beat), 5 * Sin(2 * beat), 0);
                Chest += UnitX * (dance * 6 * Sin(beat));
                Hip -= UnitX * (dance * 4 * Sin(beat));
                tilt += dance * .3f * Sin(beat + .6f);
                for (int i = 0; i < 2; i++)
                    Feet[i] += dance * Max(0, Side(i) * Sin(beat)) * new Vector3(Side(i) * 17, 26, 13);
                break;
        }

        // Unfold from the current seat when the cursor starts moving.
        // A grip can interrupt the rise without teleporting the shoulders.
        if (pose.Seated > 0 && pose.Action is Act.Idle or Act.Left or Act.Right or Act.Both
            or Act.Drag or Act.Walk or Act.Run or Act.Bound)
            Sit(pose.Seated, breath);
        if (Seat > 0 && pet is Species.Cat or Species.BlackCat)
        {
            Hip += new Vector3(0, -3, -2) * Seat;
            Chest += new Vector3(0, -2, 1) * Seat;
            for (int i = 0; i < 4; i++)
            {
                float x = i < 2 ? 7.1f : 13.4f;
                Feet[i].X += Seat * (Side(i) * x - Feet[i].X);
            }
        }
        if (pose.Lift > 0 && pose.Action == Act.Jump) Tuck(pet, pose);
        if (pose.Beat > 0 && !pose.ReducedMotion && pose.Action is Act.Idle or Act.Sit or Act.Busy
            or Act.Dance or Act.Walk or Act.Run or Act.Bound)
            Listen(pet, pose);
        if (Doze > 0)
        {
            // Nod from the neck after sitting, leaving the paws planted.
            // Moss's face is low in the hood, just above the palms.
            Head += new Vector3(0, -4.5f, 3) * Doze;
            Chest += new Vector3(0, -1, 1) * Doze;
            yaw *= 1 - Doze;
            tilt += Doze * (.09f + .012f * breath - tilt);
            pitch += (pet == Species.Bean ? .05f : .17f) * Doze;
            Ear += Doze * (-.12f - Ear);
            Lid = Max(Lid, Doze);
        }
        if (pet is Species.Bean or Species.Octopus)
            SoftBody(pet, pose, time, breath);
        else if (pet is Species.Mouse or Species.Hedgehog or Species.Finch)
            SmallBody(pet, pose);
        // Short legs change the height of the trunk, not the path of
        // planted toes or a target held in screen space.
        if (breed is "dachshund" or "munchkin" or "pug")
        {
            float squat = breed == "pug" ? 4 : 8;
            float amount = Ease((Hip.Y - 17) / 14) * (1 - wall);
            Head -= UnitY * (squat * .76f * amount);
            Chest -= UnitY * (squat * amount);
            Hip -= UnitY * (squat * amount);
            if (breed == "dachshund")
            {
                Hip -= UnitZ * (9 * amount);
                Chest += UnitZ * (3 * amount);
                Head += UnitZ * (4 * amount);
                for (int i = 2; i < 4; i++) Feet[i] -= UnitZ * (9 * amount);
            }
        }
        if (wall > 0)
        {
            if (pet == Species.Octopus) Grip(pose);
            else Climb(pet, pose);
        }
        BodyRotation = Quaternion.CreateFromYawPitchRoll(pose.Heading, 0, roll);
        if (reach != default) Brace(pet, pose);
        ResolveLimbs(pet, pose);
        if (pose.Speech > 0)
        {
            // The chin lifts slightly on a loud syllable. Never move the
            // shoulders or close a mouth opened wider by another gesture.
            Mouth = Max(Mouth, pose.Speech);
            if (!pose.ReducedMotion) pitch -= .071f * pose.Speech;
        }
        HeadRotation = BodyRotation * Quaternion.CreateFromYawPitchRoll(yaw, pitch, tilt);
        float support = Orient();
        if (pet == Species.Octopus) Tentacles(pose, time, support);
        else if (Arms[0] != Zero)
        {
            Array.Clear(Arms);
            Array.Clear(Elbows);
            Array.Clear(Wrists);
            Array.Clear(Tips);
        }
        SweepTail(pet, time, pose);
    }

    static int Side(int index) => (index & 1) == 0 ? -1 : 1;

    float ContactWeight(int index, Pose pose) => pose.Action switch
    {
        Act.Left => index == 0 ? contact : 0,
        Act.Right => index == 1 ? contact : 0,
        Act.Drag or Act.Both => index < 2 ? contact * HandShare(index) : 0,
        Act.Build or Act.Kick => index == (pose.Direction < 0 ? 0 : 1) ? contact : 0,
        _ => index < 2 ? contact : 0
    };

    void StrideCycle(Species pet, Pose pose)
    {
        // Gradually synchronize diagonals for a trot, then gather each pair
        // for the airborne part of a bound.
        float speed = pose.Speed;
        float trot = Ease((speed - 100) / 155);
        float bound = Ease((speed - 290) / 155);
        float weight = pose.ReducedMotion ? .16f : pose.TravelWeight >= 0 ? pose.TravelWeight : Ease(speed / 50);
        int cycles = pet is Species.Mouse or Species.Hedgehog ? 2 : 1;
        float phase = cycles * pose.Phase;
        bool heavy = pet is Species.Bear or Species.Panda;
        float rock = (pet switch
        {
            Species.Panda => 6,
            Species.Bear => 4,
            Species.Fox or Species.Mouse => 1,
            _ => 2
        }) * Sin(phase) + 5 * pose.Turn;
        float rise = (1.55f + trot) * Sin(2 * phase - .55f);
        float arc = 6 * bound * Sin(phase - .4f);
        if (heavy) { arc *= .45f; rise *= .65f; }
        if (pet == Species.Dog) rise *= 1.5f;
        if (pet == Species.Fox) arc += 2 * trot * Sin(phase);
        Head += weight * new Vector3(rock, rise + arc - 6 * trot, 6 * trot);
        Chest += weight * new Vector3(rock, rise + arc, 2 * trot);
        Hip += weight * new Vector3(-rock * .45f, rise - arc, -3 * trot);
        tilt -= weight * .036f * rock;
        pitch += weight * (.016f * arc + .12f * trot);
        Ear += weight * .07f * (rise - .45f * arc);
        if (pet == Species.Dog) Mouth = .65f * weight;
        if (pet == Species.BlackCat)
        {
            Head += weight * new Vector3(0, -5, 4);
            Chest -= UnitY * (3 * weight);
        }

        float stance = .57f - .21f * trot - .13f * bound;
        for (int i = 0; i < 4; i++)
        {
            bool fore = i < 2;
            float lag = (i & 1) * (.5f - .41f * bound);
            float u = phase / MathF.Tau + lag + (fore ? 0 : .75f - .25f * trot);
            float clearance = heavy ? 7 : pet == Species.BlackCat ? 6 : 9;
            Feet[i] += weight * Step(u, stance, clearance + 6 * trot, ModelStride(pose) / cycles);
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
        Seat = amount;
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
        float low = Ease(p / .11f);
        Hip = Lerp(Hip, new(0, 21, -12), low);
        Chest = Lerp(Chest, new(0, 20 + breath, 10), low);
        Head = Lerp(Head, new(0, 38 + .65f * breath, 28), low);
        for (int i = 0; i < 4; i++)
        {
            int side = Side(i);
            Vector3 folded = i < 2 ? new(side * 12, 6, 37) : new(side * 18, 6, -6);
            Feet[i] = Lerp(Feet[i], folded, low);
        }
        curl = low;
    }

    void Reach(Species pet, Pose pose, float p, float time)
    {
        bool drag = pose.Action == Act.Drag;
        lead = pose.Action == Act.Left ? -1 : pose.Action == Act.Right ? 1 :
            CopySign(Max(0, 1 - Pickup(pose) / Join), pose.SupportPaw);
        float up = drag ? 0 : Ease(p / .125f) * (1 - Ease((p - .125f) / .125f));
        float hit = drag ? 1 : Ease((p - .125f) / .125f) * Ease((.95f - p) / .4f);
        contact = hit;
        var aim = new Vector2(pose.AimX, pose.AimY);
        if (pet is Species.Cat or Species.BlackCat)
        {
            // Keep the same floor-level stroke as a pointer crosses the
            // origin, including a preview with no pointer at all.
            if (up + hit > 0) reach = new(float.IsFinite(aim.LengthSquared()) ? aim : default, up, hit);
            return;
        }
        if (float.IsFinite(aim.LengthSquared()) && aim.LengthSquared() > .0001f && up + hit > 0)
        {
            reach = new(aim, up, hit);
            if (pose.Speed > 0 && !pose.ReducedMotion)
            {
                float weight = Ease(pose.Speed / 50);
                Hip += UnitX * (2.5f * weight * Sin(pose.Phase));
                for (int i = 2; i < 4; i++)
                    Feet[i] += weight * Step(pose.Phase / MathF.Tau + (i - 2) * .5f, .5f, 8, Stride(Act.Drag));
            }
            return;
        }
        // A gallery or keyboard preview has no pointer. Retain its
        // authored forward swipe at any viewing angle.
        Chest = Lerp(Chest, new(lead * 4, 29, 25), hit);
        Head = Lerp(Head, new(lead * 5, 54, 34), hit) + UnitY * (3 * up);
        Hip += new Vector3(-4 * lead * hit, 3 * hit, 7 * hit);
        pitch += .29f * hit;
        tilt -= lead * .19f * up;
        for (int i = 0; i < 2; i++)
        {
            int s = Side(i);
            var wind = Lerp(Feet[i], new(s * 21, 37, 34), up);
            var hitPoint = new Vector3(s * (7 + 5 * Abs(lead)), 11, 55);
            Feet[i] = Lerp(Feet[i], Lerp(wind, hitPoint, hit), HandShare(i));
        }
        if (drag)
        {
            Hip += UnitX * ((1 - Abs(lead)) * 3 * Sin(7 * time));
            float weight = (1 - Abs(lead)) * (pose.ReducedMotion ? .16f : Ease(pose.Speed / 50));
            for (int i = 2; i < 4; i++)
                Feet[i] += weight * Step(pose.Phase / MathF.Tau + (i - 2) * .5f, .5f, 8, Stride(Act.Drag));
        }
    }

    void Fall(Pose pose, float p)
    {
        if (pose.ReducedMotion) return;
        int sign = pose.Direction < 0 ? -1 : 1;
        float fold = Ease(p * 6) * Ease((1 - p) * 5);
        if (pose.Action == Act.Roll)
            roll = -sign * MathF.Tau * Ease(p);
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

    void ResolveLimbs(Species pet, in Pose pose)
    {
        for (int i = 0; i < 4; i++)
            Roots[i] = i < 2 ? Chest + new Vector3(Side(i) * (wings ? 16 : 12), -2, 2)
                : Hip + new Vector3(Side(i) * 12, -2, 0);
        if (pose.Action == Act.Wave) WaveArm(pet, pose);
        if (reach != default) ReachHands(pet);
        for (int i = 0; i < 4; i++)
        {
            int side = Side(i);
            bool fore = i < 2;
            Vector3 span = Feet[i] - Roots[i];
            Vector3 pole = new(side * .45f, 0, fore ? -1 : 1);
            if (wall > 0)
                pole = Lerp(pole, new(side * .55f, fore ? -1 : 1, -.45f), wall);
            float stroke = fore ? HandReach(i) : 0;
            if (stroke > 0)
                pole = Lerp(pole, new(side * 1.08f, -.72f, .25f), stroke);
            // Project the elbow / stifle away from the line of the leg.
            // Let the limb straighten near full reach instead of inverting.
            float d2 = span.LengthSquared();
            pole -= span * (Dot(span, pole) / Max(.01f, d2));
            float bend = .34f * Sqrt(Max(0, (fore ? 1024 : 900) + 500 * wall + 550 * stroke - d2));
            var offset = pole * bend;
            if (stroke > 0) offset = ElbowBend(pet, i, offset, d2);
            Knees[i] = Lerp(Roots[i], Feet[i], .5f) + offset;
            if (wings && fore)
                Knees[i] += UnitY * wingBend;
            if (pet == Species.Rabbit && !fore)
                Knees[i] += new Vector3(side * 4, 3, 5);
            Knees[i].Y = Max(6, Knees[i].Y);
        }
    }

    float Orient()
    {
        Head = Transform(Head, BodyRotation);
        Chest = Transform(Chest, BodyRotation);
        Hip = Transform(Hip, BodyRotation);
        for (int i = 0; i < 4; i++)
        {
            Roots[i] = Transform(Roots[i], BodyRotation);
            Knees[i] = Transform(Knees[i], BodyRotation);
            // A yaw cannot lift or sink a planted foot. Some SIMD rotations
            // round its height below the floor while the matching tip stays on it.
            float footHeight = Feet[i].Y;
            Feet[i] = Transform(Feet[i], BodyRotation);
            if (roll == 0) Feet[i].Y = footHeight;
        }
        if (roll == 0) return 0;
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
            Feet[i].Y = Max(6, Feet[i].Y - height);
        }
        return -height;
    }

    void SweepTail(Species pet, float time, Pose pose)
    {
        bool dog = pet == Species.Dog, mouse = pet == Species.Mouse, fox = pet == Species.Fox;
        bool cat = pet is Species.Cat or Species.BlackCat;
        bool still = pose.ReducedMotion;
        float step = dog ? 3.55f : mouse || fox ? 4 : 5;
        float walk = still ? 0 : pose.TravelWeight >= 0 ? pose.TravelWeight : Ease(pose.Speed / 70);
        float sprint = pose.StrideDistance > 0 ? (pose.StrideDistance - 24) / 24 : Ease((pose.Speed - 100) / 300);
        float run = walk * (.3f + .7f * Math.Clamp(sprint, 0, 1));
        float turn = still ? 0 : pose.Turn, trail = still ? 0 : pose.TailTurn ?? turn;
        float rest = pose.Resting >= 0 ? pose.Resting : pose.Action == Act.Lie ? curl : 0;
        float quiet = Max(rest, Doze);
        float wrap = Max(curl, Max(rest, pose.Seated));
        // A catch keeps the tail up after the hind feet stop. BraceCat
        // already expresses the reach along the animal's lateral axis.
        float grip = still ? 0 : reach.Hold + (cat ? .42f : .38f) * reach.Lift;
        float carry = walk + (1 - walk) * grip;
        float across = grip * reach.Aim.X / 23 * (cat ? 1 : Transform(UnitX, BodyRotation).X);

        // A dog wags in bursts. The rhythm has a continuous clock even
        // when speed changes abruptly. Only the carriage and amplitude
        // vary with pace, with a separate wave timed to the footfalls.
        float rate = dog ? 10.25f : mouse ? 4.5f : fox ? 1.58f : pet == Species.BlackCat ? 2.52f : 1.94f;
        float clock = rate * time + .63f * Sin((dog ? 3.08f : .77f) * time);
        float wag = dog ? (.58f + .33f * Sin(1.76f * time) + .13f * Cos(4.17f * time)) * (1 - .48f * run) : 0;
        float flick = still ? 0 : (1 - quiet) * (.55f * pose.Twitch +
            Ease((Sin(time * 1.1f) - .76f) / .24f) * Sin(time * 8.7f));
        Tail[0] = Hip + Transform(new Vector3(-5 * wrap, 3 - 8 * wrap - 10 * wall, -12), BodyRotation);
        Tail[0].Y = Max(6, Tail[0].Y);
        for (int i = 1; i < Tail.Length; i++)
        {
            float u = (i - .5f) / (Tail.Length - 1);
            float tip = Ease((u - .54f) / .46f);
            float sway = Sin(clock - (mouse ? 6 : dog ? 1.47f : 2.6f) * u);
            float stride = walk * Sin(pose.Phase - (dog ? 2.3f : mouse ? 4.6f : fox ? 3.9f : 3.4f) * u);
            float angle, lift;
            if (dog)
            {
                angle = .19f + wag * sway + .17f * stride;
                lift = .11f + (1.07f - .48f * run) * u + .16f * sway + .12f * stride;
            }
            else if (mouse)
            {
                angle = -.25f + (.62f - .23f * run) * sway + .19f * stride;
                lift = -.85f + .99f * u + .08f * sway + .10f * stride;
            }
            else if (fox)
            {
                angle = -.58f + .28f * run + .30f * sway + .12f * stride;
                lift = -.36f + .52f * u + .6f * tip + .15f * run + .11f * stride;
            }
            else
            {
                // Carry the hook above the hips. Only the lower arc
                // streams back in a dash. Each footfall sends a smaller,
                // delayed ripple through the bend to the loose tip.
                float stem = Ease(u / .72f);
                float bounce = walk * Cos(2 * pose.Phase - 4.6f * u);
                angle = -.92f - .25f * stem + run * (.37f + .32f * stem) + .25f * sway + .13f * stride;
                lift = .04f + .69f * stem + 1.89f * tip;
                lift += carry * (.06f + .4f * stem - .27f * tip) - run * (.075f + .22f * stem);
                lift += .10f * sway + (.08f + .12f * tip) * stride - .055f * bounce;
                if (pet == Species.BlackCat)
                {
                    angle += .18f * Sin(3 * time - 5 * u);
                    lift -= .13f * (1 - .6f * tip);
                }
            }
            // The rear points down local -Z. Positive steering therefore
            // bends toward +X to stay behind the rotating hips.
            float lag = turn + (trail - turn) * Ease(1.38f * u);
            if (!cat) angle += (.20f + 1.33f * u) * lag - .28f * across * u;
            angle += .24f * tip * flick;
            lift += .17f * tip * flick - (still ? 0 : .15f * pose.Push * u);
            // A seated cat's tail settles beside the haunch. Reserve the
            // wrap around the front feet for the separate lying pose.
            float restingAngle = -1.4f - 3.26f * u;
            if (cat)
            {
                float beside = .07f + 1.78f * Ease(u / .88f) + .26f * tip;
                restingAngle = beside + (restingAngle + MathF.Tau - beside) * rest;
            }
            angle += wrap * (restingAngle + .12f * sway * u * (1 - quiet) + .25f * flick * tip - angle);
            lift += wrap * (-.62f * (1 - Ease(u * 1.8f)) + (.07f * sway * (1 - quiet) + .22f * flick) * tip - lift);
            if (wall > 0)
            {
                angle += wall * (.48f * sway - angle);
                lift += wall * (-1.28f + 1.55f * u * u + .16f * sway - lift);
            }
            // Rotate full-length bones before the camera projects them.
            // On contact redirect the remaining reach along the floor.
            var (side, back) = SinCos(angle);
            var (up, flat) = SinCos(lift);
            var direction = new Vector3(side * flat, up, -back * flat);
            if (cat)
            {
                // Yaw alone would reverse the steering as the hook curls
                // past vertical. Bend sideways through the whole arc and
                // let the tip swing a little past the end of the turn.
                float bend = (.2f + .75f * u) * lag + .26f * tip * (trail - turn) - .45f * u * across;
                direction.X += bend * (1 - wrap) * (1 - wall);
                direction = Normalize(direction);
            }
            var delta = Transform(direction, BodyRotation) * step;
            float floor = fox ? Max(6, 5 + 9 * Sin(PI * u) - 3 * u) : 6;
            float rise = floor - Tail[i - 1].Y;
            if (delta.Y < rise)
            {
                float span = Sqrt(Max(0, step * step - rise * rise));
                delta.Y = 0;
                delta = (delta.LengthSquared() > .00001f ? Normalize(delta) : Transform(-UnitZ, BodyRotation)) * span;
                delta.Y = rise;
            }
            Tail[i] = Tail[i - 1] + delta;
        }
    }
}
