using System.Numerics;
using System.Runtime.InteropServices;
using Moss.Core;
using Moss.Windows;

// Send mouse messages directly to our own non-activating windows outside
// the desktop. No hardware input, global hooks or Windows media session.
internal static class DirectPlayChecks
{
    internal static void Run()
    {
        var desktop = SystemInformation.VirtualScreen;
        Rectangle area = new(desktop.Left - 2400, desktop.Top - 1400, 2000, 1080);
        var middle = new Point(area.X + 1000, area.Y + 540);
        var origin = new Vector2(middle.X, middle.Y);
        var cues = new List<SoundCue>();
        using var toys = new Toys();
        toys.Sound += cues.Add;
        using var play = new DirectPlay(toys, cues.Add);
        using var art = new PetRenderer();
        double now = 0;

        foreach (var pet in new[] { Species.Duck, Species.Aviator, Species.Octopus, Species.Finch })
        foreach (bool headphones in new[] { false, true })
        foreach (float dpi in new[] { 1f, 1.5f, 2f })
        {
            var prefs = new Preferences { Pet = pet };
            var pose = new Pose(Act.Sit, Progress: .6f, Listening: headphones);
            float scale = prefs.Size * .01f * dpi;
            art.Render(prefs, pose, scale);
            var box = art.HeadBounds;
            var head = new Rectangle(middle.X, middle.Y, (int)(box.Width * scale), (int)(box.Height * scale));
            Point cheek = new(head.X + head.Width / 2, head.Y + head.Height / 2);
            play.Show(head, new(origin, Buttons.Left), true, false);
            if (play.HasPriority(cheek)) throw new Exception("A drag outside the pet armed the face");
            play.Show(head, new(origin), true, false);
            if (!play.HasPriority(cheek) || play.HasPriority(middle))
                throw new Exception("A head target missed the cheek or covered a transparent corner");
            var foreign = play.Read(new(new(cheek.X, cheek.Y), Buttons.Left, Buttons.Left));
            if (play.TryPet(foreign, head, new(origin, pose, 0), prefs, dpi, .02f, now, out _))
                throw new Exception("A press delivered to another window started a pat");

            // A complete click before polling should still hit the old cheek.
            var face = VisibleTarget();
            Button(face, cheek, true);
            Button(face, cheek, false);
            var sample = play.Read(new(origin + new Vector2(130, 35)));
            if (!play.TryPet(sample, head, new(origin, pose, 0), prefs, dpi, .02f, now += 1, out var frame) ||
                frame.Pose.Action != Act.Pat) throw new Exception($"Missed {pet} pat");
            cues.Clear();
            for (int i = 0; i < 12; i++)
            {
                var position = new Vector2(cheek.X + (i % 2 == 0 ? 1 : -1) * head.Width * .26f, cheek.Y);
                play.TryPet(play.Read(new(position)), head, frame, prefs, dpi, .04f, now += .04, out frame);
                if (frame.Pose.Action == Act.Dizzy) break;
            }
            if (frame.Pose.Action != Act.Dizzy || cues.Count(c => c == SoundCue.Rub) != 1)
                throw new Exception($"{pet} at {dpi}× finished on {frame.Pose.Action} with {cues.Count} cues");
            play.Reset();
            if (play.HasPriority(cheek) || play.Active) throw new Exception("Touch survived hiding the pet");
        }

        CheckHeadset(play, art, middle);
        CheckBubbleOwnership(area.Location);

        foreach (var kind in new[] { Activity.Butterfly, Activity.Bubble, Activity.Yarn, Activity.Football })
        {
            cues.Clear();
            toys.Toss(kind, middle, area, 1);
            play.Show(Rectangle.Empty, new(origin), false, false);
            var targets = VisibleTargets();
            var target = targets.Single(t => t.HitTest(middle));
            if (kind == Activity.Bubble)
            {
                if (targets.Count != 4 || play.HasPriority(new(middle.X + 20, middle.Y)) ||
                    play.HasPriority(new(middle.X - 32, middle.Y - 22)))
                    throw new Exception("A clear pixel beside a bubble blocked the desktop");
                foreach (var t in targets)
                    if (t.HitTest(t.Bounds.Location) || !toys.HitTest(Center(t.Bounds)))
                        throw new Exception("A native bubble target and its film disagree");
            }
            Button(target, middle, true);
            if (kind == Activity.Bubble && (!target.Held || !target.Bounds.IsEmpty || target.HitTest(middle)))
                throw new Exception("A popped bubble retained a hit surface or lost the original release");
            var pressed = play.Read(new(origin, Buttons.Left, Buttons.Left));
            var filtered = toys.Update(pressed, .02f, area, 1, origin, .56f);
            if ((filtered.Pressed | filtered.Held) != Buttons.None)
                throw new Exception("A grab leaked through to the follower");
            play.Show(Rectangle.Empty, pressed, false, false);
            if (kind == Activity.Bubble)
            {
                if (!toys.CanGrab || VisibleTargets().Count != 3 || cues.Count(c => c == SoundCue.Pop) != 1)
                    throw new Exception("A real down and raw edge must pop exactly once");
                // Release and click the remaining targets between polling
                // frames. The captured release belongs to its original HWND.
                play.Read(new(origin));
                foreach (var remaining in VisibleTargets())
                {
                    Button(remaining, Center(remaining.Bounds), true);
                    target = remaining;
                    if (toys.CanGrab) play.Read(new(origin));
                }
                if (toys.CanGrab || VisibleTargets().Count != 0 || cues.Count(c => c == SoundCue.Pop) != 4)
                    throw new Exception("A native bubble click removed a neighbor or leaked a hit surface");
                for (int i = 0; i < 8; i++)
                {
                    var hold = play.Read(new(origin, Buttons.Left));
                    if (toys.Active) toys.Update(hold, .1f, area, 1, origin, .56f);
                    play.Show(Rectangle.Empty, hold, false, false);
                }
                var rest = play.Read(new(origin, Buttons.Left | Buttons.Right, Buttons.Right));
                if (toys.Active || rest.Held != Buttons.Right || rest.Pressed != Buttons.Right)
                    throw new Exception("The end of the bubble press became a drag or hid a different button");
            }
            else
            {
                var hand = origin + new Vector2(-85, 54);
                toys.Update(play.Read(new(hand, Buttons.Left)), .03f, area, 1, origin, .56f);
                if (!toys.Held || Vector2.Distance(hand, toys.Position) > 1)
                    throw new Exception($"Lost {kind} during drag");
            }
            // Simulate a release beyond our non-foreground capture window.
            play.Read(new(origin + new Vector2(-104, 65)));
            if (target.Held || toys.Held) throw new Exception($"Stuck {kind} after release");
            toys.Hide();
            play.Reset();
        }

        toys.Toss(Activity.Football, middle, area, 1);
        play.Show(Rectangle.Empty, new(origin), false, false);
        var ball = VisibleTarget();
        Button(ball, middle, true);
        if (!toys.Held) throw new Exception("Failed to grab football before cancellation");
        cues.Clear();
        SendMessageW(ball.Handle, 0x1F, 0, 0); // WM_CANCELMODE
        if (ball.Held || toys.Active || cues.Contains(SoundCue.Kick))
            throw new Exception("Lost capture kicked the football");
    }

