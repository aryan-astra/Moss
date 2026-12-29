using System.Numerics;
using Moss.Core;
using Moss.Windows;

public static class ToyChecks
{
    static readonly Activity[] Kinds = [Activity.Yarn, Activity.Football, Activity.Bubble, Activity.Butterfly];

    public static void Run()
    {
        // No windows or desktop input. Feed the actual controller back into
        // the actual follower on a secondary display, including its raw events.
        for (int i = 0; i < Roster.Companions.Count; i++)
        {
            var pet = Roster.Companions[i];
            var options = new Preferences
            {
                Pet = pet.Pet, Guest = pet.Guest, Breed = pet.Breed,
                Gap = 80, Size = (i % 3) switch { 0 => 36, 1 => 56, _ => 160 },
                Tempo = i % 2 == 0 ? 50 : 150, ReducedMotion = i % 3 == 0
            };
            foreach (var kind in Kinds) Chase(kind, options, i % 2 == 0 ? 1 : 1.75f);
        }
        CheckInput();
        CheckCapture();
        CheckYarnGrip();
        CheckNativeOwnership();
        CheckPointerMotion();
        CheckBubble();
        CheckStrand();
        CheckLedges();
        CheckIndividualBubbles();
        CheckCushion();
        CheckArt();
    }

    static void CheckYarnGrip()
    {
        const float dpi = 1.5f, dt = 1f / 60;
        var area = new Rectangle(-2400, -120, 2400, 1350);
        var start = new Point(-1200, 510);
        var options = new Preferences { Pet = Species.BlackCat, Size = 75 };
        using var toy = new Toys(onDesktop: false, nativeCapture: true);
        var follower = new Follower(17);
        var frame = follower.Step(new(new(start.X, start.Y)), options, 0, dpi);
        PointerSample Tick(Point at, Buttons edge = Buttons.None)
        {
            // Native capture owns the press even if the raw poll missed it.
            var sample = toy.Update(new(new(at.X, at.Y), Pressed: edge), dt, area, dpi,
                frame.Origin, options.Size * .01f * dpi);
            frame = follower.Step(sample, options, dt, dpi);
            return sample;
        }

        toy.Toss(Activity.Yarn, start, area, dpi);
        var hand = new Point(start.X + 15, start.Y);
        toy.Press(hand);
        if (Tick(hand, Buttons.Left).Pressed != Buttons.None || frame.Pose.Action is Act.Left or Act.Drag)
            throw new Exception("A yarn tap started a strike or grip");
        hand.X += 4;
        if (Tick(hand).Held != Buttons.None) throw new Exception("Sub-threshold jitter caught the yarn");
        hand.X++;
        if (Tick(hand).Held != Buttons.Left || frame.Pose.Action != Act.Drag)
            throw new Exception("A slow yarn drag waited for a second gesture");

        foreach (int direction in new[] { 1, -1 })
        {
            for (int i = 0; i < 60; i++)
            {
                hand.X += direction * 6;
                var sample = Tick(hand);
                if (sample.Position != new Vector2(hand.X - 15, hand.Y) || frame.Pose.Action != Act.Drag)
                    throw new Exception("Turning lost the yarn or changed its grab point");
            }
            var paw = toy.PawTarget(follower.GripPoint, frame.Pose.Heading, follower.Grip);
            float inset = direction * (toy.Position.X - paw.X) / dpi;
            if (follower.Grip != 1 || frame.Pose.SupportPaw != 0 || inset is < 9 or > 14)
                throw new Exception($"Both paws must meet the near side of the yarn ({inset})");
        }
        toy.Release(hand);
        var released = Tick(hand, Buttons.Left);
        if ((released.Pressed | released.Held) != Buttons.None || follower.Grip is <= 0 or >= 1)
            throw new Exception("A yarn throw replayed the press or snapped the grip");
        float offset = toy.PawTarget(default, frame.Pose.Heading, follower.Grip).Length() / dpi;
        if (offset is <= 9 or >= 11) throw new Exception("Yarn contact snapped off the rim on release");
        for (int i = 0; i < 15; i++) Tick(hand);
        if (follower.Grip != 0 || toy.Position.X >= released.Position.X)
            throw new Exception("The flying yarn stuck to the paws or lost its momentum");
        if (Tick(Center(toy.HitBounds), Buttons.Right).Pressed != Buttons.Right ||
            !toy.Active || toy.PawTarget(default, 0, 1) != default)
            throw new Exception("A new gesture inherited the previous yarn grip");

        toy.Toss(Activity.Yarn, start, area, dpi);
        toy.Press(start);
        for (int i = 0; i < 32; i++) Tick(start);
        if (frame.Pose.Action != Act.Drag || follower.Grip != 1)
            throw new Exception("A stationary long hold never cupped the yarn");
        toy.CancelGrab();
        if (Tick(start).Toy || toy.PawTarget(default, 0, 1) != default)
            throw new Exception("Cancelled yarn kept its paw target");
    }

