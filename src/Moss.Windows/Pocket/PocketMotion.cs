using static Moss.Core.Choreography;

namespace Moss.Windows;

// Lift is in logical pixels, positive upwards. Catch and Send count down
// from one so the badge can time its paper animation even with motion off.
internal readonly record struct PocketPose(float Scale, float Lift, float Welcome, float Catch, float Send);

internal sealed class PocketMotion
{
    enum Cue { Rest, Hover, Catch, Send }

    static readonly PocketPose Rest = new(1, 0, 0, 0, 0);
    PocketPose start = Rest, pose = Rest;
    Cue cue;
    double elapsed;
    bool still;

    public bool Active => cue != Cue.Rest || pose != Rest;

    public void Hover(bool over)
    {
        // DragOver repeats. A trailing DragLeave must not cancel a catch.
        if (over != (cue == Cue.Hover)) Begin(over ? Cue.Hover : Cue.Rest);
    }

    public void Catch() => Begin(Cue.Catch);
    public void Send() => Begin(Cue.Send);

    void Begin(Cue next)
    {
        start = pose;
        cue = next;
        elapsed = 0;
        still = false;
    }

    public PocketPose Step(float dt, bool reducedMotion)
    {
        if (!Active) return Rest;
        if (float.IsFinite(dt) && dt > 0) elapsed += dt;
        float t = (float)elapsed;
        bool over = cue == Cue.Hover;
        float welcome = float.Lerp(start.Welcome, over ? 1 : 0, Ease(t / .13f));
        float caught = cue == Cue.Catch ? Math.Max(0, 1 - t / .70f) : 0;
        float sent = cue == Cue.Send ? Math.Max(0, 1 - t / .50f) : 0;

        // Sample from the pose at the last event. A reversal starts exactly
        // where the previous frame left off, independent of the tick rate.
        float scale = 1, lift = 0;
        still |= reducedMotion;
        if (!still)
        {
            float settle = 1 - Ease(t / .16f);
            lift = start.Lift * settle;
            if (over)
            {
                float bounce = .09f * Pulse(t, .07f, .18f, .37f);
                scale = 1.22f + (start.Scale - 1.22f) * (settle - bounce);
            }
            else if (cue == Cue.Catch)
            {
                // Spring up, then compress briefly as the feet land.
                float hop = Pulse(t, .035f, .165f, .30f);
                lift += 10 * hop;
                scale += (start.Scale - 1) * settle + .045f * hop - .065f * Pulse(t, .26f, .33f, .48f);
            }
            else if (cue == Cue.Send)
            {
                float nod = Pulse(t, 0, .09f, .28f);
                float carry = 1 - Ease(t / .09f);
                scale += (start.Scale - 1) * carry - .035f * nod;
                lift = start.Lift * carry - 2 * nod;
            }
            else scale += (start.Scale - 1) * settle;
        }

        pose = new(scale, lift, welcome, caught, sent);
        if (!over && pose == Rest) cue = Cue.Rest;
        return pose;
    }

    static float Pulse(float t, float begin, float peak, float end) =>
        Ease((t - begin) / (peak - begin)) * Ease((end - t) / (end - peak));
}
