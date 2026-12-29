using Moss.Core;
using Moss.Windows;

internal static class PersonalLookChecks
{
    private static readonly Preferences Shared = new()
    {
        Pet = Species.BlackCat, Coat = Coat.Mist, EarSize = .93f, Outfit = Outfit.Tee,
        Thread = ThreadColor.Sky, Decor = HomeDecor.Lanterns, Volume = 61, Sound = false, ReducedMotion = true
    };

    public static void Run()
    {
        var temp = Directory.CreateTempSubdirectory("Moss-looks-");
        try
        {
            string file = Path.Combine(temp.FullName, "companion.json");
            var store = new PreferenceStore(temp.FullName);
            Check(store.Save(Shared) && store.Load() == Shared &&
                !File.ReadAllText(file).Contains("PetLooks"), "Shared profiles changed their format");
            var selected = PersonalLooks.SetPersonal(Shared, true);
            var privateLook = PersonalLooks.Update(selected, selected with
            {
                EyeColor = "#040506", Coat = Coat.Ginger, Outfit = Outfit.Sweater, Mittens = true,
                EarSize = 1.19f, Decor = HomeDecor.Moonlight, Volume = 9, Anime = true, Sculpted = true
            });
            Check(selected.PetLooks!["soot"].Coat == Coat.Mist, "A look edit mutated an earlier snapshot");
            var midnight = Roster.Companions.Single(pet => pet.Id == "midnight");
            var guest = PersonalLooks.Update(privateLook, midnight.Select(privateLook));
            Check(guest is { SharedLook: null, Volume: 9, Anime: true, Sculpted: true } &&
                SameLook(guest, Shared), "A guest sharing a species inherited the resident’s look");
            var newer = guest with { Outfit = Outfit.Scarf, EyeColor = "#7766bb", Sound = true };
            var again = PersonalLooks.Select(newer, Roster.Current(Shared));
            Check(SameLook(again, privateLook) && again.Sound, "Switching back lost the private look or global audio");
            var disabled = PersonalLooks.SetPersonal(again, false);
            Check(SameLook(disabled, newer) && disabled.SharedLook == null, "Switching off did not rejoin the shared look");
            Check(store.Save(disabled) && SameLook(PersonalLooks.SetPersonal(store.Load(), true), privateLook),
                "Re-enabling a saved look lost its previous details");

            var roster = Roster.Companions;
            var expected = new SavedAppearance[roster.Count];
            var current = Shared;
            for (int i = 0; i < roster.Count; i++)
            {
                // Exercise the full valid interval even once the gallery
                // contains more than 51 companions.
                float step = .5f * i / Math.Max(1, roster.Count - 1);
                var pet = PersonalLooks.SetPersonal(PersonalLooks.Select(current, roster[i]), true);
                current = PersonalLooks.Update(pet, pet with
                {
                    Coat = Coat.Natural, CoatColor = $"#34{i:x4}", EyeColor = $"#52{i:x4}", EarColor = $"#a9{i:x4}",
                    EyeSize = .75f + step, EarSize = 1.25f - step,
                    Outfit = (Outfit)(i % 4), Thread = (ThreadColor)(i % 5), Decor = (HomeDecor)(i % 4),
                    Mittens = i % 2 == 1
                });
                expected[i] = PersonalLooks.Capture(current);
            }
            Check(store.Save(current) && new FileInfo(file).Length < 64 * 1024, "All looks must fit the existing profile");
            current = store.Load();
            Check(current.PetLooks?.Count == roster.Count && current.SharedLook == PersonalLooks.Capture(Shared),
                "Save lost the shared look or some individual looks");
            for (int i = 0; i < roster.Count; i++)
            {
                current = PersonalLooks.Select(current, roster[i]);
                Check(PersonalLooks.Capture(current) == expected[i], $"Lost saved settings for {roster[i].Name}");
            }
            Check(store.Save(current), "Unable to back up all looks");
            File.WriteAllText(file, "{");
            Check(store.Load().PetLooks?.Count == roster.Count, "Profile recovery dropped individual looks");

            File.WriteAllText(file, """
                {"Pet":"BlackCat","Volume":47,"Coat":"Cocoa","PetLooks":{
                  "gone":{"Coat":"Mist"},"soot":{"Coat":"Ginger","EyeSize":91,"EarSize":-1,
                    "EyeColor":" #00A0FB ","EarColor":"bad","Thread":"Unknown","Outfit":999,"Decor":42},
                  "moss":null,"midnight":{"Mittens":"invalid"},"tiger":{"Outfit":"Scarf"}}}
                """);
            var clean = store.Load();
            Check(clean is { Volume: 47, Coat: Coat.Ginger, EyeSize: 1.25f, EarSize: .75f, EyeColor: "#00a0fb",
                EarColor: null, Thread: ThreadColor.Pine, Outfit: Outfit.None, Decor: HomeDecor.Natural,
                PetLooks.Count: 2, SharedLook.Coat: Coat.Cocoa } && clean.PetLooks["tiger"].Outfit == Outfit.Scarf,
                "Invalid entries should not affect other preferences or other pets");
            File.WriteAllText(file, """{"Pet":"Bean","Volume":29,"PetLooks":false}""");
            Check(store.Load() is { Pet: Species.Bean, Volume: 29, PetLooks: null },
                "A malformed optional map displaced the primary settings");
        }
        finally { temp.Delete(true); }
    }