    static void CheckNativeOwnership()
    {
        var area = new Rectangle(0, 0, 1800, 1050);
        var start = new Point(720, 310);
        var click = new PointerSample(new(720, 310), Buttons.Left, Buttons.Left);
        using var toy = new Toys(onDesktop: false, nativeCapture: true);
        var cues = new List<SoundCue>();
        toy.Sound += cues.Add;
        PointerSample Tick(PointerSample sample, float dt = .016f) =>
            toy.Update(sample, dt, area, 1, new(3000, 3000), 1);

        foreach (var kind in Kinds)
        {
            toy.Toss(kind, start, area, 1);
            // A drag started in another app can cross the sprite before polling.
            if (Tick(click) != click || toy.Held) throw new Exception($"{kind} took a foreign press");
            if (kind == Activity.Bubble) continue;

            toy.Toss(kind, start, area, 1);
            toy.Press(start);
            int before = cues.Count;
            toy.CancelGrab();
            toy.Release(start);
            if (toy.Active || toy.Held || cues.Count != before)
                throw new Exception($"Lost capture turned into a throw for {kind}");

            toy.Toss(kind, start, area, 1);
            toy.Press(start);
            Tick(click);
            for (int i = 0; i < 106; ++i) Tick(new(click.Position, Buttons.Left), .25f);
            if (!toy.Held || toy.Position != click.Position) throw new Exception($"{kind} timed out in hand");
            Tick(new(new(870, 260), Buttons.Left));
            toy.Release(new(870, 260));
            Tick(new(new(1036, 228)));
            if (!toy.Active || toy.Held || toy.Position.X <= 870)
                throw new Exception($"Flick follow-through dismissed {kind}");
        }

        toy.Toss(Activity.Football, start, area, 1);
        toy.Press(start);
        toy.Release(start);
        var foreign = click with { Position = new(120, 120) };
        if (Tick(foreign) != foreign) throw new Exception("A native release masked another application's press");

        toy.Toss(Activity.Bubble, start, area, 1);
        Tick(new(click.Position), .25f);
        var point = new Point((int)toy.Position.X, (int)toy.Position.Y);
        var touch = new Vector2(point.X, point.Y);
        Tick(new(touch));
        for (int i = 0; i < 106; ++i) Tick(new(touch), .25f);
        if (!toy.HitTest(point) || !toy.CanGrab || cues.Contains(SoundCue.Pop))
            throw new Exception("Bubble expired or popped before the aimed click");
        toy.Press(point);
        var result = Tick(click with { Position = touch });
        if (result.Pressed != Buttons.None || result.Held != Buttons.None ||
            cues.Count(c => c == SoundCue.Pop) != 1 || toy.HitTest(point) || !toy.CanGrab)
            throw new Exception("Aimed click missed, replayed the pop or triggered a swat");
        toy.Release(point);
        if (Tick(foreign) != foreign) throw new Exception("A burst bubble swallowed a new drag");

        // Two complete native clicks can reach two different windows before
        // the first poll. The raw buffer replays one down on each tick.
        cues.Clear();
        toy.Toss(Activity.Bubble, start, area, 1);
        var raw = new DesktopInput.PressBuffer();
        foreach (var bounds in new[] { toy.Targets.Second, toy.Targets.Fourth })
        {
            var at = Center(bounds);
            toy.Press(at);
            toy.Release(at);
            raw.Add(1);
            raw.Add(2);
        }
        for (int i = 0; i < 2; ++i)
        {
            var packet = new PointerSample(foreign.Position, Pressed: raw.Take(Buttons.None));
            var filtered = Tick(packet);
            if (packet.Pressed != Buttons.Left || !filtered.Toy || filtered.Pressed != Buttons.None ||
                toy.Targets.First.IsEmpty || toy.Targets.Third.IsEmpty ||
                !toy.Targets.Second.IsEmpty || !toy.Targets.Fourth.IsEmpty ||
                cues.Count(c => c == SoundCue.Pop) != 2)
                throw new Exception("Rapid native clicks leaked a press or dismissed the remaining bubbles");
        }
        var outside = foreign with { Held = Buttons.None };
        if (Tick(outside) != outside || toy.Active) throw new Exception("The next real click was swallowed");

        foreach (bool cancel in new[] { false, true })
        {
            toy.Toss(Activity.Bubble, start, area, 1);
            toy.Press(start);
            if (cancel) toy.CancelGrab();
            else toy.Release(start);
            var next = cancel ? outside : foreign;
            if (Tick(next) != next || toy.Active)
                throw new Exception("A cancelled bubble or new drag retained a raw press");
        }
    }

