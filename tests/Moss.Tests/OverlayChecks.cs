using System.Numerics;
using System.Runtime.InteropServices;
using Moss.Core;
using Moss.Windows;

// Exercise live layered windows outside every monitor, without moving the
// user's pointer, registering hotkeys or changing saved studio preferences.
internal static class OverlayChecks
{
    public static void Run()
    {
        var stillPose = new Pose(Act.Idle);
        var sitting = new Pose(Act.Sit, Progress: .8f);
        if (CompanionView.RenderPeriod(stillPose, false, false, ReactionKind.None) < .06 ||
            CompanionView.RenderPeriod(sitting, true, false, ReactionKind.None) < .14 ||
            CompanionView.RenderPeriod(sitting, false, true, ReactionKind.None) != 0 ||
            CompanionView.RenderPeriod(stillPose with { Speed = 16 }, false, false, ReactionKind.None) != 0 ||
            CompanionView.RenderPeriod(stillPose with { Listening = true }, false, false, ReactionKind.None) > .03 ||
            CompanionView.RenderPeriod(new(Act.Drag), false, false, ReactionKind.None) != 0)
            throw new InvalidOperationException("Settled frames and active motions need distinct render rates");
        var desktop = SystemInformation.VirtualScreen;
        Rectangle area = new(desktop.Left - 2800, desktop.Top - 1500, 2400, 1280);
        var cursor = new Vector2(area.Left + 1200, area.Top + 600);
        CheckRelighting(area.Location);
        CheckPresentation(area, cursor);
        using var view = new CompanionView();
        using var house = new Cottage();
        using var toys = new Toys();
        using var target = new PlayTarget((_, _) => throw new Exception("Unexpected headset click"));
        using var player = new MediaPopup(_ => throw new Exception("Unexpected transport command"));
        var sample = new PointerSample(cursor);
        double seconds = 0;
        foreach (float dpi in new[] { 1f, 1.25f, 2f })
        {
            var prefs = new Preferences { Pet = Species.BlackCat };
            float scale = prefs.Size * .01f * dpi;
            var visit = new Outing();
            visit.Start(Moss.Core.Activity.Build, cursor, area, scale, false, pet: prefs.Pet);
            for (int i = 0; i <= 110; i++)
            {
                var frame = visit.Step(.25f);
                seconds += .25;
                view.Update(frame, cursor, area, dpi, prefs, seconds, visit.Inside);
                if (visit.Progress > 0)
                {
                    house.Show(prefs.Pet, new(visit.Door.X, visit.Door.Y), area, scale, visit.Progress, (float)seconds, false, visit.Inside);
                    house.PlaceBehind(view.Handle);
                }
            }
            // Give the single-slot worker a real scheduling opportunity.
            for (int i = 0; i < 120 && view.Handle == 0; i++)
            {
                Thread.Sleep(5);
                view.Update(visit.Step(.01f), cursor, area, dpi, prefs, seconds += .01, visit.Inside);
                house.PlaceBehind(view.Handle);
            }
            if (!house.Visible || !IsWindowVisible(view.Handle) || visit.Progress != 1 || visit.Inside != 1)
                throw new Exception("Native cottage or pet failed to appear");
            CheckLayers(view.Handle, Cottage.Placement(new(visit.Door.X, visit.Door.Y), area, scale));
            if (!GetWindowRect(view.Handle, out var bounds) || !area.Contains(
                (bounds.Left + bounds.Right) / 2, (bounds.Top + bounds.Bottom) / 2))
                throw new Exception("Desktop placement did not use the active work area");
            const int clickThrough = 0x20, noActivate = 0x08000000, layered = 0x80000;
            const int required = clickThrough | noActivate | layered;
            if ((GetWindowLongPtrW(view.Handle, -20) & required) != required)
                throw new Exception("Native pet can intercept focus or pointer");
            var listening = new FollowerFrame(cursor, new Pose(Listening: true, Beat: .45f), 0);
            for (int i = 0; i < 120 && view.Headphones.IsEmpty; ++i)
            {
                view.Update(listening, cursor, area, dpi, prefs, seconds += .04);
                Thread.Sleep(4);
            }
            if (view.Headphones.IsEmpty || !area.Contains(view.Headphones) || !view.Silhouette.IntersectsWith(view.Headphones))
                throw new Exception("Headphones do not track the rendered desktop frame");
            nint active = GetActiveWindow();
            target.Show(Rectangle.Empty, view.Headset);
            if (target.Bounds != view.Headphones || !Enumerable.Range(0, target.Bounds.Height).Any(y =>
                Enumerable.Range(0, target.Bounds.Width).Any(x =>
                    target.HitTest(new(target.Bounds.X + x, target.Bounds.Y + y)))))
                throw new Exception("The headset did not follow the completed render");
            player.Present(new(true, "Test", "Fixture", "Local", true, true, true, .72f), view.Silhouette, area, dpi);
            if (!player.Visible || !area.Contains(player.Bounds) || player.Bounds.IntersectsWith(view.Headphones) ||
                active != GetActiveWindow())
                throw new Exception("Player left the screen, covered the headset or took focus");
            player.Hide();
            target.Show(Rectangle.Empty);
            foreach (var item in new[] { Moss.Core.Activity.Football, Moss.Core.Activity.Yarn,
                Moss.Core.Activity.Butterfly, Moss.Core.Activity.Bubble })
            {
                toys.Toss(item, new((int)cursor.X, (int)cursor.Y), area, dpi);
                for (int i = 0; i < 12; i++) toys.Update(sample, .025f, area, dpi, cursor, scale);
                toys.Hide();
            }
            nint handle = view.Handle;
            view.Hide();
            house.Hide();
            if (IsWindowVisible(handle) || house.Visible || toys.Active) throw new Exception("Overlay remained visible");
        }
    }

