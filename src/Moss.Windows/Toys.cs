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
    private IReadOnlyList<Rectangle> surfaces = [];
    private Rectangle area;
    private Vector2 extent, origin, previous, center, velocity, grip, grabPoint;
    private Vector2 flightStart, landing, takeoff, impact, bubblePointer;
    private const float FeintTime = .23f;
    private float feint, wingOpenness;
    private float dpi, time, rotation, retreat, idle, flight, duration, windup, celebration;
    private float pointerDelay, petDelay, bounceDelay, hover, gripTime, rollDelay;
    private int side, taps, goals;
    private bool held, dragged, nativeEdge, nativeDown, rawBubbleDown, autoDismiss;

    public bool Active { get; private set; }
    public Activity Kind { get; private set; }
    public int Tempo { get; set; } = 80;
    public bool ReducedMotion { get; set; }
    public bool Effects { get; set; } = true;
    public event Action<Act>? React;
    public event Action<SoundCue>? Sound;

    internal Vector2 Position => origin + center * dpi;
    internal Vector2 Contact { get; private set; }
    public bool Held => held;
    public bool CanGrab => Active && celebration <= 0;
    private float Reach => Kind switch
    {
        Activity.Butterfly => 34,
        Activity.Bubble => 18, // painted film and rim, excluding the clear space around the burst
        _ => held || velocity.LengthSquared() > 240 * 240 ? 31 : 25
    };
    public Rectangle HitBounds
    {
        get
        {
            if (!CanGrab) return Rectangle.Empty;
            int r = (int)Ceiling(Reach * dpi);
            return new((int)Round(Position.X) - r, (int)Round(Position.Y) - r, 2 * r, 2 * r);
        }
    }

    public bool HitTest(Point screen)
    {
        var hit = HitBounds;
        if (!hit.Contains(screen)) return false;
        float u = (2f * (screen.X - hit.Left) + 1 - hit.Width) / hit.Width;
        float v = (2f * (screen.Y - hit.Top) + 1 - hit.Height) / hit.Height;
        return u * u + v * v <= 1;
    }

    // Native edges can both arrive between frames. Process them immediately,
    // then discard the duplicate raw button packet on the next poll.
    public void Press(Point screen)
    {
        if (held || !HitTest(screen)) return;
        nativeEdge = nativeDown = true;
        previous = (new Vector2(screen.X, screen.Y) - origin) / dpi;
        Grab(previous);
    }

    public void Release(Point screen)
    {
        nativeDown = false;
        if (!held) return;
        nativeEdge = true;
        previous = (new Vector2(screen.X, screen.Y) - origin) / dpi;
        var start = center;
        MoveGrip(previous, false, 1f / 60);
        Roll(center - start);
    }

    public void CancelGrab()
    {
        // Capture was lost, so there is no release point or throw impulse.
        if (held) Hide();
        nativeDown = nativeEdge = rawBubbleDown = false;
    }

    private float Floor => extent.Y - (Kind is Activity.Yarn or Activity.VillainBall ? YarnFoot : 16);
    private float DistanceAhead => side > 0 ? extent.X - center.X : center.X;
    private bool AtRest => Kind == Activity.Yarn && !held && velocity == default && taps >= 2;

    public void Toss(Activity kind, Point cursor, Rectangle area, float dpiScale, bool automatic = false)
    {
        Hide();
        if (kind is not (Activity.Yarn or Activity.Football or Activity.Bubble or Activity.Butterfly or Activity.VillainBall) ||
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
        Contact = Position;
        side = center.X < extent.X / 2 ? 1 : -1;
        time = rotation = retreat = idle = flight = windup = celebration = bounceDelay = hover = rollDelay = 0;
        feint = wingOpenness = 0;
        impact = default;
        taps = goals = 0;
        pointerDelay = .22f;
        petDelay = kind == Activity.Bubble ? 4 : .55f;
        Active = true;
        velocity = kind switch
        {
            Activity.Football => new(355 * side, -205),
            Activity.VillainBall => new(390 * side, -285),
            Activity.Bubble => new(160 * side, -70),
            _ => new(675 * side, -390)
        };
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
        bool close = HitTest(new((int)Round(real.Position.X), (int)Round(real.Position.Y)));
        bool left = (real.Held & Buttons.Left) != 0;
        bool press = rawFallback && !nativeEdge && close && (real.Pressed & Buttons.Left) != 0;
        rawBubbleDown = left && (rawBubbleDown || (press && Kind == Activity.Bubble));
        // A held button after native release is a *new* drag. Never consume it.
        bool usedLeft = nativeDown || (nativeEdge && !left) || held || press || rawBubbleDown;
        nativeEdge = false;
        if (!usedLeft && ((real.Pressed | real.Held) & Buttons.Left) != 0)
        {
            Hide();
            return real;
        }
        HandlePointer(real, cursor, dt, close, press, usedLeft);
        if (usedLeft)
            real = real with { Held = real.Held & ~Buttons.Left, Pressed = real.Pressed & ~Buttons.Left };
        previous = cursor;
        if (!Active) return real;

        // Integrate the flight in short steps even after an idle frame.
        int count = (int)Ceiling(dt * 120);
        bool aiming = Kind == Activity.Bubble && close && hover > 0;
        for (int i = 1; i <= count && Active; ++i)
        {
            float step = dt / count;
            impact *= Exp(-19 * step);
            // Slow free flight for an approaching hand without stretching
            // the contact frame of a paw animation already in progress.
            if (!held && !wasHeld && !aiming) Advance(hover > 0 && CanGrab && windup <= 0 ? step * .1f : step);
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
        // With bursts off, a popped bubble has no remaining visible frames.
        // Consume the original down above before retiring its overlay.
        if ((idle >= 25 && !held) || (Kind == Activity.Bubble && celebration > 0 && (!Effects || ReducedMotion)))
        {
            Hide();
            return real;
        }

        float size = float.IsFinite(petScale) ? Math.Clamp(petScale / dpi, .35f, 2) : .56f;
        // The follower tracks from its chest, 40 units above its feet.
        // Track a bouncing ball along the turf instead of flying up after it.
        Vector2 target = center;
        if (Kind is Activity.Football or Activity.VillainBall && !held) target.Y = Floor + 7 - 40 * size;
        Vector2 chest = (petGround - origin) / dpi - Vector2.UnitY * (40 * size);
        if (!held && hover <= 0 && !AtRest && real.Held == Buttons.None && petDelay <= 0 &&
            windup <= 0 && celebration <= 0 && feint <= 0 && Vector2.Distance(target, chest) < 44 * size + 16)
            MeetPet(chest.X);

        if (!AtRest || center != start || strand.Moving) Draw();
        return AtRest ? real : real with { Position = origin + target * dpi, Toy = true };
    }

    private void HandlePointer(PointerSample real, Vector2 cursor, float dt, bool close, bool press, bool usedLeft)
    {
        Vector2 delta = cursor - previous;
        float before = Vector2.Distance(previous, center);
        float distance = Vector2.Distance(cursor, center);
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
            if (celebration > 0) return;
            if (press)
            {
                Grab(cursor);
                if (!down && held) MoveGrip(cursor, false, dt);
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
                if (close && (hover > 0 || (pointerDelay <= 0 && delta != default)))
                {
                    hover = .44f;
                    windup = 0;
                    // A stationary aim keeps a selected bubble in play.
                    if (!autoDismiss || delta != default) idle = 0;
                }
            }
            if (Kind is Activity.Yarn or Activity.Football or Activity.VillainBall && touches && !close && along < 1 &&
                delta.Length() > dt * 210)
            {
                idle = retreat = windup = hover = feint = 0;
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

    private void Grab(Vector2 cursor)
    {
        idle = retreat = windup = hover = gripTime = feint = 0;
        autoDismiss = false;
        impact = default;
        taps = 0;
        if (Kind == Activity.Bubble) { Pop(); return; }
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
            else if (dragged || gripTime > .23f)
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

    private void MeetPet(float petX)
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
        if (Kind == Activity.VillainBall)
        {
            if (velocity.Y != 0 || Abs(velocity.X) > 190 || center.Y < Floor) return;
            if (taps < 2)
            {
                // Look away, crouch, then dodge the approaching paw. If
                // cornered, leap back over the pet instead of into a wall.
                side = center.X < petX ? -1 : 1;
                if (DistanceAhead < Min(235, extent.X / 2)) side = -side;
                velocity = default;
                feint = FeintTime;
                return;
            }
        }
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
            if (Kind is Activity.Bubble or Activity.VillainBall || goals == 3)
            {
                if (goals == 3) Sound?.Invoke(SoundCue.Victory);
                Hide();
                return;
            }
            side = -side;
            velocity = new(350 * side, -240);
            petDelay = .6f;
        }
        if (feint > 0)
        {
            feint -= dt;
            if (feint > 0) return;
            ++taps;
            idle = 0;
            petDelay = .48f;
            velocity = ReducedMotion ? new(235 * side, -120) : new((taps == 1 ? 410 : 335) * side, -280);
            Sound?.Invoke(SoundCue.Jump);
        }
        if (windup > 0)
        {
            windup -= dt;
            if (windup > 0) return;
            petDelay = .65f;
            if (Kind == Activity.Bubble) { Pop(); return; }
            if (Kind == Activity.VillainBall)
            {
                idle = 0;
                celebration = 1.25f;
                Sound?.Invoke(SoundCue.Victory);
                return;
            }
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
        if (Kind == Activity.Bubble)
        {
            // A cushion of air near the ceiling brings the film gently
            // back down. It can float here until a paw or hand arrives.
            float cushion = Math.Clamp((76 - center.Y) / 52, 0, 1);
            float drift = ReducedMotion ? .2f : 1;
            var breeze = new Vector2(drift * 63 * Sin(time * 2.5f),
                -49 + drift * 16 * Sin(time * 3) + 108 * cushion);
            velocity = Vector2.Lerp(velocity, breeze, 1 - Exp(-(2 + 2 * cushion) * dt));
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
        if (Kind != Activity.Bubble && bounceDelay <= 0 &&
            ((wall && Abs(velocity.X) > 130) || (floor && Abs(velocity.Y) > 130)))
        {
            bounceDelay = .12f;
            Sound?.Invoke(SoundCue.Bounce);
        }
        if (wall) velocity.X *= -.76f;
        if (floor)
        {
            if (Kind != Activity.Bubble && velocity.Y is > 0 and < 85)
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
                velocity.Y *= Kind switch { Activity.Yarn => -.43f, Activity.VillainBall => -.52f, _ => -.64f };
                if (Kind == Activity.Yarn) velocity.X *= .87f;
                else if (Kind == Activity.Football) velocity.X *= .97f;
                else if (Kind == Activity.VillainBall) velocity.X *= .84f;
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

    private void Pop()
    {
        windup = hover = 0;
        celebration = .48f;
        Sound?.Invoke(SoundCue.Pop);
    }

    private Vector2 Bound(Vector2 point)
    {
        if (Kind == Activity.VillainBall)
            return Vector2.Clamp(point, new(20, 23), extent - new Vector2(20, YarnFoot));
        // The outer sparkles of a burst reach 40 logical pixels from
        // the center. Keep the entire effect on this work area.
        float pad = Kind switch
        {
            Activity.Bubble => 42,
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
        if (Kind == Activity.Football) art.Goal(area, dpi, side, goals, Effects && !ReducedMotion ? celebration : 0);
        art.Draw(Position, dpi, Appearance);
    }

    internal ToyPose Appearance => new(Kind, time, rotation, side, flight, celebration,
        (Kind == Activity.Yarn ? YarnFloor(new(center.X, Floor)) : Floor) - center.Y,
        ReducedMotion, Effects, held, hover, Kind == Activity.Yarn ? strand.Curve : null,
        velocity, impact, feint > 0 ? 1 - feint / FeintTime : 0, wingOpenness);

    public void Hide()
    {
        art?.Hide();
        surfaces = [];
        Active = held = dragged = nativeEdge = nativeDown = rawBubbleDown = autoDismiss = false;
    }

    public void Dispose()
    {
        Hide();
        art?.Dispose();
    }
}
