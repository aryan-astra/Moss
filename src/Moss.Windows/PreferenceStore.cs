using System.Text.Json;
using System.Text.Json.Serialization;
using Moss.Core;

namespace Moss.Windows;

internal sealed class PreferenceStore
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter<Species>(), new JsonStringEnumConverter<Coat>() }
    };

    private readonly string directory;
    private readonly string path;

    public PreferenceStore(string? directory = null)
    {
        this.directory = directory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Moss");
        path = Path.Combine(this.directory, "companion.json");
    }

    public Preferences Load() => Read(path) ?? Read(path + ".bak") ?? new Preferences();

    public bool Save(Preferences value)
    {
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(directory);
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, Normalize(value), Json);
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(path))
            {
                // A damaged primary must never displace a working backup.
                File.Replace(temp, path, Read(path) is null ? null : path + ".bak");
            }
            else
            {
                File.Move(temp, path);
            }
            return true;
        }
        catch (Exception error) when (IsStorageError(error))
        {
            try { File.Delete(temp); }
            catch (Exception cleanup) when (IsStorageError(cleanup)) { }
            return false;
        }
    }

    private static Preferences? Read(string file)
    {
        try
        {
            using var stream = File.OpenRead(file);
            if (stream.Length > 64 * 1024) return null;
            var value = JsonSerializer.Deserialize<Preferences>(stream, Json);
            return value is null ? null : Normalize(value);
        }
        catch (Exception error) when (IsStorageError(error))
        {
            return null;
        }
    }

    private static bool IsStorageError(Exception error) =>
        error is IOException or UnauthorizedAccessException or JsonException or ArgumentException or NotSupportedException;

    private static Preferences Normalize(Preferences value) => value with
    {
        Pet = Enum.IsDefined(value.Pet) ? value.Pet : Species.Cat,
        Coat = Enum.IsDefined(value.Coat) ? value.Coat : Coat.Natural,
        Size = Math.Clamp(value.Size, 48, 160),
        Speed = Math.Clamp(value.Speed, 40, 200),
        Gap = Math.Clamp(value.Gap, 0, 80)
    };
}
