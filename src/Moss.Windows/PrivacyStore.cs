using System.Text.Json;
using System.Text.Json.Serialization;

namespace Moss.Windows;

internal readonly record struct PrivacyChoices(
    [property: JsonRequired] bool Usage,
    [property: JsonRequired] bool Diagnostics,
    [property: JsonRequired] bool Performance);

// Never recover a previous opt-in from companion.json or a backup.
internal sealed class PrivacyStore
{
    private static readonly JsonSerializerOptions Json = new()
    {
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    private readonly string directory;
    private readonly string path;

    public PrivacyStore(string? directory = null)
    {
        this.directory = directory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Moss");
        path = Path.Combine(this.directory, "privacy.json");
    }

    public PrivacyChoices Load()
    {
        try
        {
            using var stream = File.OpenRead(path);
            return stream.Length <= 1024 ? JsonSerializer.Deserialize<PrivacyChoices>(stream, Json) : default;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return default;
        }
    }

    public bool Save(PrivacyChoices choices)
    {
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(directory);
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, choices, Json);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temp, path, overwrite: true);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            try { File.Delete(temp); }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) { }
            return false;
        }
    }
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
