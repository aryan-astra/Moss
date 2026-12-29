using System.Numerics;
using Moss.Core;
using static System.MathF;

namespace Moss.Windows;

// The host supplies physical screen coordinates. All physics run in logical
// pixels relative to one work area, independent of monitor scale or origin.
internal sealed class Toys(bool onDesktop = true, bool nativeCapture = false) : IDisposable
{
    private readonly ToyArt? art = onDesktop ? new() : null;
    // A global button packet contains the latest pointer position, not the
    // original press location. Only detached simulations may infer a grab.
    private readonly bool rawFallback = !onDesktop && !nativeCapture;
    private readonly YarnStrand strand = new();
    private const float YarnFoot = 17; // 14 units of wool plus the outline
    private struct Bubble
    {
        public Vector2 Center, Velocity;
        public float Scale, Burst;
        public bool Live;
        public ToyArt? Art;
    }
    private readonly Bubble[] bubbles = new Bubble[ToyAreas.Capacity];
    private int focus, aim;
    private IReadOnlyList<Rectangle> surfaces = [];
    private Rectangle area;
    private Vector2 extent, origin, previous, center, velocity, grip, grabPoint;
    private Vector2 flightStart, landing, takeoff, impact, bubblePointer;
    private float wingOpenness;
    private float dpi, time, rotation, retreat, idle, flight, duration, windup, celebration;
    private float pointerDelay, petDelay, bounceDelay, hover, gripTime, rollDelay;
    private int side, taps, goals, nativePresses;
    private bool held, dragged, yarnGrip, nativeDown, rawBubbleDown, autoDismiss;

    public bool Active { get; private set; }
    public Activity Kind { get; private set; }
    public int Tempo { get; set; } = 80;
    public bool ReducedMotion { get; set; }
    public bool Effects { get; set; } = true;
    public event Action<Act>? React;
    public event Action<SoundCue>? Sound;

    private Vector2 Target => Kind == Activity.Bubble ? bubbles[focus].Center : center;
    internal Vector2 Position => origin + Target * dpi;
    internal Vector2 Contact { get; private set; }
    private bool Carrying => dragged || gripTime > .23f;

    // Follow the ball's center, but close the paws over the near edge of
    // the wool. Use the follower's eased grip point even after a throw.
    internal Vector2 PawTarget(Vector2 point, float heading, float strength)
    {
        if (!yarnGrip || strength <= 0) return point;
        return point - new Vector2(Sin(heading), Cos(heading)) * (11 * dpi * strength);
    }

    public bool Held => held;
    public bool CanGrab => Active && celebration <= 0 && (Kind != Activity.Bubble || bubbles[focus].Live);
    private float Reach => Kind switch
    {
        Activity.Butterfly => 34,
        Activity.Bubble => 18, // painted film and rim, excluding the clear space around the burst
        _ => held || velocity.LengthSquared() > 240 * 240 ? 31 : 25
    };
    private Rectangle Circle(Vector2 point, float radius)
    {
        var screen = origin + point * dpi;
        int r = (int)Ceiling(radius * dpi);
        return new((int)Round(screen.X) - r, (int)Round(screen.Y) - r, 2 * r, 2 * r);
    }

    private Rectangle Film(int index) => bubbles[index].Live
        ? Circle(bubbles[index].Center, Reach * bubbles[index].Scale) : Rectangle.Empty;
    internal ToyAreas Targets => !CanGrab ? default : Kind == Activity.Bubble
        ? new(Film(0), Film(1), Film(2), Film(3)) : new(Circle(center, Reach));
    public Rectangle HitBounds => Targets[Kind == Activity.Bubble ? focus : 0];
    public bool HitTest(Point screen) => Targets.HitIndex(screen) >= 0;

    // Process clicks immediately at the original HWND. DesktopInput.PressBuffer
    // can deliver two corresponding raw downs on consecutive polls.
    public void Press(Point screen, int? slot = null)
    {
        var targets = Targets;
        int hit = slot ?? targets.HitIndex(screen);
        if (held || nativeDown || hit < 0 || !ToyAreas.Inside(targets[hit], screen)) return;
        nativeDown = true;
        nativePresses = Math.Min(2, nativePresses + 1);
        previous = (new Vector2(screen.X, screen.Y) - origin) / dpi;
        Grab(previous, hit);
    }

