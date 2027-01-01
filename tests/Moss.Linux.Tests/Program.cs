using Moss.Core;
using Moss.Linux;

static void Check(bool result, string message)
{
    if (!result) throw new InvalidOperationException(message);
}

if (args is ["--support-local-checks"])
{
    await SupportChecks.Integration();
    return;
}
await SupportChecks.Run();

var folder = Directory.CreateTempSubdirectory("moss-profile-");
try
{
    string file = Path.Combine(folder.FullName, "profile", "settings.json");
    var store = new SettingsStore(file);
    Check(store.Load() == Settings.Default && !File.Exists(file), "Reading should not create a profile.");
    Check(Roster.Current(store.Load().Pet).Id == "moss", "A fresh profile should start with Moss.");
    var ids = Roster.Companions.Select(pet => pet.Id).ToArray();
    Check(ids.Length == 52 && ids.Skip(40).SequenceEqual(
        ["quire", "vesper", "nib", "tamar", "possum", "otter", "bao", "clippy", "dot", "merlin", "rocky", "f1"]),
        "Linux roster is missing a companion or visitor order changed.");
    var tiles = Roster.Groups.SelectMany(group => group).Select(pet => pet.Id).ToArray();
    Check(tiles.Length == ids.Length && tiles.Distinct().Count() == ids.Length && tiles.ToHashSet().SetEquals(ids),
        "The Studio picker must show every companion once.");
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
    int reported = 0;
    store.ReportError = _ => reported++;
    File.WriteAllText(file, "{broken");
    Check(store.Load() == Settings.Default && File.ReadAllText(file) == "{broken", "Reset an unreadable profile.");
    Check(reported == 1, "Expected one storage diagnostic for a corrupt profile.");
    File.WriteAllText(file, new string(' ', 66000));
    Check(store.Load() == Settings.Default, "Oversized settings were accepted.");
    File.WriteAllText(file, """{"Pet":null,"Desktop":false}""");
    Check(store.Load() == new Settings(Settings.Default.Pet, false), "Null pet recovery failed.");
    File.WriteAllText(file, """{"Pet":{"Volume":23},"Desktop":false}""");
    var partial = store.Load();
    Check(Roster.Current(partial.Pet).Id == "moss" && partial.Pet.Volume == 23 && !partial.Desktop,
        "Missing pet identity should use Moss and keep saved preferences.");
    File.WriteAllText(file, """{"Pet":{"Pet":0},"Desktop":false}""");
    Check(store.Load().Pet.Pet == Species.Cat, "An explicit first gallery choice was lost.");
    var dirty = new Preferences
    {
        Pet = (Species)300, Breed = "unknown", Coat = (Coat)42, Volume = 110, Size = -1, Speed = 999,
        EyeSize = float.NaN, EarSize = 5, CoatColor = "#FAiL00", EyeColor = "red", EarColor = "#000000"
    };
    var clean = new Settings(dirty, true).Validate().Pet;
    Check(Roster.Current(clean).Id == "moss" && clean.Coat == Coat.Natural && clean.Volume == 100 &&
        clean.Size == 36 && clean.Speed == 200 && clean.EyeSize == 1 && clean.EarSize == 1.25f &&
        clean.CoatColor == null && clean.EyeColor == null && clean.EarColor == "#000000", "Invalid settings survived.");
    Console.WriteLine("All companion voices, settings round trips and recovery checks passed.");
}
finally { folder.Delete(true); }

Check(Session.TickInterval(false, false) >= 200 && Session.TickInterval(false, true) == 16 &&
    Session.TickInterval(true, false) == 16 && Session.TickInterval(true, true) == 16,
    "Hidden Studio should slow down only when the desktop pet is off.");
static int Redraws(Act action, bool interacting = false, bool reduced = false)
{
    int count = 0, last = 0;
    for (int frame = 1; frame <= 60; frame++)
    {
        if (!StudioWindow.RedrawDue(action, interacting, reduced, (frame - last) * .016)) continue;
        last = frame;
        count++;
    }
    return count;
}
Check(Redraws(Act.Idle) == 30 && Redraws(Act.Sleep) == 10 && Redraws(Act.Wave) == 60 &&
    Redraws(Act.Sleep, interacting: true) == 60 && Redraws(Act.Wave, reduced: true) == 0,
    "Resting animation should save draws without slowing gestures or overriding reduced motion.");
Console.WriteLine("Studio visibility, idle drawing and reduced motion checks passed.");

Check(MeadowPaws.Strike(1) == Act.Left && MeadowPaws.Strike(2) == Act.Both && MeadowPaws.Strike(3) == Act.Right,
    "Studio mouse buttons mapped to the wrong paws.");
foreach (var pet in Roster.Companions)
{
    var p = pet.Select(Settings.Default.Pet);
    var paws = new MeadowPaws();
    paws.Tap(Act.Left, new(-5, 8));
    Check(paws.Sample(p, 0) is { Action: Act.Left, AimX: -5, AimY: 8 }, $"Tap lost its target for {pet.Name}.");
    paws.Step(p, .6f, 0, default);
    Check(paws.Action == null, $"Tap did not finish for {pet.Name}.");
    paws.Step(p, .1f, 3, new(100, 0));
    Check(!paws.Holding && paws.Action == null, "A quick tap started a hold.");
    paws.Step(p, .13f, 3, new(100, 0));
    var pose = paws.Sample(p, 0);
    float span = pet.Id == "inky" ? 40 : 23;
    Check(paws.Holding && pose is { Action: Act.Both, SupportPaw: 1 } && Math.Abs(pose.Value.AimX - span) < .001f,
        $"Wrong lead paw or reach for {pet.Name}.");
    for (int i = 0; i < 45; i++) paws.Step(p, .016f, 3, new(-9, 4));
    Check(paws.Sample(p, 0) is { SupportPaw: 0, AimX: < -8, AimY: > 3, Progress: > .54f and < .56f },
        $"Held reach restarted or failed to track the pointer for {pet.Name}.");
    paws.Release();
    paws.Step(p, .15f, 0, default);
    Check(paws.Sample(p, 0) is { Progress: > .55f }, $"No release for {pet.Name}.");
    paws.Step(p, .15f, 0, default);
    Check(!paws.Holding && paws.Action == null, $"Paws stayed raised for {pet.Name}.");
    paws.Step(p with { ReducedMotion = true }, .25f, 1, new(10, 0));
    Check(!paws.Holding && paws.Action == null, "Reduced motion started a moving hold.");
}
Console.WriteLine($"Meadow swipe and hold checks passed for {Roster.Companions.Count} companions.");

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
