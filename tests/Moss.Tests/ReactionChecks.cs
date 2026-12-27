using Moss.Core;
using Moss.Windows;

internal static class ReactionChecks
{
    static readonly Preferences Options = new() { Reactions = true };
    static readonly PointerSample Busy = new(default, Busy: true);

    public static void Run()
    {
        Loading();
        Resources();
        Attention();
        Expressions();
    }

    static void Loading()
    {
        var state = new DesktopReactions(() => default);
        ReactionKind Tick(double now, bool busy = true) =>
            state.Update(now, busy ? Busy : default, default, Options, false, false).Kind;
        Check(Tick(0) == ReactionKind.None && Tick(.35, false) == ReactionKind.None, "short wait");
        Tick(.4);
        Check(Tick(.84) == ReactionKind.None && Tick(.86) == ReactionKind.Waiting, "wait threshold");
        Check(Tick(1, false) == ReactionKind.Waiting && Tick(1.08) == ReactionKind.Waiting, "cursor flicker");
        for (int i = 12; i <= 30; i++) Tick(i / 10d);
        Check(Tick(3.1) == ReactionKind.None, "wait loops endlessly");
        Check(Tick(3.4, false) == ReactionKind.Relieved, "long wait recovery");
        for (int i = 35; i <= 55; i++) Tick(i / 10d, false);
        Tick(5.6);
        Check(Tick(6.1) == ReactionKind.None, "wait cooldown");
        Tick(6.2, false);
        Tick(14);
        Check(Tick(14.5) == ReactionKind.Waiting, "new wait never rearmed");
        state.Reset();
        Check(Tick(14.6, false) == ReactionKind.None, "stale recovery");
    }

    static void Resources()
    {
        ProcessorTimes start = new(100, 200, 500);
        Check(new ProcessorTimes(120, 260, 540).UsageSince(start) == 80, "kernel includes idle");
        Check(start.UsageSince(null) == null && start.UsageSince(start) == null &&
            new ProcessorTimes(90, 300, 600).UsageSince(start) == null &&
            new ProcessorTimes(180, 250, 600).UsageSince(start) == null, "invalid baseline");

        int reads = 0;
        uint? ram = 50;
        ulong idle = 0, delta = 5;
        var state = new DesktopReactions(() =>
        {
            reads++;
            idle += delta;
            return new(new(idle, (ulong)reads * 100, 0), ram);
        });
        ReactionKind Tick(double now) => state.Update(now, default, default, Options, false, false).Kind;
        for (int i = 0; i < 800; i++) Tick(i / 100d);
        Check(reads == 4 && !state.Pressure, "polling rate or sustained interval");
        Check(Tick(8) == ReactionKind.Weary && state.Pressure, "sustained CPU");
        delta = 25;
        for (int t = 10; t <= 18; t += 2) Tick(t);
        Check(state.Pressure, "CPU hysteresis");
        delta = 75;
        for (int t = 20; t <= 24; t += 2) Tick(t);
        Check(state.Pressure, "brief CPU respite");
        Tick(26);
        Check(!state.Pressure, "CPU recovery");
        ram = 94;
        for (int t = 28; t <= 32; t += 2) Tick(t);
        ram = null;
        Tick(34);
        ram = 92;
        for (int t = 36; t <= 40; t += 2) Tick(t);
        Check(!state.Pressure, "missing reading counted as high");
        Check(Tick(42) == ReactionKind.None && state.Pressure, "RAM threshold and shared cooldown");
        ram = 87;
        for (int t = 44; t <= 52; t += 2) Tick(t);
        Check(state.Pressure, "RAM hysteresis");
        ram = 70;
        for (int t = 54; t <= 60; t += 2) Tick(t);
        Check(!state.Pressure, "RAM recovery");
        ram = 98;
        Tick(100);
        Tick(102);
        Tick(104);
        Check(Tick(106) == ReactionKind.Weary, "RAM reaction");
        Check(Tick(130) == ReactionKind.None && !state.Pressure, "stale resume");

        var blocked = new DesktopReactions(() => new(null, 97));
        for (int t = 0; t <= 6; t += 2)
            Check(blocked.Update(t, default, default, Options, false, true) == default, "interrupted play");
        Check(blocked.Update(6.1, default, default, Options, false, false).Kind == ReactionKind.Weary,
            "sustained load lost while playing");
        Check(blocked.Update(8.2, default, default, Options, false, false) == default, "repeated weary gesture");
    }

    static void Attention()
    {
        int reads = 0;
        var state = new DesktopReactions(() => { reads++; return default; });
        foreach (var settings in new[] { Options with { ReducedMotion = true }, Options with { Reactions = false } })
            Check(state.Update(0, Busy, default, settings, false, false) == default && reads == 0,
                "disabled polling");
        for (int i = 0; i < 20; i++)
        {
            Check(state.Update(i * .1, Busy, default, Options, true, false) == default, "typing interruption");
            Check(state.Update(i * .1, Busy, default, Options, false, true) == default, "blocked interruption");
        }
        state.Update(2, Busy, default, Options, false, false);
        Check(state.Update(2.5, Busy, default, Options, false, false).Kind == ReactionKind.Waiting, "missing wait");
        Check(state.Update(2.6, Busy with { Held = Buttons.Left }, default, Options, false, false) == default,
            "drag priority");
        for (int i = 30; i <= 100; i++)
            Check(state.Update(i * .1, Busy, new(Act.Sleep), Options, false, false) == default, "nap interrupted");
        Check(state.Update(10.1, default, new(Act.Wake), Options, false, false).Kind == ReactionKind.Welcome,
            "gentle return");
        Check(state.Update(10.2, default, new(Act.Run), Options, false, false) == default, "chase delayed");
    }

    static void Expressions()
    {
        var pose = new Pose(Act.Sit, AimX: -12, Seated: 1);
        var wait = new DesktopReaction(ReactionKind.Waiting, .4f);
        foreach (var companion in Roster.Companions)
        {
            var options = companion.Select(Options);
            var next = wait.Apply(options, pose);
            Check(next.Gaze is >= -1 and < 0 && next with { Gaze = 0, Blink = 0, Twitch = 0 } == pose,
                $"expression moved {companion.Name}'s body");
        }
        var cat = Options with { Pet = Species.Cat, Guest = true };
        Check(wait.Apply(cat with { Breed = "bengal" }, pose) != wait.Apply(cat with { Breed = "ragdoll" }, pose),
            "shared species lost distinct personalities");
        Check(wait.Apply(Options with { ReducedMotion = true }, pose) == pose &&
            wait.Apply(Options with { Reactions = false }, pose) == pose, "motion opt-out");
        using var frame = new Bitmap(123, 123);
        RectangleF bounds = new(46, 55, 115, 90);
        PointF head = new(110, 80);
        ReactionArt.Draw(frame, Options with { Effects = false }, pose, wait, head, bounds);
        Check(!Painted(), "effects opt-out");
        foreach (var reaction in new[] { wait, new DesktopReaction(ReactionKind.Weary, .5f) })
        {
            using (var g = Graphics.FromImage(frame)) g.Clear(Color.Transparent);
            ReactionArt.Draw(frame, Options, pose, reaction, head, bounds);
            Check(Painted(), "missing accent");
        }

        bool Painted()
        {
            for (int y = 0; y < frame.Height; y++)
                for (int x = 0; x < frame.Width; x++)
                    if (frame.GetPixel(x, y).A != 0) return true;
            return false;
        }
    }

    static void Check(bool ok, string reason)
    {
        if (!ok) throw new Exception("Desktop reactions: " + reason);
    }
}
