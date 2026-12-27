using Moss.Core;
using Moss.Linux;

static void Check(bool result, string message)
{
    if (!result) throw new InvalidOperationException(message);
}

var folder = Directory.CreateTempSubdirectory("moss-profile-");
try
{
    string file = Path.Combine(folder.FullName, "profile", "settings.json");
    var store = new SettingsStore(file);
    Check(store.Load() == Settings.Default && !File.Exists(file), "Reading should not create a profile.");
    foreach (var pet in Roster.Companions)
    {
        var p = pet.Select(Settings.Default.Pet) with { Anime = true, EarColor = "#70C09f", Sound = false };
        var profile = new Settings(p, false);
        Check(store.Save(profile) && store.Load() == profile, $"Lost settings for {pet.Name}");
        var voice = SoundDesign.Render(new SoundEvent(p.Pet, Act.Speak, p.Breed), 87);
        Check(voice.Length > 100 && voice.All(float.IsFinite) && voice.Any(x => x != 0), $"Silent {pet.Name}");
    }
    if (OperatingSystem.IsLinux())
    {
        Check(File.GetUnixFileMode(file) == (UnixFileMode.UserRead | UnixFileMode.UserWrite), "Settings not private.");
        string existing = Path.Combine(folder.FullName, "existing");
        File.Move(file, existing);
        var contents = File.ReadAllText(existing);
        File.CreateSymbolicLink(file, existing);
        Check(store.Save(Settings.Default) && File.ReadAllText(existing) == contents, "Followed a file link.");
    }
    File.WriteAllText(file, "{broken");
    Check(store.Load() == Settings.Default && File.ReadAllText(file) == "{broken", "Reset an unreadable profile.");
    File.WriteAllText(file, new string(' ', 66000));
    Check(store.Load() == Settings.Default, "Oversized settings were accepted.");
    File.WriteAllText(file, """{"Pet":null,"Desktop":false}""");
    Check(store.Load() == new Settings(Settings.Default.Pet, false), "Null pet recovery failed.");
    var dirty = new Preferences
    {
        Pet = (Species)300, Breed = "unknown", Coat = (Coat)42, Volume = 110, Size = -1, Speed = 999,
        EyeSize = float.NaN, EarSize = 5, CoatColor = "#FAiL00", EyeColor = "red", EarColor = "#000000"
    };
    var clean = new Settings(dirty, true).Validate().Pet;
    Check(Roster.Current(clean).Id == "midnight" && clean.Coat == Coat.Natural && clean.Volume == 100 &&
        clean.Size == 36 && clean.Speed == 200 && clean.EyeSize == 1 && clean.EarSize == 1.25f &&
        clean.CoatColor == null && clean.EyeColor == null && clean.EarColor == "#000000", "Invalid settings survived.");
    Console.WriteLine("All companion voices, settings round trips and recovery checks passed.");
}
finally { folder.Delete(true); }

if (args is ["--audio"])
{
    Check(OperatingSystem.IsLinux() && Environment.GetEnvironmentVariable("SDL_AUDIODRIVER") == "dummy",
        "Use the SDL dummy driver on Linux.");
    using var sink = new SdlOutput();
    sink.Suspend();
    var block = new short[IEffectOutput.Frames];
    for (int i = 0; i < IEffectOutput.Capacity; i++) sink.Submit(block, false);
    Check(sink.Pending == IEffectOutput.Capacity, "Unexpected SDL queue depth.");
    sink.Resume();
    Check(SpinWait.SpinUntil(() => sink.Pending == 0, 3000), "SDL device did not consume queued samples.");
    Console.WriteLine("SDL queue, pause, resume and drain checks passed.");
}