    static void CheckBubbleOwnership(Point origin)
    {
        // On a narrow display a drifting neighbor can brush the edge of
        // the film held under the pointer. Simulate Windows delivering the
        // click to the fourth bubble, even where both native masks accept it.
        var area = new Rectangle(origin, new Size(410, 400));
        var start = new Point(origin.X + 225, origin.Y + 200);
        using var toys = new Toys(onDesktop: false, nativeCapture: true);
        using var play = new DirectPlay(toys, _ => { });
        toys.Toss(Activity.Bubble, start, area, 1);
        void Tick(Point p) => toys.Update(new(new(p.X, p.Y)), .05f, area, 1, default, 1);
        for (int i = 0; i < 7; ++i) Tick(start);
        var aim = Center(toys.Targets.Third);
        for (int i = 0; i < 55; ++i) Tick(aim);
        play.Show(Rectangle.Empty, new(new(aim.X, aim.Y)), false, false);
        var targets = VisibleTargets();
        var third = targets.Single(t => t.Bounds == toys.Targets.Third);
        var fourth = targets.Single(t => t.Bounds == toys.Targets.Fourth);
        var point = Center(fourth.Bounds);
        var overlap = Rectangle.Intersect(third.Bounds, fourth.Bounds);
        for (int y = overlap.Top; y < overlap.Bottom; ++y)
        for (int x = overlap.Left; x < overlap.Right; ++x)
            if (third.HitTest(new(x, y)) && fourth.HitTest(new(x, y))) point = new(x, y);
        Button(fourth, point, true);
        if (!toys.Targets.Fourth.IsEmpty || toys.Targets.Third.IsEmpty ||
            !fourth.Bounds.IsEmpty || !third.HitTest(aim))
            throw new Exception("A native down popped the bubble behind the window that received it");
        play.Read(new(new(point.X, point.Y)));
    }

