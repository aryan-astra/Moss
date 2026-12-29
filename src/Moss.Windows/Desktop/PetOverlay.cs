using System.Numerics;

namespace Moss.Windows;

// An idle pet can sleep through dozens of input frames. Relight its current
// surface as the lamp swings, without waking the renderer or shading an
// already lit bitmap. Allocate the extra buffer only on the first close pass.
internal sealed class PetOverlay : Overlay
{
    uint[]? original;
    LampLight applied;

    public uint PixelAt(int x, int y) => (uint)x < FrameSize.Width && (uint)y < FrameSize.Height
        ? FramePixels[y * FrameSize.Width + x] : 0;

    public void ShowPet(Bitmap frame, Point position, LampLight light, Rectangle head, Rectangle body)
    {
        Prepare(frame);
        applied = default;
        Shade(position, light, head, body);
        Present(position, FrameSize, 255);
    }

    public void Relight(Point position, LampLight light, Rectangle head, Rectangle body, bool moved)
    {
        if (Shade(position, light, head, body)) Present(position, FrameSize, 255);
        else if (moved) Move(position);
    }

    bool Shade(Point position, LampLight light, Rectangle head, Rectangle body)
    {
        var local = light.Reaches(body)
            ? light with { Source = light.Source - new Vector2(position.X, position.Y) }
            : default;
        if (local == applied) return false;
        var pixels = FramePixels;
        if (applied != default) original.AsSpan(0, pixels.Length).CopyTo(pixels);
        else
        {
            if (original == null || original.Length < pixels.Length)
                original = GC.AllocateUninitializedArray<uint>(Math.Max(pixels.Length, original?.Length * 2 ?? 0));
            pixels.CopyTo(original);
        }
        if (local != default) light.Apply(pixels, FrameSize, position, head, body);
        applied = local;
        return true;
    }

    public override void Hide()
    {
        base.Hide();
        original = null;
        applied = default;
    }
}
