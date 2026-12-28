using System.Numerics;
using static Moss.Core.Choreography;
using static System.MathF;
using static System.Numerics.Vector3;

namespace Moss.Core;

public sealed partial class Skeleton
{
    void Idle(Species pet, float time)
    {
        // A short burst of attention separated by a longer quiet interval.
        float listen = Ease((Sin(time * 1.17f - 1) - .4f) / .6f);
        switch (pet)
        {
            case Species.Bird or Species.Finch:
                yaw += listen * .35f * Math.Clamp(6 * Sin(5 * time), -1, 1);
                tilt -= .21f * listen;
                break;
            case Species.Mouse or Species.Rabbit or Species.Hedgehog:
                float nose = listen * Sin((pet == Species.Hedgehog ? 9 : 18) * time);
                Head += new Vector3(0, .4f, 1.4f) * nose;
                pitch += .055f * nose;
                Ear += .12f * listen;
                break;
            case Species.Dog:
                tilt += .32f * listen;
                Mouth = listen * (.45f + .08f * Sin(time * 11));
                break;
            case Species.Duck or Species.Aviator:
                pitch += .18f * listen;
                Head -= UnitY * (3 * listen);
                break;
            case Species.Fox or Species.BlackCat:
                yaw -= .32f * listen;
                Ear += .21f * listen;
                break;
        }
    }

    void SmallBody(Species pet, Pose pose)
    {
        // Scale about the floor. Preserve stride distances and explicit paw
        // targets, which are measurements in the desktop's coordinate system.
        bool mouse = pet == Species.Mouse, finch = pet == Species.Finch;
        var scale = mouse ? new Vector3(.8f, .6f, .8f) :
            finch ? new Vector3(.86f, .82f, .86f) : new Vector3(1, .7f, .83f);
        var floor = UnitY * 6;
        Head = (Head - floor) * new Vector3(1, mouse ? .68f : finch ? .82f : .62f, mouse ? .82f : 1) + floor;
        Chest = (Chest - floor) * scale + floor;
        Hip = (Hip - floor) * scale + floor;
        for (int i = 0; i < 4; i++)
        {
            Vector3 small = (Feet[i] - floor) * new Vector3(scale.X, scale.Y, 1) + floor;
            small.Z -= (1 - scale.Z) * (i < 2 ? 18 : -13);
            Feet[i] = Lerp(small, Feet[i], ContactWeight(i, pose));
        }
    }

    // Only translation drives a hop or waddle. Spend the extra weight from
    // a turn on short opposing steps, keeping one hind foot on the floor.
    float GroundSteps(Pose pose)
    {
        if (pose.ReducedMotion) return pose.Speed > 0 ? .15f : 0;
        float forward = Ease(pose.Speed / 50);
        if (pose.TravelWeight < 0) return forward;
        float pivot = pose.TravelWeight - forward;
        if (pivot <= 0) return pose.TravelWeight;

        float sway = pivot * Sin(pose.Phase);
        Hip -= UnitX * (3 * sway);
        var shift = UnitX * ((wings ? -4 : 2) * sway);
        Chest += shift;
        Head += shift;
        for (int i = wings ? 2 : 0; i < 4; i++)
        {
            float lag = i is 0 or 3 ? .5f : 0;
            var step = Step(pose.Phase / MathF.Tau + lag, .56f, 7, 1.25f * pose.Turn);
            // A planted toe counters the body's yaw along its own tangent.
            var foot = Feet[i];
            Feet[i] += pivot * new Vector3(foot.Z * step.Z, step.Y, -foot.X * step.Z);
        }
        return forward;
    }