    public static void Studio()
    {
        var current = Shared;
        using var studio = new StudioForm(Shared, value => current = value, _ => throw new Exception(),
            _ => throw new Exception()) { TopLevel = false, Visible = true };
        var looks = studio.Controls.OfType<LookPage>().Single();
        var personal = looks.Controls.OfType<StudioSwitch>().Single(c => c.Text == "Only this pet");
        var categories = looks.Controls.OfType<Panel>().Single(row => row.AccessibleName == "Look categories")
            .Controls.OfType<LookSection>().ToArray();
        var gallery = studio.Controls.OfType<StudioPage>().First().Controls.OfType<Panel>();
        var cats = gallery.Single(row => row.AccessibleName == "Cats companions").Controls.OfType<ChoiceTile>();
        StudioKey.Press(studio, Keys.Control | Keys.D4);
        Check(personal.Visible && personal.TabStop && !personal.Checked, "Looks must start in shared mode");
        personal.AccessibilityObject.DoDefaultAction();
        var eyes = looks.Controls.OfType<StudioSlider>().Single(s => s.Text == "Eye size");
        StudioKey.Press(eyes, Keys.End);
        StudioKey.Press(categories[0], Keys.Right);
        Check(personal.Visible && personal.Checked, "Switching sections lost Only this pet");
        looks.Controls.OfType<LookButton>().Single(b => b.Text == "Reset styles").PerformClick();
        Check(current is { Outfit: Outfit.None, Decor: HomeDecor.Natural, EyeSize: 1.25f },
            "Private outfit reset cleared face edits");

        StudioKey.Press(categories[1], Keys.Left);
        var presets = looks.Controls.OfType<Panel>().Single(row => row.AccessibleName == "Coat presets")
            .Controls.OfType<Panel>().Single(row => row.AccessibleName == "Coat").Controls.OfType<ChoiceTile>();
        presets.Single(c => c.Text == "Snow").PerformClick();
        StudioKey.Press(studio, Keys.Control | Keys.D1);
        cats.Single(c => c.Text == "Midnight").PerformClick();
        Check(!personal.Checked && SameLook(current, Shared), "Preset or outfit reset changed another pet");
        cats.Single(c => c.Text == "Soot").PerformClick();
        Check(personal.Checked && current is { Coat: Coat.Snow, EyeSize: 1.25f, Outfit: Outfit.None },
            "The gallery did not restore the saved look");
        StudioKey.Press(studio, Keys.Control | Keys.D4);
        looks.Controls.OfType<LookButton>().Single(b => b.Text == "Reset look").PerformClick();
        Check(current is { Coat: Coat.Natural, EyeSize: 1, EarSize: 1 }, "Private face reset failed");
        personal.AccessibilityObject.DoDefaultAction();
        Check(!personal.Checked && SameLook(current, Shared), "Returning to shared styling lost its settings");
    }

    private static bool SameLook(Preferences a, Preferences b) =>
        PersonalLooks.Capture(a) == PersonalLooks.Capture(b);

    private static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }
}
