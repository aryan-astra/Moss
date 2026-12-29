using System.Numerics;
using static Moss.Core.Choreography;
using static System.MathF;
using static System.Numerics.Vector3;

namespace Moss.Core;

public sealed partial class Skeleton
{
    static float Pulse(float p, float start, float peak, float end)
        => Ease((p - start) / (peak - start)) * Ease((end - p) / (end - peak));

    void Pat(Species pet, Pose pose, float p)
    {
        // The gaze follows the moving hand. Keep the forehead within reach
        // while the cheek presses into the stroke and the chin tilts up.
        float hold = Ease(p / .18f) * Ease((1 - p) / .23f);
        Blush = hold;
        Lid = Max(Lid, hold);
        float rub = pose.ReducedMotion ? 0 : Sin(2 * MathF.Tau * p);
        float lean = .65f * pose.Gaze + .23f * rub + .12f * pose.Direction;
        float amount = hold * (pose.ReducedMotion ? .22f : 1);
        float nuzzle = amount * lean;
        Head += new Vector3(6 * nuzzle, (3 + 1.4f * rub) * amount, 2 * amount);
        Chest += new Vector3(2 * nuzzle, -2 * amount, 0);
        tilt -= .33f * nuzzle;
        pitch -= amount * (.23f + .06f * rub);
        Ear -= .18f * amount;
        switch (pet)
        {
            case Species.Cat or Species.BlackCat or Species.Fox:
                // Knead with alternate paws as the back arches.
                Hip += new Vector3(-3 * nuzzle, 3 * amount, 0);
                Feet[0] += UnitY * (7 * amount * Max(0, rub));
                Feet[1] += UnitY * (7 * amount * Max(0, -rub));
                Ear += amount * .14f * rub;
                break;
            case Species.Dog:
                Mouth = .68f * hold;
                Hip += UnitX * (4 * amount * rub);
                tilt -= .19f * nuzzle;
                break;
            case Species.Rabbit:
                Ear -= .38f * amount;
                Head += UnitZ * (amount * Sin(8 * MathF.Tau * p));
                break;
            case Species.Duck or Species.Aviator or Species.Bird or Species.Finch:
                bool duck = pet is Species.Duck or Species.Aviator;
                Mouth = hold * (.43f + .2f * rub);
                float flutter = amount * Sin((duck ? 2 : 4) * MathF.Tau * p);
                for (int i = 0; i < 2; i++)
                    Feet[i] += new Vector3(Side(i) * (10 * amount + 6 * flutter), 7 * flutter, (duck ? 14 : 4) * amount);
                Hip += UnitX * ((duck ? 5 : 2) * flutter);
                break;
            case Species.Penguin or Species.Panda or Species.Bear or Species.Mouse:
                // Fold the little hands or flippers under the chin.
                for (int i = 0; i < 2; i++)
                {
                    Feet[i] = Lerp(Feet[i], Head + new Vector3(Side(i) * 12, -21 + 2 * rub, 19), amount);
                    if (!wings) Feet[i + 2] += amount * new Vector3(Side(i) * 2, 0, 15);
                }
                if (!wings) Hip += amount * new Vector3(0, -6, 6);
                break;
            case Species.Hedgehog:
                Head -= UnitZ * (7 * amount);
                Hip -= UnitY * (4 * amount);
                break;
            case Species.Bean:
                Head -= UnitY * (14 * amount);
                Ear += .32f * nuzzle;
                break;
            case Species.Octopus:
                Mouth = .54f * hold;
                Head -= UnitY * (8 * amount);
                break;
        }
    }

