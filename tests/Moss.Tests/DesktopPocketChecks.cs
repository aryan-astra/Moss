using System.Numerics;
using System.Runtime.InteropServices;
using Moss.Core;
using Moss.Windows;

internal static class DesktopPocketChecks
{
    public static void Run()
    {
        CheckEveryCompanion();
        foreach (var test in new[] { (false, 1f), (true, 1.5f), (false, 2f) })
            Exercise(test.Item1, test.Item2);
        foreach (var sculpted in new[] { false, true })
            Exercise(sculpted, 1.25f, "clippy");
    }

    static void CheckEveryCompanion()
    {
        var screen = SystemInformation.VirtualScreen;
        var work = new Rectangle(screen.Left - 1250, screen.Top - 950, 1100, 790);
        var origin = new Vector2(work.Left + 650, work.Top + 500);
        using var view = new CompanionView();
        using var toys = new Toys();
        using var play = new DirectPlay(toys, _ => { });
        using var pocket = new DesktopPocket(play.FaceHandle, _ => { }, message => throw new Exception(message));
        // Keep this session empty, just like starting Moss before the first drop.
        double now = 0;
        foreach (bool sculpted in new[] { false, true })
        foreach (var pet in Roster.Companions)
        {
            var options = pet.Select(new Preferences { Sculpted = sculpted });
            var frame = new FollowerFrame(origin, new Pose(Act.Sit, .5f, 1, Seated: 1), 0);
            int prior = view.Revision;
            now++;
            for (int wait = 0; wait < 300 && prior == view.Revision; wait++)
            {
                view.Update(frame, origin, work, 1, options, now);
                if (prior == view.Revision) Thread.Sleep(2);
            }
            Check(prior != view.Revision, $"no frame for {pet.Name}");
            var hit = pocket.Show(view, work, 1, false, true);
            play.Show(view.Head, default, true, false, pocket: hit);
            var area = view.Silhouette;
            Point? face = null, body = null;
            int closest = int.MaxValue;
            int pixels = 0;
            for (int y = area.Top; y < area.Bottom; y++)
            for (int x = area.Left; x < area.Right; x++)
            {
                Point point = new(x, y);
                bool target = play.HasPriority(point);
                if (target != view.Painted(point, 184)) throw new Exception($"stale pointer mask for {pet.Name}");
                if (!target) continue;
                pixels++;
                int distance = Math.Abs(x - (view.Head.Left + view.Head.Width / 2)) +
                    Math.Abs(y - (view.Head.Top + view.Head.Height / 2));
                if (distance < closest) { closest = distance; face = point; }
                if (!ToyAreas.Inside(view.Head, point)) body = point;
            }
            Check(pixels > 100, $"no usable pocket target for {pet.Name}, sculpted={sculpted}");
            foreach (Point p in new[] { face, body }.OfType<Point>().Distinct())
            {
                Check(GetWindowRect(play.FaceHandle, out var rect), "missing pet window");
                int at = ((p.X - rect.X) & 65535) | ((p.Y - rect.Y) << 16);
                SendMessageW(play.FaceHandle, 0x204, 2, at);
                SendMessageW(play.FaceHandle, 0x205, 0, at);
                var sample = play.Read(new(new(p.X, p.Y), Pressed: Buttons.Right));
                pocket.Read(sample, false, false, area, work, 1, false, now += .02, .02f,
                    reveal: play.TakePocketReveal());
                var shown = pocket.Show(view, work, 1, false, true);
                Check(!shown.Badge.IsEmpty && pocket.Holding && pocket.Count == 0 && sample.Pressed == Buttons.None,
                    $"first right-click missed {pet.Name} at {p}, sculpted={sculpted}");
                play.Show(view.Head, sample, true, false, pocket: shown);
                Check(play.HasPriority(new(shown.Badge.Left + shown.Badge.Width / 2, shown.Badge.Top + shown.Badge.Height / 2)),
                    $"empty envelope had no click target for {pet.Name}");
                pocket.Hide();
                play.Show(view.Head, default, true, false, pocket: hit);
            }
        }
    }

