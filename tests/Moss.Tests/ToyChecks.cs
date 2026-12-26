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
        foreach (var pet in Enum.GetValues<Species>())
        {
            var options = new Preferences
            {
                Pet = pet, Gap = 80, Size = ((int)pet % 3) switch { 0 => 36, 1 => 56, _ => 160 },
                Tempo = (int)pet % 2 == 0 ? 50 : 150, ReducedMotion = (int)pet % 3 == 0
            };
            foreach (var kind in Kinds) Chase(kind, options, (int)pet % 2 == 0 ? 1 : 1.75f);
        }
        CheckInput();
        CheckArt();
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
                && cues.Count(c => c == SoundCue.Goal) == 3 && cues.Last() == SoundCue.Complete,
            Activity.Bubble => contact && cues.Count(c => c == SoundCue.Pop) == 1 && elapsed < 5,
            Activity.Butterfly => actions.Contains(Act.Wave) && cues.Count(c => c == SoundCue.Flutter) >= 2,
            _ => false
        };
        if (!played || toy.Active) throw new Exception($"{options.Pet} failed to finish {kind} at {dpi}x");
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
            if (Tick(down) != (down with { Position = pointer.Position, Toy = true }))
                throw new Exception("Toy altered a raw pointer event");
            var drag = new PointerSample(new(1010, 380), Buttons.Left);
            Tick(drag);
            if (toy.Position != new Vector2(1004, 378)) throw new Exception("Lost grip offset");
            var release = drag with { Held = Buttons.None };
            Tick(release);
            Tick(release);
            if (toy.Position.X < 1012 || !cues.SequenceEqual([SoundCue.Toss, SoundCue.Grab, SoundCue.Drag, SoundCue.Drop]))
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
        if (toy.Active) throw new Exception("A deliberate retreat kept playing");

        toy.Toss(Activity.Bubble, start, area, 1);
        Tick(pointer with { Pressed = Buttons.Left });
        if (cues.Last() != SoundCue.Pop) throw new Exception("Missed a complete click between frames");
        toy.Toss(Activity.Butterfly, start, area, 1);
        Tick(pointer with { Pressed = Buttons.Left });
        if (!cues.TakeLast(2).All(c => c == SoundCue.Flutter)) throw new Exception("Butterfly did not dart");
    }

    static void CheckArt()
    {
        using var image = new Bitmap(112, 112);
        using var g = Graphics.FromImage(image);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var colors = new HashSet<int>();
        foreach (var kind in Kinds)
        {
            var state = g.Save();
            g.Clear(Color.Transparent);
            g.TranslateTransform(56, 56);
            ToyArt.Paint(g, new(kind, .21f, .6f, -1, 1, 0, 0, false, true));
            g.Restore(state);
            int fingerprint = 0;
            for (int y = 42; y <= 70; y += 4)
                for (int x = 42; x <= 70; x += 4)
                    fingerprint = unchecked(fingerprint * 31 + image.GetPixel(x, y).ToArgb());
            if (fingerprint == 0 || !colors.Add(fingerprint)) throw new Exception($"Missing or repeated {kind} sprite");
        }
        g.Clear(Color.Transparent);
        ToyArt.PaintGoal(g, 1);
        if (image.GetPixel(17, 19) == image.GetPixel(35, 14)) throw new Exception("No goal score indicator");
    }
}