    void Dizzy(Species pet, Pose pose, float p)
    {
        // Lose balance on the first sway. Each subsequent correction is
        // smaller, ending with a single blink and both feet planted.
        float stun = Ease(p * 10) * Ease((1 - p) / .83f);
        float amount = stun * (pose.ReducedMotion ? .12f : 1);
        float angle = 2.5f * MathF.Tau * p;
        float sway = amount * Sin(angle) * pose.Direction;
        float lag = amount * Sin(angle - .65f) * pose.Direction;
        bool heavy = pet is Species.Panda or Species.Bear or Species.Hedgehog;
        float reach = heavy ? 7 : wings ? 11 : 10;
        Head += new Vector3(reach * sway, -amount * (6 + 2 * Cos(2 * angle)), 2 * amount);
        Chest += new Vector3(5 * lag, -3 * amount, 0);
        Hip -= UnitX * (3 * sway);
        yaw += .29f * lag;
        tilt -= .4f * sway;
        pitch += .12f * amount * Cos(angle);
        Ear += (pet == Species.Rabbit ? .48f : .23f) * lag;
        Mouth = .56f * stun;
        Lid = Max(Lid, Pulse(p, .76f, .82f, .92f));
        for (int i = 0; i < 2; i++)
        {
            int side = Side(i);
            if (wings)
            {
                // Spread the wings for balance. The lower wing follows the lean.
                Feet[i] += new Vector3(side * 21 * amount, 10 * amount - side * 14 * lag, 5 * amount);
                Feet[i + 2] += UnitY * Max(0, -side * sway * 7);
            }
            else
                Feet[i] += new Vector3(side * 4 * amount, Max(0, -side * lag * (heavy ? 4 : 8)), 0);
        }
    }

