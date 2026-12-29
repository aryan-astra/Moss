using Moss.Core;

namespace Moss.Windows;

// Use the native down location for clicks, even when a complete down/up
// pair and an unrelated pointer move arrive between animation frames.
internal sealed class DirectPlay : IDisposable
{
    readonly PlayTarget?[] targets = new PlayTarget?[ToyAreas.Capacity];
    readonly PlayTarget face;
    readonly Affection affection = new();
    readonly Toys toys;
    readonly Action<SoundCue> cue;
    Point? press;
    bool ear, pressedHere, foreignPress;
    bool holdingRight, repeatedRight;
    HeadsetTarget headset;
    CottageLip lip;
    double nextRub;

    public DirectPlay(Toys toys, Action<SoundCue> cue)
    {
        this.toys = toys;
        this.cue = cue;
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
    public nint FaceHandle => face.Handle;
    public bool HoldingPocket => face.HoldingPocket;
    public bool TakePocketTap() => face.TakePocketTap() && !ear;
    public bool TakePocketReveal() => face.TakePocketReveal();

    bool HoldingToy
    {
        get
        {
            foreach (var target in targets)
                if (target?.Held == true) return true;
            return false;
        }
    }

    PlayTarget CreateTarget(int index) =>
        new((point, down) => ToyButton(index, point, down), toys.CancelGrab);

    void ToyButton(int index, Point point, bool down)
    {
        if (!down)
        {
            toys.Release(point);
            return;
        }
        // Windows already chose the topmost film at an overlap. Keep that
        // slot instead of searching for the first circle under the cursor.
        toys.Press(point, index);
        // A bubble pops synchronously on down. Stop hit-testing the
        // transparent spot now, retaining capture only for the matching up.
        if (toys.Kind == Activity.Bubble) targets[index]?.Show(Rectangle.Empty);
    }

    public PointerSample Read(PointerSample sample)
    {
        var point = new Point((int)sample.Position.X, (int)sample.Position.Y);
        bool down = (sample.Held & Buttons.Left) != 0;
        foreach (var target in targets) target?.Reconcile(point, down);
        face.Reconcile(point, down, (sample.Held & Buttons.Right) != 0);
        // DesktopInput buffers up to two raw downs, one per frame. A native
        // double-click can arrive entirely between those frames. Consume only
        // its right-button edges and hold, preserving the current cursor.
        bool reveal = face.PocketReveals > 0;
        if (reveal) affection.Reset();
        bool owned = reveal || repeatedRight || holdingRight && (sample.Pressed & Buttons.Right) == 0;
        repeatedRight = face.PocketReveals > 1;
        holdingRight = owned && (sample.Held & Buttons.Right) != 0;
        if (owned)
            sample = sample with { Held = sample.Held & ~Buttons.Right, Pressed = sample.Pressed & ~Buttons.Right };
        pressedHere = press.HasValue;
        foreignPress = !pressedHere && !face.Held && ((sample.Pressed | sample.Held) & Buttons.Left) != 0;
        // A bubble can disappear before the player releases its click.
        // Never turn the remainder of that hold into a new paw drag.
        if (HoldingToy && !toys.Active)
            sample = sample with { Held = sample.Held & ~Buttons.Left, Pressed = sample.Pressed & ~Buttons.Left };
        if (press is not Point location) return sample;
        press = null;
        return sample with { Position = new(location.X, location.Y), Pressed = sample.Pressed | Buttons.Left };
    }

    public bool OverHeadphones(Point point)
    {
        if (pressedHere || face.Held) return ear;
        return !foreignPress && !affection.Touching && !HoldingToy && face.HitTest(point) && headset.Contains(point);
    }

    public bool HasPriority(Point point)
    {
        foreach (var target in targets)
            if (target != null && (target.Held || target.HitTest(point))) return true;
        return toys.Held || !OverHeadphones(point) && (PatPressed || face.Held || affection.Touching || face.HitTest(point));
    }

    public void Show(Rectangle head, PointerSample sample, bool canPet, bool panelOpen,
        HeadsetTarget phones = default, CottageLip foreground = default, PocketHit pocket = default)
    {
        bool clear = sample.Held == Buttons.None && !sample.Busy;
        var areas = clear && !panelOpen || HoldingToy ? toys.Targets : default;
        for (int i = 0; i < targets.Length; ++i)
        {
            var bounds = areas[i];
            if (!bounds.IsEmpty) targets[i] ??= CreateTarget(i);
            targets[i]?.Show(bounds);
        }
        headset = clear || face.Held ? phones : default;
        lip = foreground;
        bool free = !HoldingToy;
        bool pet = free && !toys.Active && (canPet && (clear || pocket.Receiving) || face.Held);
        // A poll can see the switch before Windows delivers WM_RBUTTONDOWN.
        // Keep the painted target under that press, but never infer a pocket
        // request from the global button state. Only the HWND can request it.
        bool overPet = sample.Held == Buttons.Right &&
            face.HitTest(new((int)sample.Position.X, (int)sample.Position.Y));
        bool offer = free && (sample.Held == Buttons.None || overPet || face.Held || pocket.Receiving);
        face.Show(pet ? head : Rectangle.Empty, headset, areas, lip, offer ? pocket : default);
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
        foreach (var target in targets) target?.Hide();
        face.Hide();
        press = null;
        ear = pressedHere = foreignPress = holdingRight = repeatedRight = false;
        headset = default;
        lip = default;
        affection.Reset();
    }

    public void Dispose()
    {
        Reset();
        foreach (var target in targets) target?.Dispose();
        face.Dispose();
    }
}
