using System.Numerics;
using Moss.Core;
using static System.MathF;

namespace Moss.Windows;

// All physics are in logical pixels relative to one work area. Only the
// follower's target changes. Neither layer captures input or moves the cursor.
internal sealed class Toys(bool onDesktop = true) : IDisposable
{
    private readonly ToyArt? art = onDesktop ? new() : null;
    private const float YarnFoot = 17; // 14 units of wool plus the outline
    private IReadOnlyList<Rectangle> surfaces = [];
    private Rectangle area;
    private Vector2 extent, origin, previous, center, velocity, grip, grabPoint;
    private Vector2 flightStart, landing;
    private float dpi, time, rotation, retreat, idle, flight, windup, celebration;
    private float pointerDelay, petDelay, bounceDelay;
    private int side, taps, goals;
    private bool held, dragged;

    public bool Active { get; private set; }
    public Activity Kind { get; private set; }
    public int Tempo { get; set; } = 80;
    public bool ReducedMotion { get; set; }
    public bool Effects { get; set; } = true;
    public event Action<Act>? React;
    public event Action<SoundCue>? Sound;

    internal Vector2 Position => origin + center * dpi;
    internal Vector2 Contact { get; private set; }
    private float Floor => extent.Y - (Kind == Activity.Yarn ? YarnFoot : 16);
    private float GoalDistance => side > 0 ? extent.X - center.X : center.X;
    private bool AtRest => Kind == Activity.Yarn && !held && velocity == default && taps >= 2;

    public void Toss(Activity kind, Point cursor, Rectangle area, float dpiScale)
    {
        Hide();
        if (kind is not (Activity.Yarn or Activity.Football or Activity.Bubble or Activity.Butterfly) ||
            !float.IsFinite(dpiScale) || dpiScale is < .5f or > 8 ||
            area.Width < 120 * dpiScale || area.Height < 96 * dpiScale) return;

        Kind = kind;
        this.area = area;
        dpi = dpiScale;
        extent = new Vector2(area.Width, area.Height) / dpi;
        origin = new(area.Left, area.Top);
        previous = (new Vector2(cursor.X, cursor.Y) - origin) / dpi;
        center = Bound(previous);
        Contact = Position;
        side = center.X < extent.X / 2 ? 1 : -1;
        time = rotation = retreat = idle = flight = windup = celebration = bounceDelay = 0;
        taps = goals = 0;
        pointerDelay = .22f;
        petDelay = kind == Activity.Bubble ? 1.65f : .55f;
        Active = true;
        velocity = kind switch
        {
            Activity.Football => new(355 * side, -205),
            Activity.Bubble => new(160 * side, -70),
            _ => new(675 * side, -390)
        };
        if (kind == Activity.Butterfly) Dart();
        else Sound?.Invoke(SoundCue.Toss);
        Draw();
    }

    public void SetSurfaces(IReadOnlyList<Rectangle> surfaces)
    {
        this.surfaces = surfaces;
        // A window can move while the pet is winding up for a pounce.
        if (Kind == Activity.Yarn && windup > 0 && YarnFloor(center) > center.Y)
            windup = 0;
    }

    public PointerSample Update(PointerSample real, float dt, Rectangle area, float dpiScale,
        Vector2 petGround, float petScale)
    {
        if (!Active) return real;
        if (area != this.area || dpi != dpiScale || !float.IsFinite(real.Position.LengthSquared()))
        {
            Hide();
            return real;
        }
        dt = float.IsFinite(dt) ? Math.Clamp(dt, 0, .25f) : 0;
        time += dt;
        idle += dt;
        pointerDelay -= dt;
        petDelay -= dt;
        bounceDelay -= dt;
        var cursor = (real.Position - origin) / dpi;
        var start = center;
        bool wasHeld = held;
        HandlePointer(real, cursor, dt);
        previous = cursor;
        if (!Active) return real;

        // Integrate the flight in short steps even after an idle frame.
        if (!held && !wasHeld)
        {
            int count = (int)Ceiling(dt * 120);
            for (int i = 0; i < count && Active; ++i)
                Advance(dt / count);
        }
        if (!Active) return real;
        if (held || wasHeld) Roll(center - start);
        if (idle >= 25 && !held)
        {
            Hide();
            return real;
        }

        float size = float.IsFinite(petScale) ? Math.Clamp(petScale / dpi, .35f, 2) : .56f;
        // The follower tracks from its chest, 40 units above its feet.
        // Track a bouncing ball along the turf instead of flying up after it.
        Vector2 target = center;
        if (Kind == Activity.Football && !held) target.Y = Floor + 7 - 40 * size;
        Vector2 chest = (petGround - origin) / dpi - Vector2.UnitY * (40 * size);
        if (!held && !AtRest && real.Held == Buttons.None && petDelay <= 0 &&
            windup <= 0 && celebration <= 0 && Vector2.Distance(target, chest) < 44 * size + 16)
            MeetPet();

        if (!AtRest || center != start) Draw();
        return AtRest ? real : real with { Position = origin + target * dpi, Toy = true };
    }

