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
            var box = CompanionView.Face(pet, art.Head, art.Bounds);
            var head = DirectPlay.PettingArea(new(middle.X, middle.Y, (int)(box.Width * scale),
                (int)(box.Height * scale)), headphones);
            Point cheek = new(head.X + head.Width / 2, head.Y + head.Height / 2);
            play.Show(head, new(origin, Buttons.Left), true, false);
            if (play.HasPriority(cheek)) throw new Exception("A drag outside the pet armed the face");
            play.Show(head, new(origin), true, false);
            if (!play.HasPriority(cheek) || play.HasPriority(middle))
                throw new Exception("A head target missed the cheek or covered a transparent corner");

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
                play.TryPet(new(position), head, frame, prefs, dpi, .04f, now += .04, out frame);
                if (frame.Pose.Action == Act.Dizzy) break;
            }
            if (frame.Pose.Action != Act.Dizzy || cues.Count(c => c == SoundCue.Rub) != 1)
                throw new Exception($"{pet} at {dpi}× finished on {frame.Pose.Action} with {cues.Count} cues");
            play.Reset();
            if (play.HasPriority(cheek) || play.Active) throw new Exception("Touch survived hiding the pet");
        }

        foreach (var kind in new[] { Activity.Butterfly, Activity.Bubble, Activity.Yarn, Activity.Football })
        {
            cues.Clear();
            toys.Toss(kind, middle, area, 1);
            play.Show(Rectangle.Empty, new(origin), false, false);
            var target = VisibleTarget();
            Button(target, middle, true);
            var pressed = play.Read(new(origin, Buttons.Left, Buttons.Left));
            var filtered = toys.Update(pressed, .02f, area, 1, origin, .56f);
            if ((filtered.Pressed | filtered.Held) != Buttons.None)
                throw new Exception("A grab leaked through to the follower");
            play.Show(Rectangle.Empty, pressed, false, false);
            if (kind == Activity.Bubble)
            {
                if (toys.CanGrab || cues.Count(c => c == SoundCue.Pop) != 1)
                    throw new Exception("A real down and raw edge must pop exactly once");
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
    }

    static PlayTarget VisibleTarget()
    {
        var targets = new List<PlayTarget>();
        EnumThreadWindows(GetCurrentThreadId(), (window, _) =>
        {
            if (NativeWindow.FromHandle(window) is PlayTarget target && !target.Bounds.IsEmpty) targets.Add(target);
            return true;
        }, 0);
        return targets.Single();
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
