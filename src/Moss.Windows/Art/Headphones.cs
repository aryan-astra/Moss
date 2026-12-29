using System.Numerics;
using Moss.Core;
using static System.MathF;
using static System.Numerics.Vector3;

namespace Moss.Windows;

internal sealed partial class Canvas3D
{
    public RectangleF DrawHeadphones(Skeleton rig, Pose pose, HeadsetMask mask)
    {
        // Measure only pixels that pass the same depth test as the pet. This
        // follows the near cup even when the far one is completely occluded.
        var body = (left, top, right, bottom);
        left = top = width;
        right = bottom = 0;
        layer = HeadsetPart;

        float span, crown, sweep, size;
        bool fitted = family is Family.Cat or Family.Dog;
        if (fitted)
        {
            // Fit the unprojected skull. Its size varies by breed and style
            // but the cups must stay put as a cheek turns away from view.
            bool dropEars = family == Family.Dog && hound is Hound.Pip or Hound.Dachshund or Hound.Retriever;
            span = headRadii.X + (dropEars ? 5 * earScale : 0);
            // The lion's pads sit on the mane drawn by CatRuff.
            if (family == Family.Cat && catKind == CatKind.Lion) span = 34;
            size = Math.Clamp(headRadii.Y / 30, .68f, .94f);
            // Cross the crown in front of pointed ears. At that depth the
            // top of the skull is lower than the apex of the ellipsoid.
            float forward = dropEars ? .24f : .48f;
            sweep = headRadii.Z * forward;
            crown = headRadii.Y * Sqrt(1 - forward * forward) + 3 * size;
        }
        else
        {
            (span, crown, sweep) = pet switch
            {
                Species.Bean when breed == "clippy" => (25, 48, 0),
                Species.Bean when breed == "dot" => (35, 35, 7),
                Species.Bear when breed == "merlin" => (23, 24, 10),
                Species.Bean => (39, 33, 11),
                Species.Octopus => (32, 31, 5),
                Species.Mouse => (24, 21, 11),
                Species.Hedgehog => (24, 23, 8),
                Species.Finch => (24, 24, 4),
                Species.Fox => (30, 25, 14),
                Species.Rabbit or Species.Bear or Species.Panda => (30, 27, 11),
                Species.Aviator => (30, 29, -2),
                _ => (30, 28, 4)
            };
            size = Math.Clamp(span / 30, .81f, 1.07f);
            span *= rig.Squash.X;
            crown *= rig.Squash.Y;
        }
        float padY = fitted ? 2.5f : 1, padZ = fitted ? -1 : 3;
        if (breed == "clippy") (padY, padZ) = (16, 4);
        var cupSize = new Vector3(fitted ? .76f * size : size, size, size);
        float beat = pose.ReducedMotion || !float.IsFinite(pose.Beat) ? 0 : Math.Clamp(pose.Beat, 0, 1);
        const int cushion = 0x302c41;
        const int shell = 0x269b90;
        const int brass = 0xffc268;
        int light = Blend(0x81e7c7, 0xfff4b0, beat) | Shine;
        var q = rig.HeadRotation;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 At(float x, float y, float z) => rig.Head + Transform(new Vector3(side * x, y, z), q);
            var pad = At(span, padY, padZ);
            var tilt = q * Quaternion.CreateFromYawPitchRoll(-side * .18f, 0, .045f * side);
            Vector3 Cup(float x, float y, float z) => pad + Transform(new Vector3(side * x, y, z) * cupSize, tilt);

            // Follow an elliptical crown down to the telescoping brass hinge.
            Vector3 prior = default, lining = default;
            for (int i = 0; i <= 7; i++)
            {
                float a = i * .16f;
                float u = Sin(a), v = Cos(a);
                float x = (span + 4.4f * cupSize.X) * u;
                float y = padY + (crown - padY) * v;
                float z = padZ + (sweep - padZ) * v;
                var arc = At(x, y, z);
                var outer = At(x + 1.65f * u, y + 1.65f * v, z);
                if (i > 0)
                {
                    Stroke(prior, arc, 3.35f * size, 3.35f * size, cushion);
                    Stroke(lining, outer, 2.65f * size, 2.65f * size, shell);
                }
                prior = arc;
                lining = outer;
            }
            Stroke(prior, Cup(5, 7, 0), 2.7f * size, 2.7f * size, brass);

            // The fabric rolls around the baffle, leaving a soft dark seam
            // between the two cushions and a narrow brass lip on the shell.
            Oval(pad, new Vector3(5.7f, 13.4f, 12.8f) * cupSize, tilt, cushion);
            Oval(Cup(4, 0, 0), new Vector3(4.4f, 12.2f, 11.5f) * cupSize, tilt, 0x181d31);
            Oval(Cup(7, 0, 0), new Vector3(5.4f, 13, 12.4f) * cupSize, tilt, shell);
            Oval(Cup(10, 0, 0), new Vector3(3.2f, 11.8f, 11.1f) * cupSize, tilt, brass | Enamel);
            Oval(Cup(12, 0, 0), new Vector3(3, 10.4f, 9.8f) * cupSize, tilt, 0x53d3b8);
            Oval(Cup(14, 0, 0), new Vector3(1.7f, 7.6f, 7.4f) * cupSize, tilt, 0x183744 | Enamel);
            Stroke(Cup(7, 7.6f, 9.8f), Cup(7, 4.2f, 11.5f), .85f * size, .53f * size, 0xb8ffe7 | Shine);
            Oval(Cup(7, -3.8f, 11.75f), new Vector3(1.2f, 1.2f, .74f) * size, tilt, light);

            // Three small luminous bars remain readable at desktop size.
            for (int k = -1; k <= 1; k++)
            {
                float height = k == 0 ? 2.9f + 2 * beat : 1.1f + (k < 0 ? 2.4f : 1.7f) * beat;
                Stroke(Cup(15.6f, -height, k * 3.35f), Cup(15.6f, height, k * 3.35f),
                    1.02f * size, 1.02f * size, light);
            }
        }
        layer = 0;
        var hit = left <= right ? ResolveHeadset(mask) : RectangleF.Empty;
        left = Math.Min(body.left, left);
        top = Math.Min(body.top, top);
        right = Math.Max(body.right, right);
        bottom = Math.Max(body.bottom, bottom);
        return hit;
    }

    RectangleF ResolveHeadset(HeadsetMask mask)
    {
        // Use the very same samples as Finish. Include partial coverage on
        // the narrow band, but never the sticker outline or an occluded cup.
        int x0 = left / samples, x1 = right / samples + 1;
        int y0 = top / samples, y1 = bottom / samples + 1;
        var pixels = mask.Resize(x1 - x0, y1 - y0);
        int k = 0;
        for (int y = y0; y < y1; y++)
        {
            int i = (y * width + x0) * samples;
            for (int x = x0; x < x1; x++, i += samples)
                pixels[k++] = Visible(i) || samples == 2 &&
                    (Visible(i + 1) || Visible(i + width) || Visible(i + width + 1));
        }
        float unit = samples / scale;
        return RectangleF.FromLTRB(x0 * unit, y0 * unit, x1 * unit, y1 * unit);

        // Paint storage is reused. Only the current depth buffer determines
        // whether a sample was written in this frame.
        bool Visible(int i) => depth[i] != Far && (paint[i] & HeadsetPart) != 0;
    }
}