    public void Release(Point screen)
    {
        nativeDown = false;
        if (!held) return;
        // A drag can end before its last raw button packet is polled.
        nativePresses = Math.Max(1, nativePresses);
        previous = (new Vector2(screen.X, screen.Y) - origin) / dpi;
        var start = center;
        MoveGrip(previous, false, 1f / 60);
        Roll(center - start);
    }

    public void CancelGrab()
    {
        // Capture was lost, so there is no release point or throw impulse.
        if (held) Hide();
        nativePresses = 0;
        nativeDown = rawBubbleDown = false;
    }

    private float Floor => extent.Y - (Kind == Activity.Yarn ? YarnFoot : 16);
    private float DistanceAhead => side > 0 ? extent.X - center.X : center.X;
    private bool AtRest => Kind == Activity.Yarn && !held && velocity == default && taps >= 2;

    public void Toss(Activity kind, Point cursor, Rectangle area, float dpiScale, bool automatic = false)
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
        bubblePointer = previous;
        autoDismiss = automatic;
        center = Bound(previous);
        side = center.X < extent.X / 2 ? 1 : -1;
        time = rotation = retreat = idle = flight = windup = celebration = bounceDelay = hover = rollDelay = 0;
        wingOpenness = 0;
        impact = default;
        taps = goals = 0;
        pointerDelay = .22f;
        petDelay = kind == Activity.Bubble ? 4 : .55f;
        Active = true;
        velocity = kind switch
        {
            Activity.Football => new(355 * side, -205),
            Activity.Bubble => default,
            _ => new(675 * side, -390)
        };
        if (kind == Activity.Bubble) BlowBubbles();
        Contact = Position;
        if (kind == Activity.Yarn) strand.Reset(center, extent);
        if (kind == Activity.Butterfly) Dart();
        else Sound?.Invoke(kind switch
        {
            Activity.Yarn => SoundCue.YarnToss,
            Activity.Bubble => SoundCue.BubbleBlow,
            _ => SoundCue.Toss
        });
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
        rollDelay -= dt;
        hover = Max(0, hover - dt);
        var cursor = (real.Position - origin) / dpi;
        var start = center;
        bool wasHeld = held;
        int hit = Targets.HitIndex(new((int)Round(real.Position.X), (int)Round(real.Position.Y)));
        bool left = (real.Held & Buttons.Left) != 0;
        bool edge = (real.Pressed & Buttons.Left) != 0;
        bool press = rawFallback && nativePresses == 0 && !nativeDown && hit >= 0 && edge;
        rawBubbleDown = left && (rawBubbleDown || (press && Kind == Activity.Bubble));
        // A held button after native release is a *new* drag. Never consume it.
        bool duplicate = nativePresses > 0 && edge && (!left || nativeDown);
        bool usedLeft = nativeDown || duplicate || held || press || rawBubbleDown;
        // An empty poll also ends the sequence. Never save a credit for a
        // later unrelated click if raw input wasn't available.
        nativePresses = duplicate ? nativePresses - 1 : 0;
        if (!usedLeft && ((real.Pressed | real.Held) & Buttons.Left) != 0)
        {
            Hide();
            return real;
        }
        HandlePointer(real, cursor, dt, hit, press, usedLeft);
        if (usedLeft)
            real = real with { Held = real.Held & ~Buttons.Left, Pressed = real.Pressed & ~Buttons.Left };
        previous = cursor;
        if (!Active) return real;