    static void CheckRelighting(Point origin)
    {
        using var overlay = new PetOverlay();
        using var frame = new Bitmap(80, 80, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(frame)) g.Clear(Color.FromArgb(46, 48, 53));
        var bounds = new Rectangle(origin, frame.Size);
        var left = new LampLight(new(origin.X, origin.Y + 10), 1, 1);
        var right = left with { Source = left.Source + new Vector2(80, 0) };
        overlay.ShowPet(frame, origin, left, bounds, bounds);
        var lit = overlay.PixelAt(16, 19);
        uint clean = (uint)frame.GetPixel(16, 19).ToArgb();
        if (lit == clean) throw new Exception("A close lamp missed the presentation surface");
        for (int i = 0; i < 8; ++i)
        {
            overlay.Relight(origin, right, bounds, bounds, false);
            if (lit == overlay.PixelAt(16, 19)) throw new Exception("Static pose did not track the light");
            overlay.Relight(origin, left, bounds, bounds, false);
            if (lit != overlay.PixelAt(16, 19)) throw new Exception("Warmth accumulated between renders");
        }
        overlay.Relight(origin, default, bounds, bounds, false);
        if (clean != overlay.PixelAt(16, 19) || clean != (uint)frame.GetPixel(16, 19).ToArgb())
            throw new Exception("Switching off left residual light in the display or renderer cache");
    }

    static void CheckPresentation(Rectangle area, Vector2 cursor)
    {
        using var pump = new ApplicationContext();
        Exception? failure = null;
        Application.Idle += Start;
        Application.Run(pump);
        if (failure != null) throw new Exception("Asynchronous overlay presentation failed", failure);

        async void Start(object? sender, EventArgs args)
        {
            Application.Idle -= Start;
            try { await CheckFrames(area, cursor); }
            catch (Exception error) { failure = error; }
            finally { pump.ExitThread(); }
        }
    }

