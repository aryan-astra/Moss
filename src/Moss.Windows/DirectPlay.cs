using Moss.Core;

namespace Moss.Windows;

// Use the native down location for clicks, even when a complete down/up
// pair and an unrelated pointer move arrive between animation frames.
internal sealed class DirectPlay : IDisposable
{
    readonly PlayTarget toy, face;
    readonly Affection affection = new();
    readonly Toys toys;
    readonly Action<SoundCue> cue;
    Point? press;
    bool ear, pressedHere, foreignPress;
    HeadsetTarget headset;
    CottageLip lip;
    double nextRub;

    public DirectPlay(Toys toys, Action<SoundCue> cue)
    {
        this.toys = toys;
        this.cue = cue;
        toy = new(ToyButton, toys.CancelGrab);
        face = new((point, down) =>
        {
            if (!down) return;
            press = point;
            ear = headset.Contains(point);
        }, () =>
        {
            press = null;
            affection.Reset();
        });
    }

    public bool Active => affection.Active;
    public bool Started => affection.Started;
    public bool Touching => affection.Touching;
    public bool PatPressed => pressedHere && !ear;

    void ToyButton(Point point, bool down)
    {
        if (!down)
        {
            toys.Release(point);
            return;
        }
        toys.Press(point);
        // A bubble pops synchronously on down. Stop hit-testing the
        // transparent spot now, retaining capture only for the matching up.
        if (!toys.CanGrab) toy.Show(Rectangle.Empty);
    }

    public PointerSample Read(PointerSample sample)
    {
        var point = new Point((int)sample.Position.X, (int)sample.Position.Y);
        bool down = (sample.Held & Buttons.Left) != 0;
        toy.Reconcile(point, down);
        face.Reconcile(point, down);
        pressedHere = press.HasValue;
        foreignPress = !pressedHere && !face.Held && ((sample.Pressed | sample.Held) & Buttons.Left) != 0;
        // A bubble can disappear before the player releases its click.
        // Never turn the remainder of that hold into a new paw drag.
        if (toy.Held && !toys.Active)
            sample = sample with { Held = sample.Held & ~Buttons.Left, Pressed = sample.Pressed & ~Buttons.Left };
        if (press is not Point location) return sample;
        press = null;
        return sample with { Position = new(location.X, location.Y), Pressed = sample.Pressed | Buttons.Left };
    }

    public bool OverHeadphones(Point point)
    {
        if (pressedHere || face.Held) return ear;
        return !foreignPress && !affection.Touching && !toy.Held && face.HitTest(point) && headset.Contains(point);
    }

    public bool HasPriority(Point point) => toy.Held || toys.Held || toy.HitTest(point) ||
        !OverHeadphones(point) && (PatPressed || face.Held || affection.Touching || face.HitTest(point));

    public void Show(Rectangle head, PointerSample sample, bool canPet, bool panelOpen,
        HeadsetTarget phones = default, CottageLip foreground = default)
    {
        bool clear = sample.Held == Buttons.None && !sample.Busy;
        toy.Show(clear && !panelOpen || toy.Held ? toys.HitBounds : Rectangle.Empty);
        headset = clear || face.Held ? phones : default;
        lip = foreground;
        bool pet = !toys.Active && !toy.Held && (canPet && clear || face.Held);
        face.Show(pet ? head : Rectangle.Empty, headset, toy.Bounds, lip);
    }

    public bool TryPet(PointerSample sample, Rectangle head, FollowerFrame previous, Preferences options,
        float dpi, float dt, double now, out FollowerFrame next)
    {
        // Raw input can have moved over the head after a click in another
        // window. Only a button-down delivered to our own cheek starts a pat.
        var point = new Point((int)sample.Position.X, (int)sample.Position.Y);
        if (!PatPressed && ((sample.Pressed & Buttons.Left) != 0 || lip.Contains(point) || OverHeadphones(point)))
        {
            affection.Reset();
            next = previous;
            return false;
        }
        if (!affection.TryStep(sample, head, previous, options, dpi, dt, out next)) return false;
        if (affection.Rubbing && !affection.Started && now >= nextRub)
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
        press = null;
        ear = pressedHere = foreignPress = false;
        headset = default;
        lip = default;
        affection.Reset();
    }

    public void Dispose()
    {
        Reset();
        toy.Dispose();
        face.Dispose();
    }
}