    private void HandlePointer(PointerSample real, Vector2 cursor, float dt)
    {
        Vector2 delta = cursor - previous;
        float before = Vector2.Distance(previous, center);
        float distance = Vector2.Distance(cursor, center);
        bool close = distance <= 21;
        bool down = (real.Held & Buttons.Left) != 0;
        bool press = (real.Pressed & Buttons.Left) != 0;
        if (!held)
        {
            // Count only retreat by the user, never the toy's own travel.
            retreat = Max(0, retreat + distance - before);
            if (!close && (real.Pressed != Buttons.None || real.Wheel != 0))
            {
                Hide();
                return;
            }
            // A fast swipe can cross the entire sprite between two raw samples.
            float along = Vector2.Dot(center - previous, delta) / Max(1, delta.LengthSquared());
            float speed = Kind is Activity.Bubble or Activity.Butterfly ? 18 : 140;
            bool swipe = dt > 0 && pointerDelay <= 0 && real.Held == Buttons.None &&
                delta.Length() > dt * speed && along > 0 &&
                Vector2.Distance(previous + delta * Min(1, along), center) <= 17;
            if (!swipe && retreat > 90 && distance > 140) Hide();
            if (!Active || celebration > 0 || (!(press && close) && !swipe)) return;
            idle = retreat = windup = 0;
            pointerDelay = .28f;
            petDelay = .65f;
            taps = 0;
            if (Kind == Activity.Bubble) Pop();
            else if (Kind == Activity.Butterfly) Dart();
            else if (press && down)
            {
                held = true;
                dragged = false;
                grabPoint = cursor;
                grip = center - cursor;
                velocity = default;
                Sound?.Invoke(SoundCue.Grab);
            }
            else if (swipe)
            {
                velocity = Limit(delta * (.75f / dt));
                Sound?.Invoke(SoundCue.Bounce);
            }
            else Tap();
            return;
        }

        idle = 0;
        Vector2 next = Bound(cursor + grip);
        if (dt > 0 && (down || next != center))
            velocity = Vector2.Lerp(velocity, Limit((next - center) / dt), 1 - Exp(-30 * dt));
        // Track displacement across the entire press, so many one-pixel
        // movements still count as a drag on a high-refresh display.
        if (!dragged && Vector2.DistanceSquared(grabPoint, cursor) >= 9)
        {
            dragged = true;
            Sound?.Invoke(SoundCue.Drag);
        }
        center = next;
        held = down;
        if (!held)
        {
            if (dragged) Sound?.Invoke(SoundCue.Drop);
            else Tap();
            pointerDelay = .24f;
            petDelay = .45f;
        }
    }

    private void Tap()
    {
        int direction = Kind == Activity.Football ? side : center.X < extent.X / 2 ? 1 : -1;
        velocity = new(480 * direction, -265);
        Sound?.Invoke(Kind == Activity.Football ? SoundCue.Kick : SoundCue.Bounce);
    }

    private void MeetPet()
    {
        if (Kind == Activity.Butterfly)
        {
            if (flight >= 0) return;
            React?.Invoke(Act.Wave);
            petDelay = 2;
            return;
        }
        if (Kind == Activity.Football && (center.Y < Floor - 13 || Abs(velocity.Y) > 90 || Abs(velocity.X) > 170))
            return;
        if (Kind == Activity.Yarn && (taps >= 2 || velocity.Y != 0 || Abs(velocity.X) > 210)) return;
        var act = Kind == Activity.Football ? Act.Kick : Act.Pounce;
        // Cushion the catch, then release on the rig's paw contact frame.
        velocity = default;
        Contact = Position;
        windup = Choreography.Duration(act) * (act == Act.Kick ? .38f : .68f)
            / Math.Clamp(Tempo * .01f, .5f, 1.5f);
        React?.Invoke(act);
    }