    static async Task CheckFrames(Rectangle area, Vector2 cursor)
    {
        var owner = Thread.CurrentThread;
        var prefs = new Preferences { Pet = Species.BlackCat };
        var idle = new FollowerFrame(cursor, new Pose(Act.Idle, Listening: true), 0);
        var running = idle with { Pose = new Pose(Act.Run, Listening: true, StrideDistance: 36) };
        var frames = new List<(Rectangle Head, int Revision, bool FullRate)>();
        using (var view = new CompanionView())
        {
            view.Presented += () => frames.Add((view.Head, Thread.CurrentThread == owner ? view.Headset.Revision : -1,
                view.PresentedFullRate));

            // No more input until the initial frame and hit mask reach the UI.
            view.Update(idle, cursor, area, 1, prefs, 0);
            await WaitFor(1);
            if (!IsWindowVisible(view.Handle) || !area.Contains(frames[0].Head) || frames[0].Revision != 1)
                throw new Exception("First frame and headset must arrive together on the owning thread");
            CheckLoadedMask(view, idle, area, prefs);

            // Several samples before dispatch must produce just one follow-up
            // and neither completion may move back to an abandoned position.
            for (int i = 0; i <= 10; ++i)
                view.Update(running with { Origin = cursor + new Vector2(i * 50, 0) }, cursor, area, 1, prefs, .01 + i * .001);
            await WaitFor(3);
            if (frames.Skip(1).Any(frame => frame.Head.Left < cursor.X + 400) || frames[2].Revision != 3)
                throw new Exception("Late frames did not keep the newest origin");

            view.Update(running, cursor, area, 1, prefs, .021);
            view.Invalidate();
            view.Update(idle, cursor, area, 2, prefs, .022);
            await WaitFor(4);
            if (frames[3].Revision != 4 || frames[3].Head.Width < frames[0].Head.Width * 1.8)
                throw new Exception("Stale frame survived display invalidation");

            view.Update(running, cursor, area, 2, prefs, .023);
            view.Update(idle, cursor, area, 2, prefs, .024);
            view.Hide();
            await Task.Delay(50);
            if (view.Handle != 0 || !view.Head.IsEmpty || frames.Count != 4)
                throw new Exception("A pending render reopened the hidden pet");
            view.Update(idle, cursor, area, 1, prefs, .025);
            await WaitFor(5);
            // Advancing the input clock while a menu holds a pose must not
            // re-render that same pose at either idle or movement cadence.
            view.Update(idle, cursor, area, 1, prefs, 3);
            if (view.Painting) throw new Exception("An unchanged idle frame scheduled work");
            view.Update(running, cursor, area, 1, prefs, 3.02);
            await WaitFor(6);
            for (int i = 0; i < 60; i++)
                view.Update(running, cursor, area, 1, prefs, 3.04 + i / 60d);
            if (view.Painting || view.Revision != 6) throw new Exception("A frozen run kept rendering");
            view.Invalidate();
            view.Update(running, cursor, area, 1, prefs, 4.08);
            await WaitFor(7);
            // Queue a different cadence before the first completion. The callback
            // must describe the visible frame and not the newest input sample.
            view.Update(idle, cursor, area, 1, prefs, 4.2);
            view.Update(running, cursor, area, 1, prefs, 4.3);
            await WaitFor(9);
            if (!frames.Select(frame => frame.FullRate).SequenceEqual([false, true, true, false, false, true, true, false, true]))
                throw new Exception("Frame timing included an idle pose or skipped a running frame");
            view.Update(idle, cursor, area, 1, prefs, 4.4);
        }
        await Task.Delay(30);
        if (frames.Count != 9) throw new Exception("A disposed pet presented a frame");

        async Task WaitFor(int count)
        {
            for (int i = 0; i < 250 && frames.Count < count; i++) await Task.Delay(10);
            if (frames.Count != count) throw new Exception($"Expected {count} frames, saw {frames.Count}");
        }
    }