    static void CheckPointerMotion()
    {
        var area = new Rectangle(-2400, -130, 2400, 1350);
        var start = new Point(-1350, 540);
        var away = new PointerSample(new(-1875, 620));
        using var toy = new Toys(onDesktop: false, nativeCapture: true);
        PointerSample Tick(PointerSample sample) => toy.Update(sample, .016f, area, 1.5f, default, .84f);
        foreach (var kind in Kinds)
        {
            toy.Toss(kind, start, area, 1.5f);
            if (!Tick(away).Toy || !toy.Active) throw new Exception($"Hand movement dismissed selected {kind}");
            for (int i = 0; i < 20; ++i) Tick(away);
            Tick(new(toy.Position));
            var point = new Point((int)toy.Position.X, (int)toy.Position.Y);
            toy.Press(point);
            if (kind == Activity.Bubble ? toy.HitTest(point) || !toy.CanGrab : !toy.Held)
                throw new Exception($"Could not interact with {kind} after a return sweep");
            toy.Release(point);

            toy.Toss(kind, start, area, 1.5f, automatic: true);
            if (Tick(away) != away || toy.Active)
                throw new Exception($"Unattended {kind} did not yield to resumed work");
        }
        toy.Toss(Activity.Yarn, start, area, 1.5f, automatic: true);
        toy.Press(start);
        toy.Release(start);
        for (int i = 0; i < 20; ++i) Tick(new(new(start.X, start.Y)));
        if (!Tick(away).Toy) throw new Exception("A player who joined a surprise game lost it on retreat");
    }

    static void CheckBubble()
    {
        var area = new Rectangle(-2400, -130, 2400, 1350);
        const float dpi = 1.5f;
        var start = new Point(-1200, 500);
        using var toy = new Toys(onDesktop: false);
        int pops = 0, pounces = 0;
        toy.Sound += cue => { if (cue == SoundCue.Pop) ++pops; };
        toy.React += act => { if (act == Act.Pounce) ++pounces; };
        void Tick(Vector2 pointer) =>
            toy.Update(new(pointer), .05f, area, dpi, toy.Position + new Vector2(0, 40 * dpi), dpi);

        // A hand repeatedly crosses the film while the pet is close enough
        // to pop it. Neither crossing nor stopping to aim is a click.
        toy.Toss(Activity.Bubble, start, area, dpi);
        for (int i = 0; i < 120; ++i)
            Tick(toy.Position + new Vector2(i % 2 == 0 ? -160 : 160, 0));
        var aim = toy.Position;
        for (int i = 0; i < 530; ++i) Tick(aim);
        if (!toy.CanGrab || pops != 0 || pounces != 0 || toy.Position != aim)
            throw new Exception("A bubble popped or slipped away while the player aimed");
        for (int i = 0; i < 320 && toy.Active; ++i) Tick(new(start.X + 350, start.Y));
        if (toy.Active || pops != 4 || pounces != 4)
            throw new Exception("The pet did not pounce on each unattended bubble once");

        foreach (var edge in new[] { area.Location, new Point(area.Right - 1, area.Bottom - 1) })
        {
            toy.Toss(Activity.Bubble, edge, area, dpi);
            for (int i = 0; i < 4; ++i)
            {
                var bounds = toy.Targets[i];
                int margin = (int)(bounds.Width / 2f * 40 / 18);
                if (bounds.IsEmpty || !Rectangle.Inflate(area, -margin, -margin).Contains(Center(bounds)))
                    throw new Exception("The bubble burst would be clipped at the edge of the display");
            }
        }

        foreach (bool reduced in new[] { false, true })
        {
            toy.ReducedMotion = reduced;
            toy.Effects = reduced;
            toy.Toss(Activity.Bubble, start, area, dpi);
            for (int i = 0; i < 4; ++i)
            {
                var point = Center(toy.Targets[i]);
                toy.Press(point);
                toy.Release(point);
            }
            for (int i = 0; i < 2; ++i)
            {
                var result = toy.Update(new(new(start.X, start.Y), Pressed: Buttons.Left),
                    .016f, area, dpi, default, dpi);
                if (!toy.HitBounds.IsEmpty || result.Toy || result.Pressed != Buttons.None)
                    throw new Exception("An invisible burst kept control of the desktop or leaked a click");
            }
            if (toy.Active) throw new Exception("The burst outlasted the last raw click");
        }
    }

