using System.Text.Json;
using System.Text.Json.Serialization;
using Moss.Core;

namespace Moss.Linux;

internal sealed record Settings(Preferences Pet, bool Desktop)
{
    internal static Settings Default { get; } = new(new Preferences
        { Pet = Species.Bean, Explore = false, Media = false, Size = 76 }, true);

    public Settings Validate()
    {
        static string? Color(string? value) =>
            value is { Length: 7 } && value[0] == '#' && value.Skip(1).All(char.IsAsciiHexDigit) ? value : null;
        static float Size(float x) => float.IsFinite(x) ? Math.Clamp(x, .75f, 1.25f) : 1;
        var p = Pet ?? Default.Pet;
        if (!Roster.Companions.Any(pet => pet.Matches(p))) p = Roster.Current(Default.Pet).Select(p);
        return new(p with
        {
            Coat = Enum.IsDefined(p.Coat) ? p.Coat : Coat.Natural,
            CoatColor = Color(p.CoatColor), EyeColor = Color(p.EyeColor), EarColor = Color(p.EarColor),
            EarSize = Size(p.EarSize), EyeSize = Size(p.EyeSize),
            Size = Math.Clamp(p.Size, 36, 160), Gap = Math.Clamp(p.Gap, 0, 80),
            Speed = Math.Clamp(p.Speed, 40, 200), Tempo = Math.Clamp(p.Tempo, 50, 150),
            Volume = Math.Clamp(p.Volume, 0, 100), Sculpted = false, Explore = false, Media = false
        }, Desktop);
    }
}

[JsonSerializable(typeof(Settings))]
internal sealed partial class SettingsJson : JsonSerializerContext;

internal sealed class SettingsStore(string path)
{
    internal string DirectoryPath => Path.GetDirectoryName(path)!;
    internal Action<Exception>? ReportError { get; set; }

    internal static SettingsStore Open()
    {
        var root = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
        if (string.IsNullOrEmpty(root) || !Path.IsPathFullyQualified(root))
            root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
        return new(Path.Combine(root, "moss", "settings.json"));
    }

    internal Settings Load()
    {
        try
        {
            if (!File.Exists(path)) return Settings.Default;
            using var source = File.OpenRead(path);
            if (source.Length > 65536) throw new InvalidDataException("Settings file too large.");
            using var document = JsonDocument.Parse(source);
            var saved = document.RootElement.Deserialize(SettingsJson.Default.Settings);
            if (saved == null) return Settings.Default;
            // Zero is a real saved cat. Only a missing species inherits the
            // Linux first-run pet, keeping the rest of a partial profile.
            if (saved.Pet != null && document.RootElement.TryGetProperty(nameof(Settings.Pet), out var pet) &&
                !pet.TryGetProperty(nameof(Preferences.Pet), out _))
                saved = saved with { Pet = Roster.Current(Settings.Default.Pet).Select(saved.Pet) };
            return saved.Validate();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            ReportError?.Invoke(error);
            Console.Error.WriteLine($"Moss could not read your settings. Using defaults. {error.Message}");
            return Settings.Default;
        }
    }

    // Replace a complete, private file in one rename. Never truncate the
    // existing settings or follow a link at the destination during writes.
    internal bool Save(Settings settings)
    {
        string? created = null;
        try
        {
            string directory = DirectoryPath;
            if (OperatingSystem.IsLinux()) Directory.CreateDirectory(directory, UnixFileMode.UserRead |
                UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            else Directory.CreateDirectory(directory);
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (OperatingSystem.IsLinux()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            string temporary = Path.Combine(directory, Path.GetRandomFileName());
            using (var target = new FileStream(temporary, options))
            {
                created = temporary;
                JsonSerializer.Serialize(target, settings.Validate(), SettingsJson.Default.Settings);
                target.Flush(true);
            }
            File.Move(temporary, path, overwrite: true);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            ReportError?.Invoke(error);
            if (created != null)
            {
                try { File.Delete(created); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
            Console.Error.WriteLine($"Moss could not save your settings. {error.Message}");
            return false;
        }
    }
}