    static void CheckLoadedMask(CompanionView view, FollowerFrame idle, Rectangle area, Preferences prefs)
    {
        using var target = new PlayTarget((_, _) => throw new Exception("Unexpected pocket click"));
        var dc = (nint)typeof(Overlay).GetField("dc", System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Instance)!.GetValue(target)!;
        var body = view.Silhouette;
        int revision = view.Revision;
        // Disabling the pocket leaves the cheek and headphone targets alone.
        target.Show(view.Head, view.Headset);
        if (target.Bounds != Rectangle.Union(view.Head, view.Headphones))
            throw new Exception("A disabled pocket enlarged the cheek target");
        for (int y = 0; y < target.Bounds.Height; ++y)
        for (int x = 0; x < target.Bounds.Width; ++x)
        {
            var p = new Point(target.Bounds.X + x, target.Bounds.Y + y);
            bool hit = ToyAreas.Inside(view.Head, p) || view.Headset.Contains(p);
            if (target.HitTest(p) != hit || GetPixel(dc, x, y) != (hit ? 0x010101 : 0))
                throw new Exception($"A disabled pocket changed an interactive pixel at {p}");
        }

        // Even before the first drop, the painted body accepts right-clicks.
        // Add and remove overlapping targets without enlarging its bounds.
        CheckReveal();
        CheckReveal(toys: new(view.Head));
        CheckReveal(badge: new(body.Left, body.Top, 10, 10));
        CheckReveal();
        CheckReveal(view.Headset);
        var initial = Show();

        // Move between idle renders. The cheek, headset, body, badge and
        // drag entry all follow the same offset without changing the mask.
        Move(240, -32);
        if (!initial.SequenceEqual(Show()))
            throw new Exception("Translating a loaded pocket changed its relative hit pixels");

        // An OLE entry held under a stationary pointer must break reuse,
        // even when the target dimensions and frame revision stay the same.
        var anchored = Entry();
        Move(240, -40);
        var changed = Show(anchored);
        if (initial.SequenceEqual(changed))
            throw new Exception("The stationary drop entry followed the moving pet");

        // Simulate a new frame with exactly the same mask, then restore
        // that same surface after Windows has hidden it.
        revision++;
        if (!changed.SequenceEqual(Show(anchored)))
            throw new Exception("An identical frame revision changed the pocket mask");
        target.Hide();
        if (!changed.SequenceEqual(Show(anchored)))
            throw new Exception("A restored pocket lost its previous hit pixels");

        void CheckReveal(HeadsetTarget headset = default, ToyAreas toys = default, Rectangle badge = default)
        {
            target.Show(view.Head, headset, toys, pocket: new(view, revision, badge, badge, default, false));
            var expected = Rectangle.Union(body, view.Head);
            if (!headset.Bounds.IsEmpty) expected = Rectangle.Union(expected, headset.Bounds);
            if (target.Bounds != expected) throw new Exception("The right-click surface escaped the pet and headphones");
            for (int y = 0; y < target.Bounds.Height; ++y)
            for (int x = 0; x < target.Bounds.Width; ++x)
            {
                var p = new Point(target.Bounds.X + x, target.Bounds.Y + y);
                bool hit = (body.Contains(p) && view.Painted(p, 184) || headset.Contains(p) ||
                    ToyAreas.Inside(badge, p)) && toys.HitIndex(p) < 0;
                if (target.HitTest(p) != hit || GetPixel(dc, x, y) != (hit ? 0x010101 : 0))
                    throw new Exception($"Pocket right-click mask disagrees with the rendered frame at {p}");
            }
        }

        void Move(int dx, int dy)
        {
            var moved = idle with { Origin = idle.Origin + new Vector2(dx, dy) };
            view.Update(moved, idle.Origin, area, 1, prefs, .001);
            var expected = body;
            expected.Offset(dx, dy);
            if (view.Revision != revision || view.Silhouette != expected)
                throw new Exception("The idle pet did not move on its existing frame");
        }

        Rectangle Entry() => new(view.Silhouette.Right + 6, view.Silhouette.Top + 3, 7, 7);

        bool[] Show(Rectangle? fixedEntry = null)
        {
            var current = view.Silhouette;
            var badge = new Rectangle(current.Right + 2, current.Bottom - 20, 20, 20);
            var bounds = Rectangle.Union(current, badge);
            var pocket = new PocketHit(view, revision, bounds, badge, fixedEntry ?? Entry(), true);
            var head = view.Head;
            var headset = view.Headset;
            target.Show(head, headset, pocket: pocket);
            if (!IsWindowVisible(target.Handle) || !GetWindowRect(target.Handle, out var window) ||
                Rectangle.FromLTRB(window.Left, window.Top, window.Right, window.Bottom) != target.Bounds)
                throw new Exception("The loaded pocket window did not follow its hit bounds");

            // Check Windows' actual DIB as well as the managed hit test.
            var box = target.Bounds;
            var pixels = new bool[box.Width * box.Height];
            bool fur = false, gap = false;
            for (int y = 0; y < box.Height; ++y)
            for (int x = 0; x < box.Width; ++x)
            {
                var point = new Point(box.Left + x, box.Top + y);
                bool face = ToyAreas.Inside(head, point) || headset.Contains(point);
                bool hit = headset.Contains(point) || view.Painted(point) ||
                    ToyAreas.Inside(badge, point) || pocket.Entry.Contains(point);
                if (target.HitTest(point) != hit || GetPixel(dc, x, y) != (hit ? 0x010101 : 0))
                    throw new Exception($"Pocket mask disagrees with the rendered frame at {point}");
                pixels[y * box.Width + x] = hit;
                if (current.Contains(point) && !face)
                {
                    fur |= hit;
                    gap |= !hit;
                }
            }
            if (!fur || !gap) throw new Exception("Expected both hittable fur and transparent gaps outside the face");
            return pixels;
        }
    }

    static void CheckLayers(nint view, Rectangle expected)
    {
        // Scan through unrelated topmost windows in either direction.
        foreach (uint direction in new uint[] { 3, 2 }) // GW_HWNDPREV and GW_HWNDNEXT
        {
            nint other = view;
            bool found = false;
            for (int i = 0; i < 128; i++)
            {
                other = GetWindow(other, direction);
                if (other == 0) break;
                if (NativeWindow.FromHandle(other) is Overlay && IsWindowVisible(other) &&
                    GetWindowRect(other, out var box) &&
                    Rectangle.FromLTRB(box.Left, box.Top, box.Right, box.Bottom) == expected)
                {
                    found = true;
                    break;
                }
            }
            if (!found)
                throw new Exception("Cottage front and rear must sandwich the pet at the same doorway");
        }
    }

    [DllImport("gdi32.dll")]
    static extern int GetPixel(nint dc, int x, int y);
    [DllImport("user32.dll")]
    static extern nint GetWindow(nint window, uint direction);
    [StructLayout(LayoutKind.Sequential)]
    struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")]
    static extern nint GetActiveWindow();
    [DllImport("user32.dll")]
    static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")]
    static extern bool GetWindowRect(nint window, out Rect rect);
    [DllImport("user32.dll")]
    static extern nint GetWindowLongPtrW(nint window, int index);
}
