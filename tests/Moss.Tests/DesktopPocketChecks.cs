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
        sample = new(center - new Vector2(250, 100), Buttons.Left, Buttons.Left);
        Step();
        Check(!pocket.Receiving && !play.HasPriority(cheek), "ordinary desktop drag started collecting files");
        sample = new(center);
        Step();
        shell = true;
        sample = new(center - new Vector2(250, 100), Buttons.Left, Buttons.Left);
        Step();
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
        Tap(cheek);
        var bag = new Point(hit.Badge.Left + hit.Badge.Width / 2, hit.Badge.Top + hit.Badge.Height / 2);
        Mouse(0x201, bag);
        var press = play.Read(new(new(bag.X, bag.Y), Buttons.Left, Buttons.Left));
        Check(play.HoldingPocket, "pressing the bag would trigger a paw instead");
        play.Show(view.Head, press, true, false, pocket: hit);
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
        pocket.Hide();
        Check(pocket.Count == 2, "hiding lost the session pocket");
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