    void Gesture(Pose pose, float p, float breath)
    {
        int side = pose.Direction < 0 ? -1 : 1;
        int paw = side < 0 ? 0 : 1;
        float strength = pose.ReducedMotion ? .18f : 1;
        float hold = Ease(p * 5) * Ease((1 - p) * 5);
        switch (pose.Action)
        {
            case Act.Groom:
                Sit(1, breath);
                // Lick the paw low, then brush it over the cheek.
                float brush = (.5f - .5f * Cos(3 * MathF.Tau * p)) * hold;
                Head += new Vector3(side * 5, -9, -2) * hold;
                Feet[paw] = Lerp(Feet[paw], new(side * (7 + 14 * brush), 37 + 18 * brush, 31), hold);
                pitch += .43f * hold;
                yaw += side * .16f * hold;
                tilt += side * .23f * brush;
                Mouth = .58f * (hold - brush);
                Lid = Max(Lid, hold);
                break;
            case Act.Sniff:
                float sniff = hold * Sin(5 * MathF.Tau * p);
                float scan = hold * Sin(MathF.Tau * p);
                Chest += new Vector3(4 * scan, -10 * hold, 4 * hold);
                Head += new Vector3(13 * scan, -26 * hold + 1.6f * sniff, 16 * hold + 2 * sniff);
                pitch += .68f * hold + .055f * sniff;
                yaw += .27f * scan;
                Ear += .16f * sniff;
                break;
            case Act.Wave:
                Sit(pose.Seated >= 0 ? pose.Seated : 1, breath);
                // Transfer weight before the paw leaves the floor. The chin
                // follows the shoulder up and settles after the paw lands.
                float dip = pose.ReducedMotion ? 0 : Pulse(p, 0, .085f, .19f) + .48f * Pulse(p, .86f, .94f, 1);
                float lean = Ease(p / .21f) * Ease((1 - p) / .15f);
                float nod = pose.ReducedMotion ? 0 : Pulse(p, .12f, .27f, .48f);
                Chest += new Vector3(-side * 1.35f * lean, 1.25f * lean - 2 * dip, 0);
                Head += new Vector3(-side * 8 * lean, 2 * lean + 1.6f * nod - 3 * dip, -lean);
                tilt += side * (.16f * lean + .055f * nod - .06f * dip);
                pitch += .12f * dip - .09f * nod;
                Ear += .13f * (nod - dip);
                Mouth = .29f * lean + .19f * nod;
                break;
            case Act.Yawn:
                Sit(pose.Seated >= 0 ? pose.Seated : 1, breath);
                Mouth = Ease((p - .08f) / .32f) * Ease((.89f - p) / .27f);
                Head += UnitY * (4 * strength * Mouth);
                pitch -= .34f * strength * Mouth;
                Lid = Max(Lid, hold);
                Ear -= .19f * hold;
                break;
            case Act.Shake:
                float shake = strength * hold;
                // The twist arrives at the shoulders after the head and at
                // the hips last. The four planted paws carry the reaction.
                float beat = 5 * MathF.Tau * p;
                yaw += .56f * shake * Sin(beat);
                tilt += .18f * shake * Cos(beat);
                Head += UnitX * (6 * shake * Sin(beat));
                Chest += UnitX * (4 * shake * Sin(beat - 1.1f));
                Hip += UnitX * (3 * shake * Sin(beat - 2.2f));
                Ear += .41f * shake * Cos(beat - .8f);
                Lid = Max(Lid, shake);
                break;
            case Act.Pounce:
                float ready = strength * Pulse(p, 0, .22f, .33f);
                float t = Math.Clamp((p - .31f) / .37f, 0, 1);
                float flight = strength * 4 * t * (1 - t);
                float reach = Ease((p - .31f) / .32f) * Ease((1 - p) / .24f);
                float catchWeight = Pulse(p, .65f, .73f, 1);
                Crouch(ready + catchWeight);
                Hip += ready * new Vector3(4 * Sin(5 * MathF.Tau * p), 7, -5) + new Vector3(0, 20 * flight, 8 * reach);
                Chest += new Vector3(0, 15 * flight, 12 * reach);
                Head += new Vector3(0, 10 * flight - 8 * reach, 14 * reach);
                pitch += .24f * reach;
                for (int i = 0; i < 2; i++)
                {
                    Feet[i] = Lerp(Feet[i], new(Side(i) * 10, 6, 51), reach) + UnitY * (18 * flight);
                    Feet[i + 2] += new Vector3(0, 13, -12) * flight;
                }
                contact = reach;
                break;
            case Act.Kick:
                float pull = Pulse(p, 0, .21f, .38f);
                contact = Pulse(p, .21f, .38f, .9f);
                Feet[paw] = Lerp(Feet[paw], new(side * 23, 24, 3), pull);
                Feet[paw] = Lerp(Feet[paw], new(side * 14, 14, 53), contact);
                Chest += new Vector3(side * -4, -4, 9) * contact;
                Head += new Vector3(side * -6, -6, 9) * contact;
                tilt += side * .2f * (pull - contact);
                break;
            case Act.Build:
                float wind = Pulse(p, 0, .22f, .35f) + Pulse(p, .42f, .67f, .8f);
                contact = Pulse(p, .22f, .35f, .52f) + Pulse(p, .67f, .8f, 1);
                Feet[paw] = Lerp(Feet[paw], new(side * 25, 46, 24), wind);
                Feet[paw] = Lerp(Feet[paw], new(side * 18, 9, 46), contact);
                Crouch(.58f * contact);
                pitch += .32f * contact;
                tilt -= side * .14f * wind;
                break;
            case Act.Jump:
                if (pose.Travel == TravelMode.Ground && pose.Speed == 0)
                {
                    float seconds = p * JumpSeconds;
                    Crouch(strength * (Pulse(seconds, 0, .05f, .1f) + Pulse(seconds, .46f, .52f, JumpSeconds)));
                }
                else Crouch(strength * Pulse(p, 0, .09f, .16f));
                break;
            case Act.Land:
                float impact = strength * Pulse(p, 0, .23f, .66f);
                float release = strength * Pulse(p, .5f, .72f, 1);
                Crouch(impact - .24f * release);
                pitch += .14f * impact - .07f * release;
                Ear -= .13f * strength * Sin(MathF.Tau * p);
                if (wings)
                    for (int i = 0; i < 2; i++)
                        Feet[i] += new Vector3(Side(i) * 15, 8, -6) * impact;
                break;
        }
    }

