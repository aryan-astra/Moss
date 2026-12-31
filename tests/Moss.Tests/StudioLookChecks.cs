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
        var links = studio.Controls.OfType<StudioShortcut>().OrderBy(button => button.Left).ToArray();
        Check(links.Select(button => button.Text).SequenceEqual(["Star on GitHub", "Donate"]) &&
            links.Select(button => button.Address).SequenceEqual(["https://github.com/aryan-astra/Moss",
                "https://buymeacoffee.com/ryanlovescaffeine"]) &&
            links.All(button => button.AccessibleRole == AccessibleRole.Link && button.TabStop &&
                button.AccessibleName == button.Text && studio.ClientRectangle.Contains(button.Bounds)) &&
            links[0].TabIndex < links[1].TabIndex && links[0].Right < links[1].Left,
            "Studio footer links are missing, out of order or point to the wrong destination");
        var looks = studio.Controls.OfType<LookPage>().Single();
        var scene = studio.Controls.OfType<PetScene>().Single();
        var backgrounds = studio.Controls.OfType<Panel>().Single(p => p.AccessibleName == "Preview backgrounds")
            .Controls.OfType<PreviewBackground>().ToArray();
        var light = Pixels(scene);
        StudioKey.Press(backgrounds[0], Keys.End);
        Check(backgrounds.Length == 6 && backgrounds[^1].Checked && Pixels(scene) != light,
            "Could not switch to the meadow");
        StudioKey.Press(backgrounds[^1], Keys.Home);
        Check(backgrounds[0].Checked && Pixels(scene) == light && changes.Count == 0,
            "Preview background changed the saved appearance");
        StudioKey.Press(backgrounds[0], Keys.Up);
        Check(backgrounds[^1].Checked, "Up did not wrap to the meadow");
        StudioKey.Press(backgrounds[^1], Keys.Down);
        Check(backgrounds[0].Checked, "Down did not wrap back to sage");
        var customize = studio.Controls.OfType<StudioPage>().Single(page => page.Visible)
            .Controls.OfType<StudioShortcut>().Single();
        customize.PerformClick();
        Check(looks.Visible && changes.Count == 0, "Opening Looks changed preferences");
        Check(looks.Controls.Cast<Control>().All(c => looks.ClientRectangle.Contains(c.Bounds)),
            "Appearance controls exceed page bounds");
        var eyes = looks.Controls.OfType<StudioSlider>().Single(s => s.Text == "Eye size");
        var ears = looks.Controls.OfType<StudioSlider>().Single(s => s.Text == "Ear size");
        var softness = looks.Controls.OfType<StudioSlider>().Single(s => s.Text == "Softness");
        Check(!softness.Visible, "Live 2D exposed a sculpted material setting");
        var reset = looks.Controls.OfType<LookButton>().Single(b => b.Text == "Reset look");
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
        int repaints = 0;
        scene.Invalidated += CountRepaint;
        studio.Sync(model);
        scene.Invalidated -= CountRepaint;
        Check(repaints == 0, "A desktop echo repainted the same studio settings");
        void CountRepaint(object? sender, InvalidateEventArgs args) => repaints++;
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

        var pigment = looks.Controls.OfType<Panel>().Single(p => p.AccessibleName == "Coat presets");
        var presets = pigment.Controls.OfType<Panel>().Single(p => p.AccessibleName == "Coat")
            .Controls.OfType<ChoiceTile>().ToArray();
        Check(!presets.Any(p => p.Checked) && presets.Count(p => p.TabStop) == 1,
            "Custom colors must keep the preset keyboard entry point without selecting a preset");
        presets.Single(p => p.Text == "Mist").PerformClick();
        model = model with { Coat = Coat.Mist, CoatColor = null };
        Check(changes.Last() == model, "Preset coat did not clear a custom color");

        StudioKey.Press(studio, Keys.Control | Keys.D1);
        StudioKey.Press(studio, Keys.Control | Keys.Shift | Keys.Tab);
        Check(studio.Controls.OfType<StudioPage>().Single(page => page.Visible).AccessibleName == "Contact" &&
            !looks.Visible, "Reverse tab navigation skipped Contact");
        StudioKey.Press(studio, Keys.Control | Keys.Shift | Keys.Tab);
        Check(looks.Visible, "Reverse tab navigation skipped Looks");
        var saved = model with { Sculpted = true, Guest = false, Anime = true, EyeColor = "#429183" };
        studio.Sync(saved);
        Check(reset.Enabled && eyes.Enabled && ears.Enabled && coat[0].Enabled && scene.AccessibleName!.Contains("Sculpted 3D"),
            "Sculpted controls are unavailable");
        iris[2].PerformClick();
        Check(changes.Last() == saved with { EyeColor = iris[2].Hex }, "Editing a 3D look lost the saved style");
        studio.Sync(saved with { Guest = true });
        Check(eyes.Enabled && ears.Enabled && coat[1].Enabled &&
            looks.Controls.OfType<LookButton>().Any(button => button.Text == saved.EyeColor),
            "Guest did not expose the saved custom color over a sculpted preference");
        reset.PerformClick();
        Check(changes.Last() == initial with { Coat = Coat.Natural, Anime = true, Sculpted = true },
            "Resetting the look changed unrelated options or left customizations behind");

        // Reduced motion leaves the timer idle. A color change must still
        // replace the cached meadow frame in both styles.
        scene.Action = Act.Idle;
        foreach (bool sculpted in new[] { false, true })
        foreach (bool anime in new[] { false, true })
        {
            var natural = initial with { Anime = anime, Sculpted = sculpted, Coat = Coat.Natural };
            studio.Sync(natural);
            int before = Pixels(scene);
            coat[7].PerformClick();
            Check(Pixels(scene) != before, "The preview did not repaint after a coat change");
            reset.PerformClick();
            Check(Pixels(scene) == before, "Reset did not restore the original appearance");
        }

        // A slider edit must refresh both the still meadow and the hidden gallery.
        var solid = saved with { Softness = 0 };
        studio.Sync(solid);
        Check(softness.Visible && softness.Value == 0, "Sculpted softness did not follow saved settings");
        int solidScene = Pixels(scene), solidPortrait = GalleryPixels();
        StudioKey.Press(softness, Keys.End);
        Check(changes.Last() == solid with { Softness = 100 } && softness.Value == 100,
            "Softness changed unrelated preferences or missed its upper limit");
        Check(Pixels(scene) != solidScene, "Reduced motion kept the previous material in the meadow");
        Check(GalleryPixels() != solidPortrait, "The gallery reused a portrait with the previous softness");

        int GalleryPixels()
        {
            StudioKey.Press(studio, Keys.Control | Keys.D1);
            var tile = studio.Controls.OfType<StudioPage>().Single(p => p.Visible).Controls.OfType<Panel>()
                .SelectMany(group => group.Controls.OfType<ChoiceTile>()).Single(t => t.Checked);
            int pixels = Pixels(tile);
            StudioKey.Press(studio, Keys.Control | Keys.D4);
            return pixels;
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
            Check(wardrobe.Visible && !eyes.Visible && !softness.Visible && reset.Enabled && changes.Count == count &&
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
            Check(!wardrobe.Visible && eyes.Visible && softness.Visible == sculpted && reset.Enabled,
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