        // Integrate the flight in short steps even after an idle frame.
        int count = (int)Ceiling(dt * 120);
        for (int i = 1; i <= count && Active; ++i)
        {
            float step = dt / count;
            if (Kind == Activity.Bubble)
            {
                FloatBubbles(step);
                continue;
            }
            impact *= Exp(-19 * step);
            // Slow free flight for an approaching hand without stretching
            // the contact frame of a paw animation already in progress.
            if (!held && !wasHeld) Advance(hover > 0 && CanGrab && windup <= 0 ? step * .1f : step);
            if (Kind == Activity.Butterfly)
            {
                float open = held ? 0 : Math.Clamp(flight / .32f, 0, 1);
                wingOpenness += (open - wingOpenness) * (1 - Exp(-16 * step));
                if (held) rotation *= Exp(-12 * step);
            }
            if (Kind == Activity.Yarn)
            {
                var hand = held || wasHeld ? Vector2.Lerp(start, center, i / (float)count) : center;
                strand.Step(hand, extent, step, surfaces, origin, dpi, ReducedMotion);
            }
        }
        if (!Active) return real;
        if (held || wasHeld) Roll(center - start);
        // Retire the last burst after filtering the original down, even
        // when effects are disabled and there are no frames to draw.
        if ((idle >= 25 && !held) || (Kind == Activity.Bubble && !CanGrab &&
            (!Effects || ReducedMotion || !Array.Exists(bubbles, static b => b.Burst > 0))))
        {
            // With effects off, two rapid final clicks can outlast the last
            // sprite by one poll. Clear the art and give back the real cursor
            // while we wait for that second raw packet.
            if (nativePresses > 0 && Kind == Activity.Bubble && !CanGrab) Draw();
            else Hide();
            return real;
        }

        float size = float.IsFinite(petScale) ? Math.Clamp(petScale / dpi, .35f, 2) : .56f;
        // The follower tracks from its chest, 40 units above its feet.
        // Track a bouncing ball along the turf instead of flying up after it.
        Vector2 target = Target;
        if (Kind == Activity.Football && !held) target.Y = Floor + 7 - 40 * size;
        Vector2 chest = (petGround - origin) / dpi - Vector2.UnitY * (40 * size);
        if (!held && hover <= 0 && !AtRest && real.Held == Buttons.None && petDelay <= 0 &&
            windup <= 0 && CanGrab && Vector2.Distance(target, chest) < 44 * size + 16)
            MeetPet();