    // Work from the final seated shoulders, after the breed's proportions
    // and the spacing of a cat's planted paws have been applied.
    void WaveArm(Species pet, in Pose pose)
    {
        float p = pose.Progress;
        float lift = Ease((p - .07f) / .17f) * Ease((.94f - p) / .16f);
        if (lift == 0) return;
        int paw = pose.Direction < 0 ? 0 : 1;
        int side = Side(paw);
        // Three shortening sweeps, decelerating into the last one. In
        // reduced motion the pet raises its paw once and holds it still.
        float t = Math.Clamp((p - .24f) / .54f, 0, 1);
        float beat = 3 * MathF.Tau * t * (1 + .14f * (1 - t));
        float sweep = pose.ReducedMotion ? 0 : Cos(beat) * (1 - .36f * Ease(t));
        if (pet == Species.Bean)
        {
            WaveBean(paw, sweep, lift);
            return;
        }
        if (pet == Species.Octopus)
        {
            // Curl out around the cheek before turning the pad upright.
            Vector3 raised = shortTentacles ? new(side * (34 - 3 * sweep), -3 + 6 * sweep, 20)
                : new(side * (37 - 5 * sweep), 4 + 7 * sweep, 26);
            Feet[paw] = Lerp(Feet[paw], Head + raised, lift)
                + Sin(PI * lift) * (shortTentacles ? new Vector3(side * 4, 0, 1) : new Vector3(side * 7, 0, 4));
            return;
        }

        // Swing in a shoulder-centred arc. A straight interpolation would
        // pull the paw through the chest halfway up and stretch it at the top.
        var start = Feet[paw] - Roots[paw];
        float from = Atan2(start.Y, side * start.X);
        float to = wings ? .48f + .37f * sweep : .52f + .26f * sweep;
        float radius = pet switch { Species.Mouse => 21, Species.Hedgehog => 24, _ => 27.5f };
        // Open the upper arm a little as the wrist tips in. These axes
        // belong to the shoulder and rotate with it, even in profile.
        float depth = 10 + (pose.ReducedMotion ? 0 : 2 * Sin(beat) + 1.5f * sweep);
        var (up, across) = SinCos(from + (to - from) * lift);
        float rest = Sqrt(start.X * start.X + start.Y * start.Y);
        float span = rest + (radius - rest) * lift;
        Feet[paw] = Roots[paw] + new Vector3(side * span * across, span * up, start.Z + (depth - start.Z) * lift);
        Feet[paw].Y = Max(6, Feet[paw].Y);
    }

    void Crouch(float amount)
    {
        Head -= amount * 13 * UnitY;
        Chest -= amount * 10 * UnitY;
        Hip -= amount * 8 * UnitY;
        Ear -= amount * .21f;
    }

    void Tuck(Species pet, Pose pose)
    {
        // The desktop moves the origin through the jump arc.
        float lift = Math.Clamp(pose.Lift, 0, 1) * (pose.ReducedMotion ? .16f : 1);
        if (wings && pet != Species.Penguin)
        {
            Fly(pet, lift, pose.Progress * MathF.Tau * (pet is Species.Bird or Species.Finch ? 2 : 1), false, pose.ReducedMotion);
            return;
        }
        float lead = lift * (pose.Travel == TravelMode.Ground && pose.Speed == 0
            ? .84f * (JumpFlight(pose.Progress) - .5f) : pose.Progress - .58f);
        pitch += .64f * lead;
        if (pet == Species.Rabbit)
        {
            // Stretch along the flight path while the window supplies the height.
            Head += new Vector3(0, -7, 12) * lift;
            Chest += new Vector3(0, -6 * lead, 5 * lift);
            Hip += new Vector3(0, 8 * lead, -8 * lift);
        }
        else Ear += .18f * lift;
        for (int i = 0; i < 4; i++)
        {
            bool fore = i < 2;
            Vector3 folded = new(Side(i) * (fore ? 11 : 16), fore ? 21 : 17, fore ? 26 : -17);
            if (pet == Species.Rabbit)
                folded += fore ? new Vector3(0, -2, 11) : new Vector3(Side(i) * 2, 1, -17);
            Feet[i] = Lerp(Feet[i], folded, lift) + UnitZ * ((pet == Species.Rabbit ? 66 : 29) * lead);
        }
    }
}