    static void CheckHeadset(DirectPlay play, PetRenderer art, Point center)
    {
        var pose = new Pose(Heading: MathF.PI / 2, Listening: true);
        art.Render(new() { Pet = Species.Duck }, pose, 1);
        var head = new Rectangle(center.X - 30, center.Y - 26, 60, 52);
        var rect = art.Headphones;
        var ears = new HeadsetTarget(Rectangle.Round(new RectangleF(
            center.X + rect.X - art.Head.X, center.Y + rect.Y - art.Head.Y, rect.Width, rect.Height)),
            art.Headset, 1);
        PointerSample sample = new(new(center.X, center.Y));
        play.Show(head, sample, true, false, ears);
        var surface = VisibleTarget();
        Point? pad = null, cheek = null;
        for (int y = surface.Bounds.Top; y < surface.Bounds.Bottom; ++y)
        for (int x = surface.Bounds.Left; x < surface.Bounds.Right; ++x)
        {
            var p = new Point(x, y);
            bool pet = Affection.Contains(head, new(x, y));
            bool ear = ears.Contains(p);
            if (surface.HitTest(p) != (ear || pet) || play.OverHeadphones(p) != ear)
                throw new Exception("Face or headset intercepted an unrelated pixel");
            if (ear && pet) pad ??= p;
            if (!ear && pet) cheek ??= p;
        }
        if (pad is not Point cup || cheek is not Point fur) throw new Exception("Missing profile targets");
        play.Read(new(new(cup.X, cup.Y), Buttons.Left, Buttons.Left));
        if (play.OverHeadphones(cup)) throw new Exception("A drag from another window opened the card");
        play.Read(sample);
        Button(surface, cup, true);
        Button(surface, cup, false);
        var down = play.Read(new(new(fur.X, fur.Y)));
        if (down.Position != new Vector2(cup.X, cup.Y) || !play.OverHeadphones(cup) || play.PatPressed)
            throw new Exception("A quick earcup click turned into a pat");
        play.Read(sample);
        Button(surface, fur, true);
        Button(surface, fur, false);
        if (play.Read(sample).Position != new Vector2(fur.X, fur.Y) || !play.PatPressed)
            throw new Exception("The headset covered the cheek");
        play.Read(sample);
        using var lip = new Bitmap(4, 4, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        lip.SetPixel(0, 0, Color.Brown);
        play.Show(head, sample, true, false, ears, new CottageLip(lip).At(cup, 255));
        if (surface.HitTest(cup)) throw new Exception("The headset received clicks through the bedding");
        play.Show(head, sample, true, false, ears);
        if (!surface.HitTest(cup)) throw new Exception("A stale blanket blocked the uncovered headset");
        play.Reset();
    }

    static Point Center(Rectangle box) => new(box.Left + box.Width / 2, box.Top + box.Height / 2);

    static PlayTarget VisibleTarget() => VisibleTargets().Single();

    static List<PlayTarget> VisibleTargets()
    {
        var targets = new List<PlayTarget>();
        EnumThreadWindows(GetCurrentThreadId(), (window, _) =>
        {
            if (NativeWindow.FromHandle(window) is PlayTarget target && !target.Bounds.IsEmpty) targets.Add(target);
            return true;
        }, 0);
        return targets;
    }

    static void Button(PlayTarget target, Point p, bool down)
    {
        int x = p.X - target.Bounds.Left, y = p.Y - target.Bounds.Top;
        SendMessageW(target.Handle, down ? 0x201 : 0x202, down ? 1 : 0, (y << 16) | (ushort)x);
    }

    delegate bool WindowCallback(nint window, nint arg);
    [DllImport("user32.dll")]
    static extern bool EnumThreadWindows(uint thread, WindowCallback callback, nint arg);
    [DllImport("kernel32.dll")]
    static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")]
    static extern nint SendMessageW(nint hwnd, int msg, nint wParam, nint lParam);
}