    static void CheckCapture()
    {
        var area = new Rectangle(-2400, -130, 2400, 1350);
        var start = new Point(-1350, 540);
        const float dpi = 1.5f;
        using var toy = new Toys(onDesktop: false);
        List<SoundCue> cues = [];
        toy.Sound += cues.Add;
        PointerSample Tick(PointerSample sample, float dt = .016f) =>
            toy.Update(sample, dt, area, dpi, new(3000, 3000), dpi);
        foreach (var kind in Kinds)
        {
            cues.Clear();
            toy.Toss(kind, start, area, dpi);
            Tick(new(new(start.X, start.Y)), .12f);
            var bounds = toy.HitBounds;
            bool invalidSize = kind == Activity.Bubble ? bounds.Width != 36 * dpi : bounds.Width < 40 * dpi;
            if (bounds.Width != bounds.Height || invalidSize || toy.HitTest(bounds.Location))
                throw new Exception($"Invalid {kind} hit area");
            var press = new Point(bounds.Right - 1, bounds.Top + bounds.Height / 2);
            if (!toy.HitTest(press)) throw new Exception($"Lost {kind} target edge");
            toy.Press(press);
            var raw = new PointerSample(new(press.X, press.Y), Buttons.Left | Buttons.Right,
                Buttons.Left | Buttons.Middle, 2, true, true);
            var next = Tick(raw);
            if (next.Held != Buttons.Right || next.Pressed != Buttons.Middle || next.Wheel != 2 ||
                !next.Busy || !next.Volume) throw new Exception($"Capture lost unrelated {kind} input");
            if (kind == Activity.Bubble)
            {
                if (!toy.CanGrab || toy.Held || toy.HitTest(press) || cues.Count(c => c == SoundCue.Pop) != 1)
                    throw new Exception("A pop must retire only the selected bubble immediately");
                toy.Release(press);
                continue;
            }
            var before = toy.Position;
            var moved = new Point(press.X + 130, press.Y - 95);
            var carried = Tick(new(new(moved.X, moved.Y), Buttons.Left));
            if (carried.Held != (kind == Activity.Yarn ? Buttons.Left : Buttons.None))
                throw new Exception($"Unexpected paw grip on {kind}");
            var release = toy.Position;
            if (!toy.Held || Vector2.Distance(release, before + new Vector2(130, -95)) > .01f)
                throw new Exception($"Dropped {kind} during capture");
            toy.Release(moved);
            Tick(new(new(moved.X, moved.Y), Pressed: Buttons.Left));
            if (toy.Held || release == toy.Position || cues.Count(c =>
                    c is SoundCue.Grab or SoundCue.ButterflyCatch or SoundCue.YarnGrab) != 1)
                throw new Exception($"Duplicate press or stuck {kind} on release");
            if (kind == Activity.Butterfly && cues.Last() != SoundCue.ButterflyRelease)
                throw new Exception("Butterfly did not fly from hand");
        }
        toy.Toss(Activity.Bubble, start, area, dpi);
        Tick(new(new(start.X, start.Y)), .25f);
        Tick(new(toy.Position));
        if (!toy.CanGrab || cues.Last() == SoundCue.Pop) throw new Exception("The pointer alone popped a bubble");
        toy.Toss(Activity.Football, start, area, dpi);
        Tick(new(new(start.X, start.Y)), .25f);
        var approach = toy.Position;
        Tick(new(approach));
        Tick(new(approach), .16f);
        if (Vector2.Distance(toy.Position, approach) > 18 * dpi) throw new Exception("Approach batted ball away");
        toy.Hide();
        if (toy.Held || toy.CanGrab || !toy.HitBounds.IsEmpty) throw new Exception("Grab target survived hide");
    }