    // The forefeet catch the body, then the hind pair tuck underneath and
    // push together. Only after push-off do all four feet leave the ground.
    void Hop(Pose pose)
    {
        float amount = GroundSteps(pose);
        if (amount == 0) return;
        float u = pose.Phase / MathF.Tau;
        u -= Floor(u);
        float drive = Ease((pose.Speed - 100) / 330);
        float reach = ModelStride(pose);
        float push = .46f - .12f * drive;
        float t = Math.Clamp((u - push) / (1 - push), 0, 1);
        float arc = 4 * t * (1 - t);
        float load = Sin(PI * Min(1, u / push));
        float rise = (11 + 3 * drive) * arc - 6 * load;
        float rock = Sin(MathF.Tau * (u - .24f));
        Head += amount * new Vector3(3 * pose.Turn, rise + 2 * rock, 4 * arc);
        Chest += amount * new Vector3(2 * pose.Turn, rise + 3 * rock, 3 * arc);
        Hip += amount * new Vector3(0, rise - 4 * rock, 4 * load - 4 * arc);
        pitch -= amount * .18f * rock;
        Ear += amount * (.29f * Sin(MathF.Tau * (u - .27f)) - .12f * arc);
        for (int i = 0; i < 4; i++)
        {
            bool fore = i < 2;
            var step = fore ? Step(u, .33f - .13f * drive, 14, reach)
                : Step(u - .12f, push - .12f, 17, reach);
            step.X = Side(i) * (fore ? -2 : 6);
            step.Y += 6 * arc;
            step.Z += fore ? 5 * arc : 8 * (1 - arc);
            Feet[i] += amount * step;
        }
    }

    void Waddle(Species pet, Pose pose)
    {
        float weight = GroundSteps(pose);
        if (weight == 0) return;
        bool penguin = pet == Species.Penguin;
        bool duck = pet is Species.Duck or Species.Aviator;
        float phase = pose.Phase;
        float fly = penguin ? 0 : Ease((pose.Speed - (pet switch
        {
            Species.Finch => 100,
            Species.Bird => 145,
            Species.Aviator => 195,
            _ => 280
        })) / 125);
        float walk = weight * (1 - fly);
        float lean = -Sin(phase) * (penguin ? 8 : duck ? 5 : 2);
        float bob = (penguin ? 2 : duck ? 2.7f : 4) * -Cos(2 * phase);
        float nod = (duck ? 4 : penguin ? 1 : 3) * Sin(2 * phase);
        Chest += walk * new Vector3(lean, bob, 0);
        Hip += walk * new Vector3(.66f * lean, .7f * bob, -nod * .4f);
        Head += walk * new Vector3(lean, .66f * bob, nod);
        tilt -= walk * .029f * lean;
        pitch += walk * .035f * nod;
        float length = ModelStride(pose);
        for (int i = 0; i < 2; i++)
        {
            int s = Side(i);
            Feet[i + 2] += walk * Step(phase / MathF.Tau + i * .5f, Min(.57f, 35 / length), penguin ? 7 : 11, length);
            Feet[i] += walk * new Vector3(s * (penguin ? 11 : 5), s * lean, s * 7 * Cos(phase));
        }
        if (fly > 0)
        {
            float beat = phase * (pet is Species.Bird or Species.Finch ? 2 : 1);
            Fly(pet, weight * fly, beat, true, pose.ReducedMotion);
        }
    }

    void Fly(Species pet, float amount, float phase, bool rise, bool reduced)
    {
        Flight = amount;
        // The shoulder leads each power stroke. On recovery, fold the wing
        // at the elbow before sweeping the primaries forward again.
        float beat = phase + .18f * Sin(phase);
        float stroke = reduced ? 0 : Sin(beat - .48f);
        float fold = reduced ? 0 : Max(0, Cos(beat));
        float heave = reduced ? 0 : -4 * Sin(beat - 1.1f);
        float up = rise ? 10 + heave : 0;
        float span = (pet == Species.Aviator ? 67 : 62) - 13 * stroke * stroke - 9 * fold;
        Chest += amount * new Vector3(0, up, 5);
        Hip += amount * new Vector3(0, up + 4 + .3f * heave, -5);
        Head += amount * new Vector3(0, up - 5 - .38f * heave, 11);
        wingBend = amount * (5 + 9 * fold);
        pitch += amount * (.1f + .015f * heave);
        for (int i = 0; i < 2; i++)
        {
            int s = Side(i);
            Feet[i] = Lerp(Feet[i], new(s * span, 42 + up + 34 * stroke + 6 * Max(0, stroke), -7 + 10 * fold), amount);
            Feet[i + 2] = Lerp(Feet[i + 2], new(s * 11, 20 + up, -19 - 2 * stroke), amount);
        }
    }
}
