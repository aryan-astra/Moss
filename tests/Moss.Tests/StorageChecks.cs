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
            Check(store.Load() == new Preferences() && !Directory.Exists(directory), "Read-only first launch");

            var first = new Preferences
            {
                Pet = Species.Axolotl,
                Coat = Coat.Mist,
                Size = 160,
                Speed = 40,
                Gap = 80,
                Outline = false,
                Effects = false,
                ReducedMotion = true,
                Sound = true,
                HideFullscreen = false,
                FadeTyping = false
            };
            Check(store.Save(first) && new PreferenceStore(directory).Load() == first, "Round trip");
            string original = File.ReadAllText(path);
            File.WriteAllText(legacy, "legacy");

            var invalid = first with { Pet = (Species)100, Coat = (Coat)(-1), Size = 0, Speed = 999, Gap = -1 };
            var safe = first with { Pet = Species.Cat, Coat = Coat.Natural, Size = 48, Speed = 200, Gap = 0 };
            Check(store.Save(invalid) && store.Load() == safe, "Save validation");
            Check(File.ReadAllText(path + ".bak") == original, "Backup contains previous version");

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
            Check(store.Load() == new Preferences(), "No valid copy");
            var blocked = new PreferenceStore(legacy);
            Check(blocked.Load() == new Preferences() && !blocked.Save(first), "Inaccessible directory");
            Check(File.ReadAllText(legacy) == "legacy", "Legacy settings untouched");
            Check(!Directory.EnumerateFiles(directory, "*.tmp").Any(), "No temporary files left");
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