    static void CheckStrand()
    {
        var strand = new YarnStrand();
        strand.Reset(new(60, 79), new(120, 96));
        if (strand.Curve.Any(p => Math.Abs(p.X) > 57 || p.Y > 14))
            throw new Exception("Loose end escaped a small work area on toss");
        Vector2 extent = new(1200, 900), hand = new(400, 300);
        strand.Reset(hand, extent);
        if (strand.Curve[^1].X > -45) throw new Exception("Loose end started ahead of the toss");
        // The trailing end can touch a ledge while the ball is still held above it.
        Rectangle[] shelf = [new(-1750, 390, 1350, 21)];
        for (int i = 0; i < 180; i++)
            strand.Step(hand, extent, 1 / 120f, shelf, new(-2000, -120), 1.5f, false);
        if (strand.Curve[^1].Y != 37 || strand.Curve.Any(p => p.Y > 37.01f))
            throw new Exception("Yarn passed through a supporting window");
        for (int i = 0; i < 20; i++)
        {
            hand.Y += 4;
            strand.Step(hand, extent, 1 / 120f, shelf, new(-2000, -120), 1.5f, false);
            for (int j = 1; j < strand.Curve.Length; j++)
            {
                var a = strand.Curve[j - 1];
                var b = strand.Curve[j];
                if (Vector2.Distance(new(a.X, a.Y), new(b.X, b.Y)) > 4.69f)
                    throw new Exception("Thread snagged on a window during a downward drag");
            }
        }
        for (int i = 0; i < 480; i++) strand.Step(hand, extent, 1 / 120f, [], default, 1, false);
        var end = strand.Curve[^1];
        if (MathF.Abs(end.X) > 3 || end.Y < 68 || strand.Moving)
            throw new Exception("Suspended yarn did not settle vertically");
        for (int i = 0; i < 25; i++)
        {
            hand.X += 5;
            strand.Step(hand, extent, 1 / 120f, [], default, 1, false);
        }
        if (strand.Curve[^1].X > -20) throw new Exception("Yarn did not trail a moving hand");
        for (int i = 0; i < 260; i++)
        {
            hand = new(i < 6 ? 960 : 300, 883);
            strand.Step(hand, extent, i % 2 == 0 ? .005f : .008f, [], default, 1, false);
            foreach (var p in strand.Curve)
                if (!float.IsFinite(p.X + p.Y) || p.Y > 14.01f ||
                    new Vector2(p.X, p.Y).Length() > YarnStrand.Reach + 4)
                    throw new Exception("Strand escaped floor or stretched after a large drag");
        }
    }

    static void Chase(Activity kind, Preferences options, float dpi)
    {
        var area = new Rectangle(-2688, -80, 2688, 1512);
        var cursor = new Point(options.Tempo == 50 ? area.Left + 9 : area.Right - 9, area.Bottom - 2);
        var pointer = new PointerSample(new(cursor.X, cursor.Y));
        using var toy = new Toys(onDesktop: false) { Tempo = options.Tempo, ReducedMotion = options.ReducedMotion };
        var follower = new Follower();
        var pet = follower.Step(pointer, options, 0, dpi);
        List<Act> actions = [];
        List<SoundCue> cues = [];
        toy.React += actions.Add;
        toy.React += follower.Play;
        toy.Sound += cues.Add;
        toy.Toss(kind, cursor, area, dpi);
        bool contact = false;
        float elapsed = 0;
        for (int i = 0; toy.Active && elapsed < 70; i++)
        {
            float dt = i % 7 == 0 ? .066f : .016f;
            elapsed += dt;
            var next = toy.Update(pointer, dt, area, dpi, pet.Origin, options.Size * .01f * dpi);
            pet = follower.Step(next, options, dt, dpi);
            contact |= pet.Contact > .7f && pet.Pose.Action is Act.Pounce or Act.Kick;
            if (!area.Contains((int)toy.Position.X, (int)toy.Position.Y) || !float.IsFinite(pet.Origin.LengthSquared()))
                throw new Exception($"{kind} left the display");
            if (!toy.Active && next != pointer) throw new Exception($"{kind} kept the cursor after play");
        }
        bool played = kind switch
        {
            Activity.Yarn => contact && actions.Count(a => a == Act.Pounce) == 2,
            Activity.Football => contact && cues.Contains(SoundCue.Bounce) && cues.Contains(SoundCue.Kick)
                && cues.Count(c => c == SoundCue.Goal) == 3 && cues.Last() == SoundCue.Victory,
            Activity.Bubble => contact && actions.Count(a => a == Act.Pounce) == 4
                && cues.Count(c => c == SoundCue.Pop) == 4 && elapsed is >= 4 and < 25,
            Activity.Butterfly => actions.Contains(Act.Wave) && cues.Count(c => c == SoundCue.Flutter) >= 2,
            _ => false
        };
        if (!played || toy.Active) throw new Exception($"{Roster.Current(options).Name} failed to finish {kind} at {dpi}x");
    }