    private void Advance(float dt)
    {
        if (celebration > 0)
        {
            celebration -= dt;
            if (celebration > 0) return;
            if (Kind == Activity.Bubble || goals == 3)
            {
                if (goals == 3) Sound?.Invoke(SoundCue.Complete);
                Hide();
                return;
            }
            side = -side;
            velocity = new(350 * side, -240);
            petDelay = .6f;
        }
        if (windup > 0)
        {
            windup -= dt;
            if (windup > 0) return;
            petDelay = .65f;
            if (Kind == Activity.Bubble) { Pop(); return; }
            if (Kind == Activity.Football)
            {
                // Short dribbles, then a low shot that can fit under the bar.
                idle = 0;
                bool shot = GoalDistance < 530;
                velocity = new((shot ? 675 : 510) * side, shot ? -172 : -265);
                Sound?.Invoke(SoundCue.Kick);
            }
            else
            {
                ++taps;
                velocity = new(center.X < extent.X / 2 ? 450 : -450, -335);
                Sound?.Invoke(SoundCue.Bounce);
            }
        }

        if (Kind == Activity.Butterfly)
        {
            flight -= dt;
            if (flight < -1.15f) Dart();
            float p = 1 - Max(0, flight / 2.3f);
            float arc = Sin(PI * p);
            var wiggle = new Vector2(24 * Sin(11 * p), -52 + 15 * Sin(26 * p));
            center = Bound(Vector2.Lerp(flightStart, landing, p * (2 - p)) + wiggle * arc);
            return;
        }
        if (Kind == Activity.Bubble)
        {
            var breeze = new Vector2(63 * Sin(time * 2.5f), -49 + 16 * Sin(time * 3));
            velocity = Vector2.Lerp(velocity, breeze, 1 - Exp(-2 * dt));
            if (center.Y < 22 && velocity.Y < 0) velocity.Y = 140;
        }
        else
        {
            bool rolling = velocity.Y == 0;
            velocity.Y += 1200 * dt;
            if (Kind == Activity.Yarn && rolling)
                velocity.X = CopySign(Max(0, Abs(velocity.X) - 230 * dt), velocity.X);
            else velocity.X *= Exp(-(center.Y >= Floor ? 1.85f : .4f) * dt);
            if (Abs(velocity.X) < 6) velocity.X = 0;
        }

        var next = center + velocity * dt;
        var bounded = Bound(next);
        if (Kind == Activity.Yarn && velocity.Y > 0)
            bounded.Y = Min(bounded.Y, YarnFloor(next));
        Roll(bounded - center);
        center = bounded;
        if (Kind == Activity.Football && GoalDistance < 39 && center.Y >= Floor - 21)
        {
            ++goals;
            idle = 0;
            celebration = 1.25f;
            velocity = default;
            Sound?.Invoke(SoundCue.Goal);
            React?.Invoke(Act.Wave);
            return;
        }
        bool wall = next.X != center.X;
        bool floor = next.Y != center.Y;
        if (Kind != Activity.Bubble && bounceDelay <= 0 &&
            ((wall && Abs(velocity.X) > 130) || (floor && Abs(velocity.Y) > 130)))
        {
            bounceDelay = .12f;
            Sound?.Invoke(SoundCue.Bounce);
        }
        if (wall) velocity.X *= -.76f;
        if (floor)
        {
            if (Kind != Activity.Bubble && velocity.Y is > 0 and < 85) velocity.Y = 0;
            else
            {
                // Wool absorbs more energy on impact than the football.
                velocity.Y *= Kind == Activity.Yarn ? -.43f : -.64f;
                if (Kind == Activity.Yarn) velocity.X *= .87f;
                else if (Kind == Activity.Football) velocity.X *= .97f;
            }
        }
    }

    private float YarnFloor(Vector2 next)
    {
        // Find the first exposed top crossed on the way down, even when a
        // fast throw spans several ledges in a single step. Ignore undersides.
        float floor = Floor;
        for (int i = 0; i < surfaces.Count; ++i)
        {
            var edge = surfaces[i];
            float y = (edge.Top - origin.Y) / dpi - YarnFoot;
            if (y < center.Y || y > next.Y || y >= floor) continue;
            float t = y == center.Y ? 1 : (y - center.Y) / (next.Y - center.Y);
            float x = origin.X + (center.X + t * (next.X - center.X)) * dpi;
            if (x >= edge.Left && x < edge.Right) floor = y;
        }
        return floor;
    }

    private void Dart()
    {
        flightStart = center;
        side = center.X < extent.X / 2 ? 1 : -1;
        flight = 2.3f;
        landing = Bound(center + new Vector2(side * (290 + 83 * Cos(time)),
            (center.Y < extent.Y / 2 ? 1 : -1) * (123 + 70 * Sin(time))));
        Sound?.Invoke(SoundCue.Flutter);
    }

    private void Pop()
    {
        celebration = .48f;
        Sound?.Invoke(SoundCue.Pop);
    }

    private Vector2 Bound(Vector2 point)
    {
        float pad = Kind switch { Activity.Butterfly => 24, Activity.Football => 16, Activity.Yarn => YarnFoot, _ => 19 };
        return Vector2.Clamp(point, new(pad), extent - new Vector2(pad));
    }

    private static Vector2 Limit(Vector2 v) => v * Min(1, 1600 / Max(1, v.Length()));

    private void Roll(Vector2 distance)
    {
        // One revolution per circumference. A straight drop has no spin.
        if (Kind == Activity.Football) rotation += distance.X / 12;
        if (Kind == Activity.Yarn) rotation += distance.X / 14;
    }

    private void Draw()
    {
        if (art == null) return;
        if (Kind == Activity.Football) art.Goal(area, dpi, side, goals);
        int tail = center.X < 54 ? 1 : center.X > extent.X - 54 ? -1 :
            Abs(velocity.X) < 5 ? side : -Math.Sign(velocity.X);
        art.Draw(Position, dpi, new(Kind, time, rotation, Kind == Activity.Yarn ? tail : side,
            flight, celebration, Floor - center.Y, ReducedMotion, Effects));
    }

    public void Hide()
    {
        art?.Hide();
        surfaces = [];
        Active = held = dragged = false;
    }

    public void Dispose()
    {
        Hide();
        art?.Dispose();
    }
}
