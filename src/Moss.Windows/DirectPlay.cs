using Moss.Core;

namespace Moss.Windows;

// Keep Windows button capture separate from the passive raw-input stream.
// A whole click can arrive before the next frame, including while asleep.
internal sealed class DirectPlay : IDisposable
{
    readonly PlayTarget toy, face;
    readonly Affection affection = new();
    readonly Toys toys;
    readonly Action<SoundCue> cue;
    Point? pat;
    double nextRub;

    public DirectPlay(Toys toys, Action<SoundCue> cue)
    {
        this.toys = toys;
        this.cue = cue;
        toy = new((point, down) =>
        {
            if (down) toys.Press(point);
            else toys.Release(point);
        });
        face = new((point, down) =>
        {
            if (down) pat = point;
        });
    }

    public bool Active => affection.Active;

    public PointerSample Read(PointerSample sample)
    {
        var point = new Point((int)sample.Position.X, (int)sample.Position.Y);
        bool down = (sample.Held & Buttons.Left) != 0;
        toy.Reconcile(point, down);
        face.Reconcile(point, down);
        if (pat is not Point press) return sample;
        pat = null;
        return sample with { Position = new(press.X, press.Y), Pressed = sample.Pressed | Buttons.Left };
    }

    // With headphones on, reserve the crown and earcups for the player.
    internal static Rectangle PettingArea(Rectangle head, bool listening)
    {
        if (head.IsEmpty || !listening) return head;
        int inset = head.Width / 6, band = head.Height / 4;
        return Rectangle.FromLTRB(head.Left + inset, head.Top + band, head.Right - inset, head.Bottom);
    }

    public bool HasPriority(Point point) =>
        toy.Held || toys.Held || face.Held || affection.Touching || toy.HitTest(point) || face.HitTest(point);

    public void Show(Rectangle head, PointerSample sample, bool canPet, bool panelOpen)
    {
        bool clear = sample.Held == Buttons.None && !sample.Busy && !panelOpen;
        toy.Show(clear || toy.Held ? toys.HitBounds : Rectangle.Empty);
        face.Show(!toys.Active && !toy.Held && (canPet && clear || face.Held) ? head : Rectangle.Empty);
    }

    public bool TryPet(PointerSample sample, Rectangle head, FollowerFrame previous, Preferences options,
        float dpi, float dt, double now, out FollowerFrame next)
    {
        if (!affection.TryStep(sample, head, previous, options, dpi, dt, out next)) return false;
        if (affection.Rubbing && now >= nextRub)
        {
            cue(SoundCue.Rub);
            nextRub = now + .36;
        }
        return true;
    }

    public void Reset()
    {
        toy.Hide();
        face.Hide();
        pat = null;
        affection.Reset();
    }

    public void Dispose()
    {
        Reset();
        toy.Dispose();
        face.Dispose();
    }
}
