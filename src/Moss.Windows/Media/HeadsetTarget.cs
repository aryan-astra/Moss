namespace Moss.Windows;

// The mask is a UI-owned copy of the visible band and earcups. A fresh
// pose can change their shape without moving the enclosing rectangle.
internal readonly record struct HeadsetTarget(Rectangle Bounds, HeadsetMask? Mask, int Revision)
{
    public bool Contains(Point screen) => Mask?.HitTest(Bounds, screen) == true;
}
