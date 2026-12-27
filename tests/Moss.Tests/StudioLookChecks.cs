using Moss.Core;
using Moss.Windows;

internal static class StudioLookChecks
{
    public static void Run()
    {
        var changes = new List<Preferences>();
        var initial = new Preferences { Pet = Species.BlackCat, Guest = true, Coat = Coat.Cocoa,
            ReducedMotion = true, Sound = false, Volume = 63 };
        // Exercise WinForms focus and selection without opening a desktop
        // window, following a link or displaying the system color dialog.
        using var studio = new StudioForm(initial, changes.Add, _ => throw new Exception(), _ => throw new Exception())
            { TopLevel = false, Visible = true };
        var links = studio.Controls.OfType<StudioLink>().Select(button => button.Address);
        Check(links.SequenceEqual(["https://github.com/aryan-astra/Moss",
            "https://buymeacoffee.com/ryanlovescaffeine"]), "Unexpected Studio link targets");
        var looks = studio.Controls.OfType<LookPage>().Single();
        var scene = studio.Controls.OfType<PetScene>().Single();
        StudioKey.Press(studio, Keys.Control | Keys.D4);
        Check(looks.Visible && changes.Count == 0, "Opening Looks changed preferences");
        Check(looks.Controls.Cast<Control>().All(c => looks.ClientRectangle.Contains(c.Bounds)),
            "Appearance controls exceed page bounds");
        var eyes = looks.Controls.OfType<StudioSlider>().Single(s => s.Text == "Eye size");
        var ears = looks.Controls.OfType<StudioSlider>().Single(s => s.Text == "Ear size");
        var reset = looks.Controls.OfType<LookButton>().Single(b => b.Text == "Reset look");
        var live = looks.Controls.OfType<LookButton>().Single(b => b.Text == "Use Live 2D");
        LookSwatch[] Row(string title) => looks.Controls.OfType<Panel>().Single(p => p.AccessibleName == title)
            .Controls.OfType<LookSwatch>().ToArray();

        var coat = Row("Coat color");
        var iris = Row("Eye color");
        var ear = Row("Ear color");
        Check(coat[0].Checked && iris[0].Checked && ear[0].Checked && eyes.Value == 100 && ears.Value == 100,
            "The unmodified look should use default swatches and neutral sizes");
        scene.Action = Act.Wave;
        coat[3].PerformClick();
        var model = initial with { Coat = Coat.Natural, CoatColor = coat[3].Hex };
        Check(changes.Single() == model, "Custom coat did not replace the preset");
        StudioKey.Press(iris[0], Keys.Right);
        ear[2].PerformClick();
        StudioKey.Press(eyes, Keys.End);
        StudioKey.Press(ears, Keys.Home);
        model = model with { EyeColor = iris[1].Hex, EarColor = ear[2].Hex, EyeSize = 1.25f, EarSize = .75f };
        Check(changes.Last() == model && scene.Action == Act.Wave && iris[1].Checked && iris[1].TabStop,
            "Custom colors or proportions changed another setting or interrupted playback");
        ear[0].PerformClick();
        model = model with { EarColor = null };
        Check(changes.Last() == model && ear[0].Checked, "Clearing one channel reset other channels");

        StudioKey.Press(studio, Keys.Control | Keys.D1);
        var gallery = studio.Controls.OfType<StudioPage>().First();
        var presets = gallery.Controls.OfType<Panel>().Single(p => p.AccessibleName == "Coat")
            .Controls.OfType<ChoiceTile>().ToArray();
        Check(!presets.Any(p => p.Checked) && presets.Count(p => p.TabStop) == 1,
            "Custom colors must keep the preset keyboard entry point without selecting a preset");
        presets.Single(p => p.Text == "Mist").PerformClick();
        model = model with { Coat = Coat.Mist, CoatColor = null };
        Check(changes.Last() == model, "Preset coat did not clear a custom color");

        StudioKey.Press(studio, Keys.Control | Keys.Shift | Keys.Tab);
        Check(looks.Visible, "Reverse tab navigation skipped Looks");
        var saved = model with { Sculpted = true, Guest = false, Anime = true, EyeColor = "#429183" };
        studio.Sync(saved);
        Check(!reset.Enabled && !eyes.Enabled && !ears.Enabled && !coat[0].Enabled && live.Visible,
            "Sculpted mode offered unavailable customizations");
        live.PerformClick();
        Check(changes.Last() == saved with { Sculpted = false } && reset.Enabled && !live.Visible,
            "Switching to Live 2D failed to preserve the saved look");
        studio.Sync(saved with { Guest = true });
        Check(eyes.Enabled && ears.Enabled && coat[1].Enabled && !live.Visible &&
            looks.Controls.OfType<LookButton>().Any(button => button.Text == saved.EyeColor),
            "Guest did not expose the saved custom color over a sculpted preference");
        reset.PerformClick();
        Check(changes.Last() == initial with { Coat = Coat.Natural, Anime = true, Sculpted = true },
            "Resetting the look changed unrelated options or left customizations behind");

        // Reduced motion leaves the timer idle. A color change must still
        // replace the cached meadow frame in both styles.
        scene.Action = Act.Idle;
        foreach (bool anime in new[] { false, true })
        {
            var natural = initial with { Anime = anime, Coat = Coat.Natural };
            studio.Sync(natural);
            int before = Pixels(scene);
            coat[7].PerformClick();
            Check(Pixels(scene) != before, "The preview did not repaint after a coat change");
            reset.PerformClick();
            Check(Pixels(scene) == before, "Reset did not restore the original appearance");
        }

        var sections = looks.Controls.OfType<Panel>().Single(c => c.AccessibleName == "Look categories")
            .Controls.OfType<LookSection>().ToArray();
        var wardrobe = looks.Controls.OfType<WardrobePage>().Single();
        var mittens = wardrobe.Controls.OfType<StudioSwitch>().Single();
        Panel Choices(string group) => wardrobe.Controls.OfType<Panel>().Single(c => c.AccessibleName == group);
        var outfits = Choices("Outfit").Controls.OfType<WardrobeCard>().ToArray();
        var threads = Choices("Thread color").Controls.OfType<ThreadSwatch>().ToArray();
        var homes = Choices("Home decorations").Controls.OfType<WardrobeCard>().ToArray();
        Check(outfits.Length == 4 && threads.Length == 5 && homes.Length == 4,
            "Outfit, thread or home choices are missing");
        foreach (bool sculpted in new[] { false, true })
        {
            var plain = saved with { Sculpted = sculpted };
            studio.Sync(plain);
            int count = changes.Count;
            StudioKey.Press(sections[0], Keys.Right);
            Check(wardrobe.Visible && !live.Visible && !eyes.Visible && reset.Enabled && changes.Count == count &&
                sections[1].TabStop && !sections[0].TabStop, "Opening outfits edited or locked the wardrobe");
            Check(wardrobe.Controls.Cast<Control>().All(c => wardrobe.ClientRectangle.Contains(c.Bounds)),
                "Wardrobe controls exceed the Looks page");
            var undressed = Pixels(scene);
            StudioKey.Press(outfits[0], Keys.Right);
            var sweater = plain with { Outfit = Outfit.Sweater };
            Check(changes.Last() == sweater && outfits[1].Checked && outfits[1].TabStop &&
                outfits.Count(c => c.TabStop) == 1 && Pixels(scene) != undressed,
                "Selecting a sweater failed to update the still preview");
            var pine = Pixels(outfits[1]);
            StudioKey.Press(threads[0], Keys.Right);
            Check(changes.Last() == sweater with { Thread = ThreadColor.Berry } && threads[1].Checked &&
                Pixels(outfits[1]) != pine, "Thread color did not update the outfit illustration");
            mittens.AccessibilityObject.DoDefaultAction();
            StudioKey.Press(homes[0], Keys.Left);
            var styled = sweater with { Mittens = true, Thread = ThreadColor.Berry, Decor = HomeDecor.Moonlight };
            Check(changes.Last() == styled && mittens.Checked && homes[^1].Checked && homes[^1].TabStop,
                "Mittens or home selection did not preserve other settings");
            var home = Pixels(homes[0]);
            studio.Sync(styled with { Pet = Species.Bean });
            Check(Pixels(homes[0]) != home, "Home preview stayed on the previous companion");
            studio.Sync(styled);
            outfits[0].PerformClick();
            Check(changes.Last() == styled with { Outfit = Outfit.None } && mittens.Checked,
                "Removing a top should preserve the independent mitten setting");
            reset.PerformClick();
            Check(changes.Last() == plain && !mittens.Checked && homes[0].Checked && threads[0].Checked &&
                Pixels(scene) == undressed, "Wardrobe reset affected the face, coat or other preferences");
            StudioKey.Press(sections[1], Keys.Left);
            Check(!wardrobe.Visible && eyes.Visible && live.Visible == sculpted && reset.Enabled != sculpted,
                "Returning to Face and coat lost the customization state");
        }
    }

    private static int Pixels(Control scene)
    {
        using var bitmap = new Bitmap(scene.Width, scene.Height);
        scene.DrawToBitmap(bitmap, scene.ClientRectangle);
        var hash = new HashCode();
        for (int y = scene.Height / 3; y < scene.Height * 3 / 4; y += 3)
        for (int x = scene.Width / 4; x < scene.Width * 3 / 4; x += 3)
            hash.Add(bitmap.GetPixel(x, y).ToArgb());
        return hash.ToHashCode();
    }

    private static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }
}
