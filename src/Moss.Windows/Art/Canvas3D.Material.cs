using System.Numerics;
using System.Runtime.CompilerServices;
using Moss.Core;
using static System.MathF;
using static System.Numerics.Vector3;

namespace Moss.Windows;

internal sealed partial class Canvas3D
{
    const int Solid = 8 << 24;
    const int Detail = Solid | Enamel | Shine | HeadsetPart;
    float softness;
    uint coatAlpha;
    Vector3 stretch = One;

    public void Material(Preferences options, in Pose pose)
    {
        softness = Math.Clamp(options.Softness, 0, 100) * .01f;
        coatAlpha = 255u - (uint)Round(40 * softness);
        if (softness == 0 || options.ReducedMotion || pose.ReducedMotion) return;

        // The hood and mantle already compress as part of their own gait.
        float gain = options.Pet is Species.Bean or Species.Octopus ? .38f : 1;
        float response = Flex(options.Pet, pose);
        if (!float.IsFinite(response)) return;
        float height = 1 + gain * softness * Math.Clamp(response, -.085f, .055f);
        float breadth = 1 / Sqrt(height);
        stretch = new(breadth, height, breadth);
    }

    // Evaluate against the rig's clocks so a seek, a dropped frame and a
    // live preview at another DPI all land on the same shape.
    static float Flex(Species pet, in Pose pose)
    {
        float p = Math.Clamp(pose.Progress, 0, 1);
        switch (pose.Action)
        {
            case Act.Land: return .084f * Settle(p);
            case Act.Jump:
                return .052f * Settle(p / .28f) + .031f * pose.Lift + .065f * Settle((p - .79f) / .21f);
            case Act.Pounce:
                return .04f * Settle(p / .42f) + .068f * Settle((p - .67f) / .33f);
            case Act.Sit: return .044f * Settle((p - .05f) / .14f);
            case Act.Pat: return .047f * Settle(p / .54f);
            case Act.Left or Act.Right or Act.Both:
                // The chest takes the load just before the pad closes,
                // then comes to rest even if the button stays down.
                return .032f * Settle(p / .52f);
            case Act.Drag:
                // A held grip has no repeating click. Only moving feet
                // transmit their weight through the shoulders.
                float travel = pose.TravelWeight < 0 ? 1 : pose.TravelWeight;
                return .017f * travel * Math.Clamp(pose.Speed / 280, 0, 1)
                    * Sin(2 * pose.Phase - .87f);
            case Act.Dance:
                return -.019f * Sin(16 * PI * p) * Sin(PI * p);
            case Act.Walk or Act.Run or Act.Bound: break;
            case Act.Idle when pose.TravelWeight > 0: break;
            default: return 0;
        }
        if (pose.Travel is not (TravelMode.Ground or TravelMode.Hop)) return 0;
        float speed = Math.Clamp(pose.Speed / 380, 0, 1);
        float weight = pose.TravelWeight >= 0 ? pose.TravelWeight : Choreography.Ease(pose.Speed / 55);
        float phase = pose.Phase;
        // Follow the load on the shoulders with a small delay. Hops have
        // one landing per stride. Small paws take two steps to each large one.
        float load = pet switch
        {
            Species.Rabbit => -Sin(phase - .2f),
            Species.Bean => -Cos(phase - .6f),
            Species.Octopus => Sin(2 * phase - .32f),
            Species.Bird or Species.Duck or Species.Finch or Species.Aviator or Species.Penguin
                => -Cos(2 * phase - .32f),
            Species.Mouse or Species.Hedgehog => Sin(4 * phase - .87f),
            _ => Sin(2 * phase - .87f)
        };
        return weight * ((.015f + .022f * speed) * load + .012f * Math.Clamp(pose.Push, -1, 1));

        // One compression and a smaller rebound. The velocity is zero at
        // the end of the action, with no persistent oscillator at rest.
        static float Settle(float t)
        {
            if (t <= 0 || t >= 1) return 0;
            return -1.6f * Sin(MathF.Tau * t) * (1 - t) * (1 - t);
        }
    }

    // Leave the planted toes and the floor fixed. Above the ankles a
    // volume-preserving scale acts in world space, even on a turned head.
    Vector3 StretchAt(float height) => height >= 25 || stretch == One ? stretch :
        Lerp(One, stretch, Choreography.Ease((height - 9) / 16));

    static Vector3 Deform(Vector3 point, Vector3 amount) =>
        point + (point - UnitY * 6) * (amount - One);

    public PointF ProjectHead(Vector3 head) => Project(Deform(head, StretchAt(head.Y)));

    // The small unpatterned pieces include eyelids, mouth lines, hair
    // ornaments and fasteners. Patterned cloth and trim carry their own flag.
    int PlainSurface(int color, float radius)
    {
        if (softness == 0 || (color & Detail) != 0) return color;
        return radius < 5.5f && color != dye.Fur && color != dye.Stripe && color != dye.Cream && color != earInk
            ? color | Solid : color;
    }

    // Resolve transmission once on the nearest visible coat. Keeping the
    // two packed lanes separate also keeps antialiasing in premultiplied RGB.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    uint Transmit(uint color)
    {
        uint factor = coatAlpha + 1;
        uint rb = ((color & 0xff00ff) * factor + 0x800080) >> 8;
        uint g = ((color & 0xff00) * factor + 0x8000) >> 8;
        return coatAlpha << 24 | (rb & 0xff00ff) | (g & 0xff00);
    }
}
