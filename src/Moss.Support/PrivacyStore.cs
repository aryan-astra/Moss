using System.Text.Json;
using System.Text.Json.Serialization;

namespace Moss.Support;

internal readonly record struct PrivacyChoices(
    [property: JsonRequired] bool Usage,
    [property: JsonRequired] bool Diagnostics,
    [property: JsonRequired] bool Performance);

internal readonly record struct SavedPrivacy(
    [property: JsonRequired] string Destination,
    [property: JsonRequired] PrivacyChoices Choices);

// Only a new file is written. Replace atomically so a failed save leaves the
// previous data intact, without following a link at the destination.
internal static class SupportFiles
{
    public static bool Save(string path, Action<Stream> write, bool flushToDisk = false)
    {
        string directory = Path.GetDirectoryName(path)!;
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        bool created = false;
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
            if (OperatingSystem.IsLinux())
            {
                const UnixFileMode user = UnixFileMode.UserRead | UnixFileMode.UserWrite;
                Directory.CreateDirectory(directory, user | UnixFileMode.UserExecute);
                options.UnixCreateMode = user;
            }
            else Directory.CreateDirectory(directory);
            using (var stream = new FileStream(temp, options))
            {
                created = true;
                write(stream);
                if (flushToDisk) stream.Flush(flushToDisk: true);
            }
            File.Move(temp, path, overwrite: true);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            if (created)
            {
                try { File.Delete(temp); }
                catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) { }
            }
            return false;
        }
    }
}

// Never recover an opt-in from a previous destination, legacy preview or backup.
internal sealed class PrivacyStore
{
    internal static string DefaultDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Moss");

    private readonly string destination;
    private readonly string path;

    public PrivacyStore(string? directory = null) : this(directory ?? DefaultDirectory, MossService.Destination) { }

    internal PrivacyStore(string directory, string destination)
    {
        this.destination = destination;
        path = Path.Combine(directory, "privacy.json");
    }

    public PrivacyChoices Load()
    {
        try
        {
            using var stream = File.OpenRead(path);
            if (stream.Length > 1024) return default;
            var saved = JsonSerializer.Deserialize(stream, SupportJson.Default.SavedPrivacy);
            return saved.Destination == destination ? saved.Choices : default;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return default;
        }
    }

    public bool Save(PrivacyChoices choices) => SupportFiles.Save(path,
        stream => JsonSerializer.Serialize(stream, new SavedPrivacy(destination, choices),
            SupportJson.Default.SavedPrivacy), flushToDisk: true);
}

internal sealed class PrivacySettings(PrivacyStore store, PrivacyChoices initial, bool available,
    Action<PrivacyChoices> changed)
{
    public PrivacyChoices Current { get; private set; } = initial;
    public bool Available => available;
    public bool SaveFailed { get; private set; }

    public void Apply(PrivacyChoices next)
    {
        // Stop withdrawn reports before disk I/O. Only start new reports after a durable opt-in.
        var retained = new PrivacyChoices(Current.Usage && next.Usage, Current.Diagnostics && next.Diagnostics,
            Current.Performance && next.Performance);
        if (!available) next = retained;
        if (next == Current && !SaveFailed) return;
        Update(retained);
        SaveFailed = !store.Save(next);
        if (!SaveFailed) Update(next);
    }

    private void Update(PrivacyChoices value)
    {
        if (Current == value) return;
        Current = value;
        changed(value);
    }
}