    static void CheckInput()
    {
        var area = new Rectangle(0, 0, 1600, 900);
        var start = new Point(800, 450);
        var pointer = new PointerSample(new(start.X, start.Y));
        using var toy = new Toys(onDesktop: false);
        List<SoundCue> cues = [];
        toy.Sound += cues.Add;
        PointerSample Tick(PointerSample input, float dt = .02f) => toy.Update(input, dt, area, 1, default, 1);
        foreach (var kind in Kinds)
        {
            toy.Toss(kind, start, area, float.NaN);
            if (toy.Active) throw new Exception("Invalid DPI accepted");
            toy.Toss(kind, start, area, 1);
            var target = Tick(pointer, float.NaN);
            if (!target.Toy || !float.IsFinite(target.Position.LengthSquared())) throw new Exception("Invalid toy clock");
            if (toy.Update(pointer, .016f, area, 1.25f, default, 1) != pointer || toy.Active)
                throw new Exception("DPI change kept a stale toy");
            toy.Toss(kind, start, area, 1);
            var other = new Rectangle(-1600, 0, area.Width, area.Height);
            if (toy.Update(pointer, .016f, other, 1, default, 1) != pointer || toy.Active)
                throw new Exception("A toy followed the pointer to another display");
            toy.Toss(kind, start, area, 1);
            var click = new PointerSample(new(80, 80), Pressed: Buttons.Right);
            if (Tick(click) != click || toy.Active) throw new Exception("Off-toy press did not return to cursor");
        }
        foreach (var kind in new[] { Activity.Yarn, Activity.Football })
        {
            cues.Clear();
            toy.Toss(kind, start, area, 1);
            var down = new PointerSample(new(806, 452), Buttons.Left, Buttons.Left, 1, true, true);
            if (Tick(down) != (down with { Position = pointer.Position, Held = Buttons.None,
                Pressed = Buttons.None, Toy = true }))
                throw new Exception("Grab leaked a swat or consumed another pointer event");
            var drag = new PointerSample(new(1010, 380), Buttons.Left);
            Tick(drag);
            if (toy.Position != new Vector2(1004, 378)) throw new Exception("Lost grip offset");
            var release = drag with { Held = Buttons.None };
            Tick(release);
            Tick(release);
            SoundCue[] expected = kind == Activity.Yarn
                ? [SoundCue.YarnToss, SoundCue.YarnGrab, SoundCue.Drag, SoundCue.YarnToss]
                : [SoundCue.Toss, SoundCue.Grab, SoundCue.Drag, SoundCue.Drop];
            if (toy.Position.X < 1012 || !cues.SequenceEqual(expected))
                throw new Exception("Throw did not preserve pointer momentum");
        }
        // Small successive movements must not turn a deliberate drag into a kick.
        cues.Clear();
        toy.Toss(Activity.Football, start, area, 1);
        Tick(pointer with { Held = Buttons.Left, Pressed = Buttons.Left });
        for (int x = 801; x <= 816; x++) Tick(new(new(x, 450), Buttons.Left), .008f);
        Tick(new(new(816, 450)));
        if (!cues.Contains(SoundCue.Drag) || cues.Last() != SoundCue.Drop)
            throw new Exception("Slow drag became a tap");

        // Both samples miss the ball but the segment between them hits it.
        toy.Toss(Activity.Yarn, start, area, 1);
        Tick(pointer, .25f);
        var approach = toy.Position + Vector2.Normalize(pointer.Position - toy.Position) * 24;
        Tick(new(approach));
        var through = Vector2.Normalize(toy.Position - approach);
        Tick(new(toy.Position + through * 240));
        if (!toy.Active || cues.Last() != SoundCue.Bounce) throw new Exception("Missed a swipe between frames");
        Tick(new(toy.Position + through * 440));
        if (!toy.Active) throw new Exception("Follow-through after a swipe dismissed a moving toy");

        toy.Toss(Activity.Bubble, start, area, 1);
        Tick(pointer with { Pressed = Buttons.Left });
        if (cues.Last() != SoundCue.Pop) throw new Exception("Missed a complete click between frames");
        toy.Toss(Activity.Bubble, start, area, 1);
        Tick(pointer with { Held = Buttons.Left, Pressed = Buttons.Left });
        if (Tick(pointer with { Held = Buttons.Left }).Held != Buttons.None)
            throw new Exception("A held bubble press leaked into the follower on the next frame");
        toy.Toss(Activity.Butterfly, start, area, 1);
        Tick(pointer with { Pressed = Buttons.Left });
        if (!cues.TakeLast(2).SequenceEqual([SoundCue.ButterflyCatch, SoundCue.ButterflyRelease]))
            throw new Exception("Butterfly did not respond to a quick catch");
    }

