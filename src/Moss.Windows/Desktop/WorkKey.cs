using static Moss.Core.Choreography;

namespace Moss.Windows;

// Each half has four rows of six, counted from the hinge outwards.
// The two halves of the space bar move together. Zero is the resting paw.
internal readonly record struct WorkKey(bool Left, int Cap)
{
    internal const int Space = 25;

    // Only the focused Studio preview supplies key messages. Prefer the
    // physical position even if the keyboard layout swaps the letter keys.
    // Virtual keys cover accessibility input with no scan code.
    static readonly (byte Scan, Keys Virtual)[] Layout =
    [
        (0x06, Keys.D5), (0x05, Keys.D4), (0x04, Keys.D3), (0x03, Keys.D2), (0x02, Keys.D1), (0x01, Keys.Escape),
        (0x14, Keys.T), (0x13, Keys.R), (0x12, Keys.E), (0x11, Keys.W), (0x10, Keys.Q), (0x0f, Keys.Tab),
        (0x22, Keys.G), (0x21, Keys.F), (0x20, Keys.D), (0x1f, Keys.S), (0x1e, Keys.A), (0x3a, Keys.CapsLock),
        (0x30, Keys.B), (0x2f, Keys.V), (0x2e, Keys.C), (0x2d, Keys.X), (0x2c, Keys.Z), (0x2a, Keys.LShiftKey),
        (0x07, Keys.D6), (0x08, Keys.D7), (0x09, Keys.D8), (0x0a, Keys.D9), (0x0b, Keys.D0), (0x0e, Keys.Back),
        (0x15, Keys.Y), (0x16, Keys.U), (0x17, Keys.I), (0x18, Keys.O), (0x19, Keys.P), (0x1a, Keys.OemOpenBrackets),
        (0x23, Keys.H), (0x24, Keys.J), (0x25, Keys.K), (0x26, Keys.L), (0x27, Keys.OemSemicolon), (0x1c, Keys.Enter),
        (0x31, Keys.N), (0x32, Keys.M), (0x33, Keys.Oemcomma), (0x34, Keys.OemPeriod), (0x35, Keys.OemQuestion), (0x36, Keys.RShiftKey)
    ];

    internal static bool TryMap(Keys keyData, nint lParam, out WorkKey key)
    {
        key = default;
        // Leave shortcuts, focus traversal, dismissal and the extended
        // keypad alone. Its Enter and divide keys share main-row scans.
        Keys code = keyData & Keys.KeyCode;
        if ((keyData & (Keys.Control | Keys.Alt)) != 0 || code is Keys.Tab or Keys.Escape ||
            (lParam & (1 << 24)) != 0) return false;
        int scan = (int)(lParam >> 16) & 0xff;
        if (scan == 0x39 || scan == 0 && code == Keys.Space)
        {
            key = new(true, Space);
            return true;
        }
        if (code == Keys.ShiftKey) code = Keys.LShiftKey;
        for (int i = 0; i < Layout.Length; ++i)
        {
            var entry = Layout[i];
            if (scan != 0 ? scan != entry.Scan : code != entry.Virtual) continue;
            key = new(i < 24, i % 24 + 1);
            return true;
        }
        return false;
    }
}

// Each paw has just its current contact. A new strike replaces it without
// queuing playback, and elapsed wall time clears it even after a slow frame.
internal sealed class WorkTaps
{
    (int Cap, double At) left, right;

    public void Reset() => left = right = default;

    public void Press(WorkKey key, double now)
    {
        if (key.Cap is < 1 or > WorkKey.Space || !double.IsFinite(now)) return;
        if (key.Left || key.Cap == WorkKey.Space) left = (key.Cap, now);
        if (!key.Left || key.Cap == WorkKey.Space) right = (key.Cap, now);
    }

    public WorkFrame Frame(double now, float open = 1, float mouse = 0, float click = 0, float slide = 0)
    {
        float Tap(ref (int Cap, double At) paw)
        {
            float age = (float)(now - paw.At);
            if (paw.Cap == 0 || !(age is >= 0 and < .17f))
            {
                paw = default;
                return 0;
            }
            return Ease((age + .012f) / .058f) * Ease((.17f - age) / .12f);
        }

        float l = Tap(ref left), r = Tap(ref right);
        return new(open, l, r, mouse, click, slide, left.Cap, right.Cap);
    }
}