    static void Exercise(bool sculpted, float dpi, string? breed = null)
    {
        var screen = SystemInformation.VirtualScreen;
        var work = new Rectangle(screen.Left - 2300, screen.Top - 1440, 2000, 1200);
        var center = new Vector2(work.Left + 900, work.Top + 570);
        var settings = new Preferences { Pet = Species.Bean, Size = 90, Sculpted = sculpted };
        if (breed != null) settings = Roster.Companions.Single(c => c.Breed == breed).Select(settings);
        var frame = new FollowerFrame(center, new Pose(), 0);
        var sample = new PointerSample(center);
        using var view = new CompanionView();
        using var toys = new Toys();
        using var play = new DirectPlay(toys, _ => { });
        var cues = new List<SoundCue>();
        bool shell = false;
        using var pocket = new DesktopPocket(play.FaceHandle, cues.Add,
            error => throw new Exception(error), _ => shell);
        Check(pocket.Registered, "OLE registration on the real face failed");
        double now = 0;
        PocketHit hit = default;
        void Step(float dt = .016f)
        {
            pocket.Read(sample, true, false, view.Silhouette, work, dpi, false, now += dt, dt,
                reveal: play.TakePocketReveal(), interacting: play.Touching);
            view.Pocket = pocket.Pose;
            view.Update(pocket.React(frame, (float)now, false), center, work, dpi, settings, now);
            hit = pocket.Show(view, work, dpi, false, true);
            play.Show(view.Head, sample, true, false, pocket: hit);
        }
        void Poll(PointerSample input, float dt = .016f)
        {
            sample = input;
            Step(dt);
        }
        void Wait(Func<bool> ready)
        {
            for (int i = 0; i < 240 && !ready(); ++i)
            {
                Step();
                Thread.Sleep(3);
            }
            Check(ready(), "renderer did not catch up with the pocket");
        }
        Wait(() => !view.Head.IsEmpty);
        int normal = view.Head.Width;
        Point cheek = new(view.Head.Left + normal / 2, view.Head.Top + view.Head.Height / 2);
        // The centre of a wire character can be a transparent hole.
        if (!view.Painted(cheek, 184))
            cheek = (from y in Enumerable.Range(view.Head.Top, view.Head.Height)
                     from x in Enumerable.Range(view.Head.Left, view.Head.Width)
                     let p = new Point(x, y)
                     where ToyAreas.Inside(view.Head, p) && view.Painted(p, 184)
                     orderby Math.Abs(cheek.X - x) + Math.Abs(cheek.Y - y)
                     select p).First();
        var origin = center - new Vector2(250, 100);
        var size = SystemInformation.DragSize;
        var edge = origin - new Vector2(size.Width / 2, size.Height / 2);
        var press = new PointerSample(origin, Buttons.Left, Buttons.Left);
        var move = new PointerSample(edge - Vector2.UnitX, Buttons.Left);
        Poll(press);
        shell = true;
        Poll(move);
        Check(!pocket.TrackingDrag && !play.HasPriority(cheek), "crossing Explorer changed the drag origin");
        Poll(new(center));
        Check(!pocket.Holding && !hit.Enabled && play.HasPriority(cheek), "ordinary cheek hover changed");

        Poll(press);
        Check(pocket.Holding && !pocket.Receiving && !hit.Enabled && !play.HasPriority(cheek),
            "an Explorer click exposed a drop target");
        Poll(new(edge, Buttons.Left), .5f);
        Check(!pocket.Receiving && !pocket.Active && !hit.Enabled, "holding or jitter armed an Explorer click");
        Poll(new(edge));
        Check(!pocket.Holding && !hit.Enabled, "a single click retained a drop grace period");

        Poll(press);
        pocket.CancelDrag();
        Poll(move);
        Check(!pocket.Holding && !hit.Enabled, "cancelled Explorer press rearmed while held");
        Poll(new(origin));
        Poll(press);
        pocket.Hide();
        Poll(move);
        Check(!pocket.Holding && !hit.Enabled, "hiding retained the Explorer press");
        Poll(new(origin));
        Poll(press);
        Poll(move with { Pressed = Buttons.Right });
        Poll(move);
        Check(!pocket.Holding && !hit.Enabled, "a second mouse button left a drag pending");
        Poll(new(origin));
        Poll(press);
        Poll(new(edge - Vector2.UnitY, Buttons.Left));
        Check(pocket.Receiving && hit.Enabled, "vertical drag did not arm the pocket");
        Poll(new(sample.Position));
        Check(!pocket.Holding && !hit.Enabled, "drag without a file hover retained the drop target");

        Poll(press);
        shell = false;
        Poll(move);
        Check(pocket.Receiving && play.HasPriority(cheek) && hit.Enabled, "Explorer drag lost the pet");
        var data = new DataObject(DataFormats.FileDrop, new[] { @"Z:\Fixture\雪.png", @"Z:\Folder", @"z:\folder" });
        uint effect = 3;
        pocket.Target.DragEnter(data, 1, cheek, ref effect);
        Check(effect == 1, "drop did not request a copy");
        sample = new(new(cheek.X, cheek.Y), Buttons.Left);
        Wait(() => view.Head.Width >= 1.15f * normal && pocket.Pose.Welcome > .95f);
        Check(hit.Contains(cheek) && !hit.Contains(new Point(work.X, work.Y)) && !hit.Badge.IsEmpty,
            "growing the pet lost the pointer or caught empty desktop space");
        pocket.Target.DragLeave();
        Check(pocket.Count == 0 && cues.Count == 0, "leaving stored files");
        pocket.Target.DragEnter(data, 1, cheek, ref effect);
        sample = new(sample.Position);
        Step();
        Check(pocket.Receiving && play.HasPriority(cheek), "physical up retired the target before OLE Drop");
        pocket.Target.Drop(data, 0, cheek, ref effect);
        Step(.15f);
        Check(effect == 1 && pocket.Count == 2 && pocket.Pose.Lift > 7 && cues.SequenceEqual([SoundCue.Sparkle]),
            "missed the catch animation or collected duplicate paths");
        for (int i = 0; i < 55; ++i) Step();
        Wait(() => Math.Abs(view.Head.Width - normal) <= 1);
        Check(!pocket.Receiving && !pocket.Holding && !hit.Badge.IsEmpty, "pocket did not resume following");

        void Mouse(int message, Point p, int flags = 0)
        {
            Check(GetWindowRect(play.FaceHandle, out var rect), "missing hit surface");
            SendMessageW(play.FaceHandle, message, flags, ((p.X - rect.X) & 65535) | ((p.Y - rect.Y) << 16));
        }
        void Tap(Point at)
        {
            Mouse(0x201, at);
            Mouse(0x202, at);
            Check(play.TakePocketTap() && !play.TakePocketTap(), "tap did not request the pocket exactly once");
        }
        Mouse(0x201, cheek);
        Mouse(0x202, cheek);
        Check(!play.TakePocketTap() && !play.HoldingPocket, "a pat on the cheek opened the pocket");
        var bag = new Point(hit.Badge.Left + hit.Badge.Width / 2, hit.Badge.Top + hit.Badge.Height / 2);
        Tap(bag);
        Mouse(0x201, bag);
        var bagPress = play.Read(new(new(bag.X, bag.Y), Buttons.Left, Buttons.Left));
        Check(play.HoldingPocket, "pressing the bag would trigger a paw instead");
        play.Show(view.Head, bagPress, true, false, pocket: hit);
        play.Read(new(new(bag.X, bag.Y)));
        Mouse(0x202, bag);
        Check(play.TakePocketTap() && !play.HoldingPocket, "polling just before the native up lost a tap");
        Mouse(0x201, bag);
        play.Read(new(new(bag.X, bag.Y)));
        play.Read(new(new(bag.X, bag.Y)));
        Check(!play.TakePocketTap() && !play.HoldingPocket, "missed release retained a grip or opened the pocket");
        Mouse(0x201, cheek);
        Mouse(0x200, new(cheek.X + 45, cheek.Y));
        Mouse(0x202, cheek);
        Check(!play.TakePocketTap(), "a rub opened the pocket");
        Mouse(0x201, cheek);
        Mouse(0x1f, cheek);
        Check(!play.TakePocketTap(), "a cancelled press opened the pocket");
        pocket.Target.DragEnter(data, 1, cheek, ref effect);
        Poll(new(new(cheek.X, cheek.Y)));
        Check(pocket.Receiving, "a confirmed hover lost the pending drop");
        Step(.26f);
        Check(!pocket.TrackingDrag && !hit.Receiving, "a missing OLE Drop left the pocket armed");
        pocket.Hide();
        Check(pocket.Count == 2, "hiding lost the session pocket");
        pocket.AddScreenshot(@"Z:\Fixture\Screenshot.png");
        pocket.AddScreenshot(@"Z:\Fixture\Screenshot.png");
        Poll(new(origin));
        Check(pocket.Count == 3 && !hit.Badge.IsEmpty && !pocket.Holding && !pocket.InMenu,
            "the screenshot announcement should appear once without seizing input");
        Step(1.6f);
        Check(!hit.Badge.IsEmpty, "the envelope vanished before it could be seen");
        Step(.3f);
        Check(hit.Badge.IsEmpty && pocket.Count == 3 && !pocket.Holding, "a screenshot left its badge pinned");
        // A wire or a profile can leave holes even near the projected cheek.
        var face = (from y in Enumerable.Range(view.Head.Top, view.Head.Height)
                    from x in Enumerable.Range(view.Head.Left, view.Head.Width)
                    let p = new Point(x, y)
                    where ToyAreas.Inside(view.Head, p) && view.Painted(p, 184)
                    orderby Math.Abs(cheek.X - x) + Math.Abs(cheek.Y - y)
                    select p).First();
        var headSample = new PointerSample(new(face.X, face.Y));
        Poll(headSample, 2);
        Check(!hit.Enabled && !pocket.Holding && pocket.PanelBounds.IsEmpty, "hover exposed a loaded pocket");
        var right = new PointerSample(origin, Pressed: Buttons.Right);
        const int down = 0x204, up = 0x205, twice = 0x206;
        var silhouette = view.Silhouette;
        var solid = (from y in Enumerable.Range(silhouette.Top, silhouette.Height)
                     from x in Enumerable.Range(silhouette.Left, silhouette.Width)
                     let p = new Point(x, y)
                     where !ToyAreas.Inside(view.Head, p) && view.Painted(p, 184)
                     select p).First();
        var hole = (from y in Enumerable.Range(silhouette.Top, silhouette.Height)
                    from x in Enumerable.Range(silhouette.Left, silhouette.Width)
                    let p = new Point(x, y)
                    where !view.Painted(p)
                    select p).First();
        Check(!play.HasPriority(hole) && play.HasPriority(solid), "painted silhouette did not match click surface");
        Mouse(down, hole, 2);
        Mouse(up, hole);
        Check(!play.TakePocketReveal(), "empty space opened a pocket");
        Mouse(down, solid, 2);
        Mouse(up, solid);
        Poll(play.Read(right));
        Check(pocket.Holding && !hit.Badge.IsEmpty && sample.Pressed == Buttons.None,
            $"body missed a right-click (sculpted={sculpted}, dpi={dpi}, hold={pocket.Holding}, " +
            $"badge={hit.Badge}, press={sample.Pressed}, point={solid})");
        Poll(headSample, 5.6f);
        Check(!pocket.Holding && hit.Badge.IsEmpty, "a still pointer kept the envelope open");
        Check(play.Read(right with { Position = headSample.Position }).Pressed == Buttons.Right &&
            !play.TakePocketReveal(), "a press delivered to another window revealed the letter");
        Mouse(down, face, 2);
        Mouse(0x1f, face); // WM_CANCELMODE
        Check(!play.TakePocketReveal(), "a cancelled right-click was replayed");
        Mouse(down, face, 2);
        play.Reset();
        Check(!play.TakePocketReveal(), "a hidden pet retained a right-click");
        var cup = new HeadsetMask();
        cup.Resize(1, 1)[0] = true;
        play.Show(view.Head, sample, true, false, new(view.Head, cup, 1), pocket: hit);
        Mouse(down, face, 2);
        Mouse(up, face);
        Check(play.TakePocketReveal(), "headphones blocked a secondary click on the face");
        Step();
        foreach (int flags in new[] { 10, 6, 3 }) // Ctrl, Shift, chord with primary
        {
            Mouse(down, face, flags);
            Mouse(up, face);
            Check(play.Read(right) == right && !play.TakePocketReveal(), "the pocket stole a modified click");
        }
        // Exercise the opposite ordering to an ordinary left click. The raw
        // switch arrives before the native down, while the pet is mid-gesture.
        var early = play.Read(headSample with { Held = Buttons.Right, Pressed = Buttons.Right });
        play.Show(view.Head, early, false, false, pocket: hit);
        Check(!play.TakePocketReveal() && play.HasPriority(face), "polling removed or activated the native target");
        Mouse(down, face, 2);
        Check(GetCapture() == play.FaceHandle, "the pet did not capture the secondary press");
        Mouse(up, new((int)origin.X, (int)origin.Y));
        Check(GetCapture() != play.FaceHandle, "the pet held the mouse after an outside release");
        Poll(play.Read(right));
        Check(sample == new PointerSample(origin) && !play.TakePocketReveal() && !play.PatPressed &&
            !play.TakePocketTap() && pocket.Holding && !hit.Badge.IsEmpty && !pocket.InMenu,
            "a quick secondary click missed the envelope, opened the panel or triggered a paw");
        var pinned = hit.Badge;
        Step(5.4f);
        Check(hit.Badge == pinned && pocket.Holding, "envelope shifted or vanished before the click");
        Tap(new(pinned.Left + pinned.Width / 2, pinned.Top + pinned.Height / 2));
        play.Read(new(origin));
        Step(.2f);
        Check(!hit.Enabled && !pocket.Holding, "the secondary click persisted after its timeout");

        Mouse(down, face, 2);
        Mouse(up, face);
        Mouse(twice, face, 2);
        Mouse(up, face);
        Poll(play.Read(right));
        Poll(play.Read(right)); // DesktopInput delivers the repeated raw edge on the next frame.
        Check(sample.Pressed == Buttons.None && !hit.Badge.IsEmpty && pocket.Holding,
            "a double right-click leaked its second edge into a paw");
        Poll(play.Read(right));
        Check(sample == right && !pocket.Holding, "an unrelated right-click was swallowed");
        Mouse(down, face, 2);
        Poll(play.Read(right with { Held = Buttons.Right }));
        Poll(play.Read(new(origin, Buttons.Right)));
        Check(sample.Held == Buttons.None && pocket.Holding && GetCapture() == play.FaceHandle,
            "a held right-click turned into a drag or lost capture");
        Mouse(up, face);
        Poll(play.Read(new(origin)));
        Mouse(0x201, face);
        Mouse(0x202, face);
        Poll(play.Read(headSample));
        Check(play.PatPressed && !hit.Enabled && !pocket.Holding, "the pocket stole a subsequent pat");
        Mouse(down, face, 2);
        Poll(play.Read(right));
        Poll(play.Read(new(origin)));
        Check(GetCapture() != play.FaceHandle, "a lost secondary up trapped the cursor");
        pocket.AddScreenshot(@"Z:\Fixture\Second.png");
        Poll(new(origin));
        var shown = hit.Badge;
        Check(shown.Width >= 28 * dpi && shown.Height >= 28 * dpi, "the small envelope was too hard to hit");
        var middle = new Vector2(shown.Left + shown.Width / 2, shown.Top + shown.Height / 2);
        Poll(new(middle));
        Check(pocket.Holding && hit.Badge == shown, "the envelope moved away when approached");
        foreach (var act in new[] { Act.Sit, Act.Lie, Act.Sleep })
        {
            var asleep = frame with { Pose = new Pose(act, 1, .7f, .15f, Seated: 1, Resting: .75f) };
            var still = pocket.React(asleep, 2, false);
            Check(still == (asleep with { Pose = asleep.Pose with { Time = 2 } }),
                "aiming for the envelope changed a resting pose");
        }
        pocket.Hide(keepPanel: true);
        Check(!pocket.Holding && pocket.Badge.IsEmpty && pocket.Count == 4, "crossing displays lost pocket items");
    }

    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    [DllImport("user32.dll")]
    static extern bool GetWindowRect(nint hwnd, out Rectangle bounds);
    [DllImport("user32.dll")]
    static extern nint SendMessageW(nint hwnd, int msg, nint wp, nint lp);
    [DllImport("user32.dll")]
    static extern nint GetCapture();
}