    static void CheckLedges()
    {
        var area = new Rectangle(-2400, -130, 2400, 1350);
        var cursor = new Point(-2100, 620);
        var upper = new Rectangle(area.Left, 581, area.Width, 110);
        var lower = new Rectangle(area.Left, 920, area.Width, 160);
        const float dpi = 1.5f, radius = 17 * dpi;
        using var toy = new Toys(onDesktop: false);
        void Tick(float dt) => toy.Update(new(new(cursor.X, cursor.Y)), dt, area, dpi, new(3000, 3000), dpi);
        void Settle(int top)
        {
            for (int i = 0; i < 16; i++) Tick(.25f);
            var settled = toy.Position;
            Tick(.25f);
            if (settled != toy.Position || Math.Abs(settled.Y + radius - top) > .01f || toy.Appearance.Height != 0)
                throw new Exception($"Yarn failed to settle on {top} at {dpi}x");
        }

        toy.Toss(Activity.Yarn, cursor, area, dpi);
        toy.SetSurfaces([lower, upper]);
        Tick(.25f);
        if (toy.Position.Y + radius >= upper.Top) throw new Exception("Yarn caught the underside of a window");
        Settle(upper.Top);
        var rest = toy.Position;
        bool poised = false;
        toy.React += act => poised = act == Act.Pounce;
        toy.Update(new(new(cursor.X, cursor.Y)), .02f, area, dpi, rest + new Vector2(0, 40 * dpi), dpi);
        if (!poised) throw new Exception("Pet could not reach the yarn on a window");
        toy.SetSurfaces([new(area.Right - 90, upper.Top, 90, 110), lower]);
        Tick(.1f);
        if (toy.Position.Y <= rest.Y || toy.Position.Y >= lower.Top - radius)
            throw new Exception("A moving window left yarn suspended or teleported it");
        Settle(lower.Top);
        toy.SetSurfaces([]);
        Settle(area.Bottom);

        // Repeat with a ledge ending just before the ball's stopping point.
        toy.Toss(Activity.Yarn, cursor, area, dpi);
        toy.SetSurfaces([new(area.Left, upper.Top, (int)rest.X - 36 - area.Left, upper.Height)]);
        float first = 0, last = 0;
        for (int i = 0; i < 240; i++)
        {
            var before = toy.Position;
            Tick(1f / 60);
            if (before.Y + radius != upper.Top || toy.Position.Y != before.Y) continue;
            last = toy.Position.X - before.X;
            if (first == 0) first = last;
        }
        if (!(first > last && last > 0)) throw new Exception("Yarn did not slow as it rolled off the ledge");
        Settle(area.Bottom);
    }

    static Point Center(Rectangle bounds) => new(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);

