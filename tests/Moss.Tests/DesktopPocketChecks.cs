using System.Numerics;
using System.Runtime.InteropServices;
using Moss.Core;
using Moss.Windows;

internal static class DesktopPocketChecks
{
    public static void Run()
    {
        foreach (var test in new[] { (false, 1f), (true, 1.5f), (false, 2f) })
            Exercise(test.Item1, test.Item2);
    }

    static void Exercise(bool sculpted, float dpi)
    {
        var screen = SystemInformation.VirtualScreen;
        var work = new Rectangle(screen.Left - 2300, screen.Top - 1440, 2000, 1200);
        var center = new Vector2(work.Left + 900, work.Top + 570);
        var settings = new Preferences { Pet = Species.Bean, Size = 90, Sculpted = sculpted };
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
            pocket.Read(sample, true, false, view.Silhouette, work, dpi, false, now += dt, dt);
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

        void Mouse(int message, Point p)
        {
            Check(GetWindowRect(play.FaceHandle, out var rect), "missing hit surface");
            SendMessageW(play.FaceHandle, message, 0, ((p.X - rect.X) & 65535) | ((p.Y - rect.Y) << 16));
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
}
