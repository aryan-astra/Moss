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
        Converters = { new ResidentConverter(), new JsonStringEnumConverter<Coat>() }
    };

    // Keep size, volume and display choices even when a former resident
    // such as Peach is no longer in the roster.
    private sealed class ResidentConverter : JsonConverter<Species>
    {
        public override Species Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.String)
                return Enum.TryParse<Species>(reader.GetString(), true, out var pet) ? pet : Species.Cat;
            if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out int id))
                return (Species)id;
            throw new JsonException("Invalid companion");
        }

        public override void Write(Utf8JsonWriter writer, Species value, JsonSerializerOptions options)
            => writer.WriteStringValue(value.ToString());
    }

    private readonly string directory;
    private readonly string path;

    public PreferenceStore(string? directory = null)
    {
        this.directory = directory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Moss");
        path = Path.Combine(this.directory, "companion.json");
    }

    public Preferences Load() => Read(path) ?? Read(path + ".bak")
        ?? new Preferences { Pet = Species.BlackCat, Guest = true };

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

    private static string? Color(string? value)
    {
        string? hex = value?.Trim();
        return hex is { Length: 7 } && hex[0] == '#' && hex.Skip(1).All(char.IsAsciiHexDigit)
            ? hex.ToLowerInvariant() : null;
    }

    private static float Scale(float size) => float.IsFinite(size) ? Math.Clamp(size, .75f, 1.25f) : 1f;

    private static Preferences Normalize(Preferences value)
    {
        var custom = Color(value.CoatColor);
        return Roster.Current(value).Select(value) with
        {
            Coat = custom == null && Enum.IsDefined(value.Coat) ? value.Coat : Coat.Natural,
            CoatColor = custom, EyeColor = Color(value.EyeColor), EarColor = Color(value.EarColor),
            EyeSize = Scale(value.EyeSize), EarSize = Scale(value.EarSize),
            Size = Math.Clamp(value.Size, 36, 160),
            Tempo = Math.Clamp(value.Tempo, 50, 150),
            Volume = Math.Clamp(value.Volume, 0, 100),
            Speed = Math.Clamp(value.Speed, 40, 200),
            Gap = Math.Clamp(value.Gap, 0, 80)
        };
    }
}