        if (!AtRest || center != start || strand.Moving) Draw();
        // Only the toy owns the click. Once a hold or drag has ruled out
        // a tap, tell the follower to carry the yarn without a new strike.
        // Keep the offset through release, never into another gesture.
        if (held || (real.Held | real.Pressed) != Buttons.None)
            yarnGrip = held && Kind == Activity.Yarn && Carrying;
        if (held && yarnGrip)
            real = real with { Held = real.Held | Buttons.Left };
        return AtRest ? real : real with { Position = origin + target * dpi, Toy = true };
    }

    private void HandlePointer(PointerSample real, Vector2 cursor, float dt, int hit, bool press, bool usedLeft)
    {
        Vector2 delta = cursor - previous;
        float before = Vector2.Distance(previous, Target);
        float distance = Vector2.Distance(cursor, Target);
        bool close = hit >= 0;
        bool down = nativeDown || (real.Held & Buttons.Left) != 0;
        if (!held)
        {
            // A selected toy stays in play while the hand moves to catch
            // it. Only a surprise toy or finished yarn game yields to retreat.
            retreat = autoDismiss || AtRest ? Max(0, retreat + distance - before) : 0;
            if (!close && !usedLeft && (real.Pressed != Buttons.None || real.Wheel != 0))
            {
                Hide();
                return;
            }
            if (!CanGrab) return;
            if (press)
            {
                Grab(cursor, hit);
                if (!down && held) MoveGrip(cursor, false, dt);
                return;
            }
            if (Kind == Activity.Bubble)
            {
                // Crossing the film is never a click. Let the player aim
                // before the pet takes a turn, even during its windup.
                // Measure from the last meaningful move so slow motion counts.
                if (Vector2.DistanceSquared(cursor, bubblePointer) >= 9)
                {
                    bubblePointer = cursor;
                    petDelay = Max(petDelay, 3);
                    windup = 0;
                }
                // A bubble drifting under an untouched pointer should keep
                // moving. A deliberate aim pins only the chosen film.
                aim = close && (aim == hit || delta != default) ? hit : -1;
                if (aim >= 0)
                {
                    focus = aim;
                    hover = .44f;
                    windup = 0;
                    retreat = 0;
                    // A stationary aim keeps a selected bubble in play.
                    if (!autoDismiss || delta != default) idle = 0;
                }
                else if (retreat > 90 && distance > 140) Hide();
                return;
            }
            // Give an approaching hand a moment to close. Only a complete
            // sweep past a ball bats it away.
            float along = Vector2.Dot(center - previous, delta) / Max(1, delta.LengthSquared());
            bool approach = dt > 0 && pointerDelay <= 0 && real.Held == Buttons.None && along > 0;
            bool touches = approach && Vector2.Distance(previous + delta * Min(1, along), center) <= 19;
            if (approach && distance < Reach + 12 && before > distance)
            {
                hover = .44f;
                idle = 0;
            }
            if (Kind is Activity.Yarn or Activity.Football && touches && !close && along < 1 &&
                delta.Length() > dt * 210)
            {
                idle = retreat = windup = hover = 0;
                autoDismiss = false;
                pointerDelay = .28f;
                petDelay = .65f;
                taps = 0;
                velocity = Limit(delta * (.75f / dt));
                Sound?.Invoke(SoundCue.Bounce);
            }
            else if (retreat > 90 && distance > 140) Hide();
            return;
        }
        MoveGrip(cursor, down, dt);
    }

    private void Grab(Vector2 cursor, int hit)
    {
        idle = retreat = windup = hover = gripTime = 0;
        autoDismiss = false;
        impact = default;
        taps = 0;
        if (Kind == Activity.Bubble) { Pop(hit, byHand: true); return; }
        held = true;
        dragged = false;
        grabPoint = cursor;
        grip = center - cursor;
        velocity = default;
        Sound?.Invoke(Kind switch
        {
            Activity.Butterfly => SoundCue.ButterflyCatch,
            Activity.Yarn => SoundCue.YarnGrab,
            _ => SoundCue.Grab
        });
    }

    private void MoveGrip(Vector2 cursor, bool down, float dt)
    {
        idle = 0;
        gripTime += dt;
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
            if (Kind == Activity.Butterfly) Dart(true);
            else if (Carrying)
                Sound?.Invoke(Kind == Activity.Yarn && velocity.Length() > 130 ? SoundCue.YarnToss : SoundCue.Drop);
            else Tap();
            pointerDelay = .24f;
            petDelay = .45f;
        }
    }

    private void Tap()
    {
        int direction = Kind == Activity.Football ? side : center.X < extent.X / 2 ? 1 : -1;
        velocity = new(480 * direction, -265);
        Sound?.Invoke(Kind switch
        {
            Activity.Football => SoundCue.Kick,
            Activity.Yarn => SoundCue.YarnToss,
            _ => SoundCue.Toss
        });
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
            if (goals == 3)
            {
                Sound?.Invoke(SoundCue.Victory);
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
            if (Kind == Activity.Football)
            {
                // Short dribbles, then a low shot that can fit under the bar.
                idle = 0;
                bool shot = DistanceAhead < 530;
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
            Flutter(dt);
            return;
        }
        bool rolling = velocity.Y == 0;
        velocity.Y += 1200 * dt;
        if (Kind == Activity.Yarn && rolling)
            velocity.X = CopySign(Max(0, Abs(velocity.X) - 230 * dt), velocity.X);
        else velocity.X *= Exp(-(center.Y >= Floor ? 1.85f : .4f) * dt);
        if (Abs(velocity.X) < 6) velocity.X = 0;

        var next = center + velocity * dt;
        var bounded = Bound(next);
        if (Kind == Activity.Yarn && velocity.Y > 0)
            bounded.Y = Min(bounded.Y, YarnFloor(next));
        Roll(bounded - center);
        center = bounded;
        if (Kind == Activity.Football && DistanceAhead < 39 && center.Y >= Floor - 21)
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
        // Capture the incoming normal speed before the material absorbs it.
        // The gravity step on a resting ball is too small to squash it.
        if (wall && Abs(velocity.X) > 85) impact.X = Math.Clamp(velocity.X / 540, -1, 1);
        if (floor && Abs(velocity.Y) > 85) impact.Y = Math.Clamp(velocity.Y / 540, -1, 1);
        if (bounceDelay <= 0 &&
            ((wall && Abs(velocity.X) > 130) || (floor && Abs(velocity.Y) > 130)))
        {
            bounceDelay = .12f;
            Sound?.Invoke(SoundCue.Bounce);
        }
        if (wall) velocity.X *= -.76f;
        if (floor)
        {
            if (velocity.Y is > 0 and < 85)
            {
                if (Kind == Activity.Yarn && velocity.Y > 12 && Abs(velocity.X) > 90 && rollDelay <= 0)
                {
                    Sound?.Invoke(SoundCue.YarnRoll);
                    rollDelay = .65f;
                }
                velocity.Y = 0;
            }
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

    private void Dart(bool released = false)
    {
        flightStart = center;
        side = center.X < extent.X / 2 ? 1 : -1;
        if (released && Abs(velocity.X) > 80 && center.X > 130 && center.X < extent.X - 130)
            side = Math.Sign(velocity.X);
        flight = duration = 2.35f + .36f * Sin(time * 1.53f);
        takeoff = new(115 * side, center.Y < 90 ? 100 : -80);
        if (released) takeoff += velocity * Min(.72f, 260 / Max(1, velocity.Length()));
        velocity = takeoff;
        float rise = center.Y < extent.Y / 2 ? 1 : -1;
        landing = Bound(center + new Vector2(side * (254 + 81 * Cos(time)), rise * (108 + 70 * Sin(time))));
        Sound?.Invoke(released ? SoundCue.ButterflyRelease : SoundCue.Flutter);
    }

    private void Flutter(float dt)
    {
        flight -= dt;
        if (flight < -1.3f) Dart();
        // A cubic takeoff inherits the hand's throw and comes to rest at the
        // perch. Bank into turns and fade the smaller wing strokes on landing.
        float p = 1 - Max(0, flight / duration);
        float arc = Sin(PI * p);
        var path = Vector2.Lerp(flightStart, landing, p * p * (3 - 2 * p)) +
            takeoff * (duration * p * (1 - p) * (1 - p));
        float lift = flightStart.Y < 110 ? 12 : -45;
        var drift = new Vector2(side * (19 * Sin(11 * p) + 9 * Sin(19 * p)),
            lift + 17 * Sin(17 * p) + 2 * Sin(79 * p));
        // Fade both displacement and its derivative at the two endpoints.
        var next = Bound(path + drift * (arc * arc * (ReducedMotion ? .2f : 1)));
        velocity = (next - center) / dt;
        center = next;
        float lean = Math.Clamp(velocity.X * .004f, -.82f, .82f);
        rotation += (lean - rotation) * (1 - Exp(-10 * dt));
    }

    private void BlowBubbles()
    {
        focus = 0;
        aim = -1;
        float vertical = center.Y > extent.Y / 2 ? -1 : 1;
        ReadOnlySpan<float> sizes = [1, .72f, 1.12f, .86f];
        ReadOnlySpan<float> heights = [0, 45, 12, 65];
        for (int i = 0; i < bubbles.Length; ++i)
        {
            ref var b = ref bubbles[i];
            b.Scale = sizes[i];
            b.Burst = 0;
            b.Center = BoundBubble(center + new Vector2(i * side * 64, heights[i] * vertical), b.Scale);
            // On a very small work area blow only as many as fit.
            b.Live = true;
            for (int j = 0; j < i; ++j)
                if (bubbles[j].Live && Vector2.Distance(b.Center, bubbles[j].Center) < 44) b.Live = false;
            b.Velocity = new((ReducedMotion ? 28 : 104 + i * 7) * side, -56 / b.Scale);
        }
    }

    private void FloatBubbles(float dt)
    {
        if (windup > 0 && (windup -= dt) <= 0) Pop(focus, byHand: false);
        for (int i = 0; i < bubbles.Length; ++i)
        {
            ref var b = ref bubbles[i];
            if (!b.Live)
            {
                b.Burst = Effects && !ReducedMotion ? Max(0, b.Burst - dt) : 0;
                continue;
            }
            if (i == aim || (i == focus && windup > 0)) continue;

            // Each film catches a different part of the draft. Ease into a
            // cushion of air above it and gently part nearby bubbles.
            float phase = i * 2.4f;
            float cushion = Math.Clamp((42 * b.Scale + 48 - b.Center.Y) / 48, 0, 1);
            float drift = ReducedMotion ? .2f : 1;
            var breeze = new Vector2(drift * 37 * Sin(time * 1.64f + phase),
                -46 / b.Scale + drift * 13 * Sin(time * 2.2f + phase) + 112 * cushion);
            for (int j = 0; j < bubbles.Length; ++j)
            {
                if (i == j || !bubbles[j].Live) continue;
                var apart = b.Center - bubbles[j].Center;
                float gap = apart.Length();
                if (gap < 60) breeze += apart * ((60 - gap) * 4 / Max(1, gap));
            }
            b.Velocity = Vector2.Lerp(b.Velocity, breeze, 1 - Exp(-(2.5f + 2 * cushion) * dt));
            b.Center = BoundBubble(b.Center + b.Velocity * dt, b.Scale);
        }
    }

    private void Pop(int index, bool byHand)
    {
        idle = windup = hover = 0;
        aim = -1;
        petDelay = byHand ? 3 : 1.1f;
        bubbles[index].Live = false;
        bubbles[index].Burst = Effects && !ReducedMotion ? .48f : 0;
        if (focus == index)
            for (int i = 0; i < bubbles.Length; ++i)
                if (bubbles[i].Live) { focus = i; break; }
        Sound?.Invoke(SoundCue.Pop);
    }

    private Vector2 BoundBubble(Vector2 point, float scale)
    {
        // Leave room for the full burst even at the display edge.
        var pad = new Vector2(42 * scale);
        return Vector2.Clamp(point, pad, extent - pad);
    }

    private Vector2 Bound(Vector2 point)
    {
        if (Kind == Activity.Bubble) return BoundBubble(point, 1);
        float pad = Kind switch
        {
            Activity.Butterfly => 36,
            Activity.Yarn => YarnFoot,
            _ => 16
        };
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
        if (Kind == Activity.Bubble)
        {
            for (int i = 0; i < bubbles.Length; ++i)
            {
                ref var b = ref bubbles[i];
                if (!b.Live && b.Burst <= 0) b.Art?.Hide();
                else
                {
                    // Each tiny sprite keeps its own fixed-size bitmap. No
                    // monitor-sized layer or reallocation as the group spreads.
                    b.Art ??= new ToyArt();
                    b.Art.Draw(origin + b.Center * dpi, dpi * b.Scale, BubblePose(i));
                }
            }
            return;
        }
        if (Kind == Activity.Football) art.Goal(area, dpi, side, goals, Effects && !ReducedMotion ? celebration : 0);
        art.Draw(Position, dpi, Appearance);
    }

    private ToyPose BubblePose(int i) => new(Kind, time + i * .6f, 0, side, 0, bubbles[i].Burst,
        0, ReducedMotion, Effects, Velocity: bubbles[i].Velocity);

    internal ToyPose Appearance => Kind == Activity.Bubble ? BubblePose(focus) :
        new(Kind, time, rotation, side, flight, celebration,
        (Kind == Activity.Yarn ? YarnFloor(new(center.X, Floor)) : Floor) - center.Y,
        ReducedMotion, Effects, held, hover, Kind == Activity.Yarn ? strand.Curve : null,
        velocity, impact, WingOpenness: wingOpenness);

    public void Hide()
    {
        art?.Hide();
        foreach (var b in bubbles) b.Art?.Hide();
        surfaces = [];
        nativePresses = 0;
        Active = held = dragged = yarnGrip = nativeDown = rawBubbleDown = autoDismiss = false;
    }

    public void Dispose()
    {
        Hide();
        art?.Dispose();
        foreach (var b in bubbles) b.Art?.Dispose();
    }
}
