using Moss.Core;
using Moss.Windows;

public static class StorageChecks
{
    public static void Run()
    {
        var temp = Directory.CreateTempSubdirectory("Moss-storage-");
        try
        {
            string directory = Path.Combine(temp.FullName, "Moss");
            string path = Path.Combine(directory, "companion.json");
            string legacy = Path.Combine(directory, "settings.json");
            var store = new PreferenceStore(directory);
            var initial = new Preferences { Pet = Species.Mouse, Sculpted = true };
            Check(store.Load() == initial && initial.Gap == 18 && initial.ShowNightBulb && initial.MicReactions &&
                initial.PocketScreenshots && Roster.Current(initial).Id == "pipkin"
                && !Directory.Exists(directory), "Read-only first launch with Pipkin the mouse");

            var first = new Preferences
            {
                Pet = Species.BlackCat,
                Coat = Coat.Mist,
                Anime = true,
                Size = 160,
                Softness = 26,
                Speed = 40,
                Gap = 80,
                Outline = false,
                Effects = false,
                ReducedMotion = true,
                Sound = false,
                Media = false,
                HideFullscreen = false,
                ShowNightBulb = false,
                MicReactions = false,
                PocketScreenshots = false,
                NightBulbPosition = .719f,
                Explore = false,
                Tempo = 115,
                Volume = 70
            };
            Check(store.Save(first) && new PreferenceStore(directory).Load() == first, "Round trip");
            string original = File.ReadAllText(path);
            File.WriteAllText(legacy, "legacy");

            var invalid = first with { Pet = (Species)100, Coat = (Coat)(-1), Size = 0, Speed = 999, Gap = -1, Softness = -1 };
            var safe = first with { Pet = Species.Cat, Coat = Coat.Natural, Size = 36, Speed = 200, Gap = 0, Softness = 0 };
            Check(store.Save(invalid) && store.Load() == safe, "Save validation");
            Check(File.ReadAllText(path + ".bak") == original, "Backup contains previous version");

            File.WriteAllText(path, """{"Pet":"Axolotl","Size":74,"FadeTyping":true,"Sound":true}""");
            Check(store.Load() == new Preferences { Pet = Species.Cat, Size = 74, Sound = true },
                "Retired pet preserves other preferences");
            File.WriteAllText(path, """{"Volume":130,"Tempo":-1,"Softness":120,"NightBulbPosition":25}""");
            Check(store.Load() == new Preferences { Pet = Species.Mouse, Volume = 100, Tempo = 50, Softness = 100, NightBulbPosition = 1 },
                "A profile without a pet gets the mouse and keeps its other settings in range");
            File.WriteAllText(path, """{"pet":"Cat","Volume":35}""");
            Check(store.Load() is { Pet: Species.Cat, Volume: 35 }, "Respect an explicit cat selection");
            File.WriteAllText(path, """{"Pet":"Bean","Sculpted":true}""");
            Check(Roster.Current(store.Load()).Id == "moss", "Keep an existing Moss selection");
            Check(new Preferences() is { Size: 56, Softness: 55, Tempo: 80, Sound: true, Media: true, Anime: false }, "Startup defaults");
            File.WriteAllText(path, """{"Pet":"Finch","Coat":"Midnight","Sound":false}""");
            var migrated = store.Load();
            Check(migrated is { Pet: Species.Finch, Coat: Coat.Midnight, Sound: false, Media: true, Anime: false }
                && Roster.Name(migrated.Pet) == "Ayush" && Roster.Kind(migrated.Pet) == "Canary",
                "Canary and preserved audio preference");

            File.WriteAllText(path, """{"Pet":-1,"Coat":500,"Size":888,"Speed":-1,"Gap":500}""");
            Check(store.Load() == new Preferences { Size = 160, Speed = 40, Gap = 80 }, "Load validation");
            File.WriteAllText(path, "{");
            Check(store.Load() == first && File.ReadAllText(path) == "{", "Read-only recovery");
            Check(store.Save(safe) && store.Load() == safe, "Save after recovery");
            Check(File.ReadAllText(path + ".bak") == original, "Recovery retains good backup");

            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
                Check(!store.Save(first), "Locked primary rejects replacement");
            Check(store.Load() == safe, "Failed save leaves primary intact");
            File.Delete(path);
            Check(store.Load() == first, "Backup with missing primary");
            File.WriteAllText(path + ".bak", "null");
            Check(store.Load() == initial, "No valid copy");
            var blocked = new PreferenceStore(legacy);
            Check(blocked.Load() == initial && !blocked.Save(first), "Inaccessible directory");
            Check(File.ReadAllText(legacy) == "legacy", "Legacy settings untouched");
            Check(!Directory.EnumerateFiles(directory, "*.tmp").Any(), "No temporary files left");

            var custom = first with { CoatColor = " #0023AD ", EarColor = "#FfB13B", EyeColor = "#000000",
                EyeSize = 1.13f, EarSize = .75f };
            Check(store.Save(custom) && store.Load() == (custom with
                { Coat = Coat.Natural, CoatColor = "#0023ad", EarColor = "#ffb13b" }),
                "Custom colors and dimensions survive restart without a second coat tint");
            Check(store.Save(first with { CoatColor = "#xyz123", EyeColor = "#fff", EarColor = "teal",
                    EarSize = float.NaN, EyeSize = 4 }) && store.Load() == (first with { EyeSize = 1.25f }),
                "Invalid appearance values leave the selected palette and valid settings intact");

            var dressed = first with
            {
                Outfit = Outfit.Sweater, Mittens = true, Thread = ThreadColor.Honey,
                Decor = HomeDecor.Lanterns, WorkAlong = false, Reactions = false
            };
            Check(store.Save(dressed) && new PreferenceStore(directory).Load() == dressed,
                "Outfit, home and activity preferences survive restart");
            File.WriteAllText(path, """{"Pet":"Mouse","Outfit":"unknown","Thread":89,"Decor":"missing","Volume":33,"Mittens":true}""");
            Check(store.Load() == new Preferences { Pet = Species.Mouse, Volume = 33, Mittens = true },
                "A retired outfit must not discard the pet or other settings");

            var selected = first;
            var ids = new HashSet<string>();
            for (int i = 0; i < Roster.Companions.Count; i++)
            {
                var pet = Roster.Companions[i];
                selected = pet.Select(selected);
                Check(ids.Add(pet.Id) && Roster.ArtIndex(selected) == i, $"Unique renderer for {pet.Name}");
                Check(store.Save(selected) && store.Load() == selected, $"Remember {pet.Name}");
                Check(Roster.Companions.Count(c => c.Matches(selected)) == 1, $"Select only {pet.Name}");
                Check(Moss.Windows.Program.Preview(first, ["--pet", pet.Id]) == selected, $"Launch {pet.Name}");
            }
            Check(Moss.Windows.Program.Preview(first, ["--pet"]) == first
                && Moss.Windows.Program.Preview(first, ["--pet", "unknown"]) == first
                && Moss.Windows.Program.Preview(initial, ["--pet", "SOOT", "--anime"])
                    == (initial with { Pet = Species.BlackCat, Anime = true }), "Preview overrides");
            Check(Moss.Windows.Program.Preview(first, ["--sculpted"]) == first with { Sculpted = true } &&
                Moss.Windows.Program.Preview(first, []) == first, "Choose 3D for the preview without changing a saved style");
            Check(store.Load() == selected, "Preview leaves saved selection unchanged");
            var unknown = first with { Guest = true, Breed = "unknown" };
            Check(store.Save(unknown) && store.Load() == first, "Unknown guest recovers the base resident");
            File.WriteAllText(path, """{"Pet":"BlackCat","Guest":true}""");
            Check(Roster.Current(store.Load()).Id == "midnight", "Legacy Midnight selection");
        }
        finally
        {
            temp.Delete(recursive: true);
        }
    }

    private static void Check(bool valid, string operation)
    {
        if (!valid) throw new InvalidOperationException("Preference store failed: " + operation);
    }
}