    static void CheckIndividualBubbles()
    {
        var area = new Rectangle(-1350, -80, 1350, 900);
        var start = new Point(-300, 270);
        var pointer = new PointerSample(new(start.X, start.Y));
        using var toy = new Toys(onDesktop: false, nativeCapture: true);
        var cues = new List<SoundCue>();
        toy.Sound += cues.Add;
        void Tick(PointerSample sample) => toy.Update(sample, .05f, area, 1, toy.Position + new Vector2(0, 40), 1);
        toy.Toss(Activity.Bubble, start, area, 1);
        var initial = toy.Targets;
        for (int i = 0; i < 10; ++i) Tick(pointer);
        var drifting = toy.Targets;
        var point = Center(drifting.Third);
        for (int i = 0; i < 520; ++i) Tick(new(new(point.X, point.Y)));
        if (toy.Targets.Third != drifting.Third || toy.Targets.First == drifting.First || cues.Count != 1)
            throw new Exception("Aiming at a secondary bubble stalled the others or let the pet pop one");
        int popped = 0;
        foreach (int index in new[] { 2, 1, 3, 0 })
        {
            var bounds = toy.Targets[index];
            point = Center(bounds);
            if (drifting[index].Top >= initial[index].Top || !toy.HitTest(point) || toy.HitTest(bounds.Location))
                throw new Exception("A bubble failed to rise or its hit mask covered a clear corner");
            toy.Press(point);
            toy.Release(point);
            Tick(new(new(point.X, point.Y), Pressed: Buttons.Left));
            if (!toy.Targets[index].IsEmpty || cues.Count(c => c == SoundCue.Pop) != ++popped ||
                toy.CanGrab != (popped < 4)) throw new Exception("A click popped the wrong number of bubbles");
        }
        if (!toy.Active || toy.Targets != default) throw new Exception("A burst intercepted a click");
        for (int i = 0; i < 10; ++i) Tick(pointer);
        if (toy.Active) throw new Exception("The last burst kept the game alive");
        toy.Toss(Activity.Football, start, area, 1);
        if (!toy.Targets.Second.IsEmpty || toy.Appearance.Impact != default || toy.Appearance.Celebration > 0)
            throw new Exception("A new toy inherited a previous animation");
    }

    static void CheckCushion()
    {
        var area = new Rectangle(0, 0, 1200, 810);
        using var toy = new Toys(onDesktop: false);
        toy.Toss(Activity.Bubble, new(600, 128), area, 1);
        for (int i = 0; i < 240; i++)
        {
            float before = toy.Appearance.Velocity.Y;
            toy.Update(new(new(600, 128)), 1f / 60, area, 1, new(0, 810), .56f);
            if (!toy.Active || toy.Position.Y <= 19 || Math.Abs(toy.Appearance.Velocity.Y - before) > 10)
                throw new Exception("Bubble hit a hard ceiling");
        }
        if (toy.Position.Y > 80) throw new Exception("Bubble failed to rise");
    }

    static void CheckArt()
    {
        using var image = new Bitmap(112, 112);
        using var g = Graphics.FromImage(image);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var colors = new HashSet<int>();
        foreach (var kind in Kinds)
        {
            var pose = new ToyPose(kind, .21f, .6f, -1, 1, 0, 0, false, true);
            int fingerprint = Render(pose);
            if (fingerprint == 0 || !colors.Add(fingerprint)) throw new Exception($"Missing or repeated {kind} sprite");
            var still = pose with { ReducedMotion = true };
            if (Render(still) != Render(still with { Time = 8, Impact = Vector2.UnitY, WingOpenness = 0 }))
                throw new Exception($"Unexpected secondary motion on {kind}");
            if (kind is Activity.Yarn or Activity.Football &&
                fingerprint == Render(pose with { Impact = Vector2.UnitY }))
                throw new Exception($"No visible impact on {kind}");
        }
        g.Clear(Color.Transparent);
        ToyArt.PaintGoal(g, 1);
        if (image.GetPixel(17, 19) == image.GetPixel(35, 14)) throw new Exception("No goal score indicator");

        int Render(ToyPose pose)
        {
            var state = g.Save();
            g.Clear(Color.Transparent);
            g.TranslateTransform(56, 56);
            ToyArt.Paint(g, pose);
            g.Restore(state);
            int fingerprint = 0;
            for (int y = 22; y <= 90; y += 2)
                for (int x = 22; x <= 90; x += 2)
                    fingerprint = unchecked(fingerprint * 31 + image.GetPixel(x, y).ToArgb());
            return fingerprint;
        }
    }
}
