using System.Numerics;
using Moss.Core;
using Moss.Windows;

public static class ListeningChecks
{
    public static void Run()
    {
        var listen = new Listening();
        var track = new MediaSnapshot(true, "Test", "Artist", "Moss fixture", true, true, true, .76f);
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
        Check(listen.Holding && !listen.Open, "Pet should stop on approach");
        Move(2.4, track, ear);
        Check(listen.Open && listen.Anchor == pet, "Stable hover should reveal track");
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
        listen.ShowFromTray();
        Move(22, pause, away);
        Check(listen.Open, "Cannot open paused player from tray");
        Move(23, pause with { Source = "Other" }, button);
        Check(!listen.Wearing && !listen.Open, "Stale media session");
        Move(24, new(true, Source: "App", Level: float.NaN), ear);
        Check(listen.Wearing && float.IsFinite(listen.Beat), "Audio without metadata");
        listen.Reset();
        Check(!listen.Holding && !listen.Wearing && listen.Beat == 0, "Disable must release the pointer");
    }

    static void Check(bool valid, string reason)
    {
        if (!valid) throw new InvalidOperationException(reason);
    }
}
