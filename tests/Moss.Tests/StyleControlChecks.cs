using Moss.Core;
using Moss.Windows;

internal static class StyleControlChecks
{
    public static void Run()
    {
        var initial = new Preferences { Anime = true, Coat = Coat.Cocoa, ReducedMotion = true, Sound = false };
        var changes = new List<Preferences>();
        using var studio = new StudioForm(initial, changes.Add, _ => throw new Exception(), _ => throw new Exception());
        var scene = studio.Controls.OfType<PetScene>().Single();
        studio.Controls.OfType<HeadphonePreview>().Single().Checked = true;
        scene.Action = Act.Wave;

        // A hidden form blocks radio selection. Detach just the page to exercise
        // WinForms keyboard and click handling without showing a desktop window.
        using var page = studio.Controls.OfType<StudioPage>().First();
        studio.Controls.Remove(page);
        var panels = page.Controls.OfType<Panel>();
        var styles = panels.SelectMany(p => p.Controls.OfType<StyleChoice>()).ToArray();
        var cards = panels.Single(p => p.AccessibleName == "Companion").Controls.OfType<ChoiceTile>().ToArray();
        var coats = panels.Single(p => p.AccessibleName == "Coat");
        var canary = page.Controls.OfType<CanaryCoat>().Single();
        var original = styles.Single(s => s.Text == "Original");
        var anime = styles.Single(s => s.Text == "Anime");
        Check(anime.Checked && anime.TabStop && !original.TabStop && changes.Count == 0, "Saved style lost");
        Check(cards.Length == Enum.GetValues<Species>().Length, "Missing companion portrait");
        int meadow = Pixels(scene);
        var portraits = cards.Select(Pixels).ToArray();

        var left = Message.Create(anime.Handle, 0x100, (nint)Keys.Left, 0);
        Check(anime.PreProcessMessage(ref left) && original.Checked && original.TabStop && !anime.TabStop,
            "Style arrow key or tab order failed");
        Check(changes.Single() == initial with { Anime = false }, "Style selection modified other preferences");
        Check(Pixels(scene) != meadow, "Reduced motion kept the old style");
        for (int i = 0; i < cards.Length; i++)
            Check(Pixels(cards[i]) != portraits[i], $"Stale portrait for {cards[i].Text}");

        anime.PerformClick();
        Check(changes.Count == 2 && changes.Last() == initial && scene.Action == Act.Wave && scene.Headphones
            && Pixels(scene) == meadow, "Style switch did not restore the preview");
        Check(cards.Select(Pixels).SequenceEqual(portraits), "Cached portraits did not switch back");
        studio.Sync(initial with { Pet = Species.Finch, Anime = false });
        Check(original.Checked && !coats.Enabled && canary.Visible, "Finch coat or style out of sync");
        anime.PerformClick();
        Check(changes.Last() == initial with { Pet = Species.Finch } && !coats.Enabled && canary.Visible,
            "Style change unlocked the canary coat");
    }

    private static int Pixels(Control control)
    {
        using var frame = new Bitmap(control.Width, control.Height);
        control.DrawToBitmap(frame, control.ClientRectangle);
        var hash = new HashCode();
        // Sample the pet itself, excluding the tile's hover background and label.
        for (int y = frame.Height / 3; y < frame.Height / 2; y++)
        for (int x = frame.Width * 47 / 100; x < frame.Width * 53 / 100; x++)
            hash.Add(frame.GetPixel(x, y).ToArgb());
        return hash.ToHashCode();
    }

    private static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }
}
