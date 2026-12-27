using System.Numerics;
using Moss.Core;
using Moss.Windows;

public static class ListeningChecks
{
    public static void Run()
    {
        var listen = new Listening();
        var track = new MediaSnapshot(true, "Test", "Artist", "Moss fixture", true, true, true, .76f) { Session = new() };
        var pause = track with { Playing = false };
        Rectangle pet = new(-221, 30, 56, 68);
        Rectangle ears = new(-214, 47, 44, 23);
        Rectangle card = new(-335, 103, 284, 112);
        Vector2 ear = new(-176, 50), button = new(-214, 176), away = new(-602, 704);
        void Move(double time, MediaSnapshot state, Vector2 point, Buttons held = 0, Buttons pressed = 0,
            bool quiet = false) =>
            listen.Update(state, new(point, held, pressed), ears, pet, listen.Open ? card : Rectangle.Empty,
                1, time, .033f, quiet);

        Move(1, pause, ear);
        Check(!listen.Wearing && !listen.Holding, "Inactive on startup");
        Move(2, track, ear, Buttons.Left);
        Check(listen.Wearing && !listen.Holding && listen.Beat is > 0 and <= 1, "An existing drag should pass through");
        Move(2.01, track, ear);
        listen.Update(track, new(ear), Rectangle.Empty, pet, Rectangle.Empty, 1, 2.195, .033f, false);
        Check(!listen.Open && !listen.Holding, "A transparent gap opened the media controls");
        Move(2.2, track, ear);
        Move(2.4, track, ear);
        Check(listen.Interactive && !listen.Holding && !listen.Open, "A hover must not freeze the pet or open a player");
        Move(2.45, track, ear, Buttons.Right, Buttons.Right);
        Check(!listen.Open, "Opened the player with a secondary click");
        Move(2.5, track, ear, Buttons.Left, Buttons.Left);
        Check(listen.Open && listen.Holding && listen.Anchor == pet, "Headset click did not reveal the track");
        Move(2.6, track, new(-196, 101));
        Check(listen.Open, "Crossing the gap closed the controls");
        Move(2.7, pause, button, Buttons.Left, Buttons.Left);
        Move(15, pause, button);
        Check(listen.Open && listen.Wearing && listen.Beat == 0, "Cannot resume from card");
        Move(16, pause, away);
        Move(17, pause, away);
        Check(!listen.Open && !listen.Wearing, "Paused player did not release");
        Move(18, track, ear, Buttons.Left, Buttons.Left);
        Move(20, track, away, quiet: true);
        Check(listen.Open && listen.Beat == 0, "Pinned card or reduced motion");
        Move(21, track, away, Buttons.Left, Buttons.Left);
        Check(!listen.Open && !listen.Holding, "Outside click must dismiss");
        listen.ShowFromTray(pause);
        Move(22, pause, away);
        Check(listen.Open, "Cannot open paused player from tray");
        Move(23, pause with { Source = "Other" }, button);
        Check(!listen.Wearing && !listen.Open, "Stale media session");
        var anonymous = new MediaSnapshot(true, Source: "App", Level: float.NaN);
        Move(24, anonymous, ear, Buttons.Left, Buttons.Left);
        Check(listen.Wearing && !listen.Interactive && !listen.Holding && !listen.Open && listen.Beat == 0,
            "Anonymous audio blocked the pet or displayed a placeholder");
        listen.ShowFromTray(track);
        Move(25, anonymous, away);
        Move(26, track, away);
        Check(!listen.Open, "A stale tray request opened a later track");
        Move(27, track, ear, Buttons.Left, Buttons.Left);
        Move(28, track, ear, Buttons.Left, Buttons.Left);
        Check(!listen.Open, "A second click on the headphones must dismiss the player");
        Move(29, track, ear, Buttons.Left, Buttons.Left);
        Move(30, anonymous with { Source = track.Source }, button);
        Check(!listen.Open && !listen.Holding && !listen.Interactive, "A vanished track left interactive controls");
        listen.Reset();
        Check(!listen.Holding && !listen.Wearing && listen.Beat == 0, "Disable must release the pointer");

        double clock = 31;
        float Response(float level, int count)
        {
            var audio = track with { Level = level };
            for (int i = 0; i < count; i++) Move(clock += .033, audio, away);
            return listen.Beat;
        }
        Check(Response(0, 60) == 0, "Invented a beat for a silent meter");
        float onset = Response(.7f, 3);
        float sustained = Response(.7f, 80);
        Check(onset is > .5f and <= 1 && sustained > 0 && sustained < onset / 2,
            "An accent should settle on sustained sound");
        Check(Response(0, 3) > 0 && Response(0, 50) < .005f, "Meter decay jumped or stuck");
        Check(Response(.7f, 3) > .5f, "A fresh attack did not bring back the movement");
        Move(clock + .033, pause, away);
        Check(listen.Beat > 0, "A pause cut off a nod abruptly");
        Move(clock + .5, pause, away);
        Check(listen.Beat == 0 && listen.Wearing, "Paused playback should settle while resume is available");

        var replacement = track with { Session = new() };
        listen.ShowFromTray(track);
        Move(clock + 1, replacement, ear, Buttons.Left, Buttons.Left);
        Check(!listen.Open && !listen.Holding, "A pending tray click crossed into an identical browser session");
        Move(clock + 2, track, away);
        Check(!listen.Open, "A rejected tray click was replayed on the previous session");
        listen.ShowFromTray(replacement);
        Move(clock + 3, replacement with { Level = .11f }, away);
        Check(listen.Open, "A new player explicitly chosen in the tray did not open");
        Move(clock + 4, track, away);
        Check(!listen.Open, "An open card moved to a different session with the same tags");
        listen.ShowFromTray(track);
        Move(clock + 5, track with { Title = "A different track" }, away);
        Check(!listen.Open, "A track change did not cancel a pending tray request");
        listen.ShowFromTray(track);
        Move(clock + 6, track with { Source = "Another app" }, away);
        Check(!listen.Open, "A tray request crossed into another app");
    }

    static void Check(bool valid, string reason)
    {
        if (!valid) throw new InvalidOperationException(reason);
    }
}
