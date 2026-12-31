using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Moss.Core;

namespace Moss.Windows;

internal sealed class PreferenceStore
{
    private const Species FirstPet = Species.Mouse;
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        // Older profiles can contain settings without a pet. Seed just that
        // field so an explicit choice (including Cat) always takes precedence.
        TypeInfoResolver = new DefaultJsonTypeInfoResolver().WithAddedModifier(static info =>
        {
            if (info.Type == typeof(Preferences))
                info.CreateObject = static () => new Preferences { Pet = FirstPet };
        }),
        Converters =
        {
            new Choice<Species>(), new Choice<Coat>(), new Choice<Outfit>(),
            new Choice<ThreadColor>(), new Choice<HomeDecor>(), new LookMap()
        }
    };

    // A retired option should only reset its own field. Old numeric choices
    // and named presets from newer versions can coexist in one profile.
    private sealed class Choice<T> : JsonConverter<T> where T : struct, Enum
    {
        public override T Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            var value = reader.TokenType switch
            {
                JsonTokenType.String => Enum.TryParse<T>(reader.GetString(), true, out var parsed) ? parsed : default,
                JsonTokenType.Number => reader.TryGetInt32(out int id) ? (T)Enum.ToObject(typeof(T), id) : default,
                _ => throw new JsonException("Invalid preset")
            };
            return Enum.IsDefined(value) ? value : default;
        }

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
            => writer.WriteStringValue(value.ToString());
    }

    // A damaged optional look must not discard the rest of a valid profile.
    // Accept only exact roster IDs and serialize at most one entry per pet.
    private sealed class LookMap : JsonConverter<ImmutableDictionary<string, SavedAppearance>>
    {
        private static readonly HashSet<string> Ids =
            Roster.Companions.Select(pet => pet.Id).ToHashSet(StringComparer.Ordinal);

        public override ImmutableDictionary<string, SavedAppearance>? Read(
            ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            using var entries = JsonDocument.ParseValue(ref reader);
            if (entries.RootElement.ValueKind != JsonValueKind.Object) return null;
            var looks = ImmutableDictionary.CreateBuilder<string, SavedAppearance>();
            foreach (var entry in entries.RootElement.EnumerateObject())
            {
                if (!Ids.Contains(entry.Name) || entry.Value.ValueKind != JsonValueKind.Object) continue;
                try
                {
                    if (entry.Value.Deserialize<SavedAppearance>(options) is { } look)
                        looks[entry.Name] = Normalize(look);
                }
                catch (JsonException) { /* Leave just this companion on the shared look. */ }
            }
            return looks.Count == 0 ? null : looks.ToImmutable();
        }

        public override void Write(Utf8JsonWriter writer, ImmutableDictionary<string, SavedAppearance> value,
            JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            foreach (string id in Ids)
            {
                if (!value.TryGetValue(id, out var look) || look == null) continue;
                writer.WritePropertyName(id);
                JsonSerializer.Serialize(writer, Normalize(look), options);
            }
            writer.WriteEndObject();
        }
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
        ?? new Preferences { Pet = FirstPet, Sculpted = true };

    public bool Save(Preferences value, Action<Exception>? report = null)
    {
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(directory);
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, Normalize(PersonalLooks.ForStorage(value)), Json);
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
            report?.Invoke(error);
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
            return value is null ? null : PersonalLooks.Resolve(Normalize(value));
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

    private static SavedAppearance Normalize(SavedAppearance value)
    {
        var custom = Color(value.CoatColor);
        return value with
        {
            Coat = custom == null && Enum.IsDefined(value.Coat) ? value.Coat : Coat.Natural,
            Outfit = Enum.IsDefined(value.Outfit) ? value.Outfit : Outfit.None,
            Thread = Enum.IsDefined(value.Thread) ? value.Thread : ThreadColor.Pine,
            Decor = Enum.IsDefined(value.Decor) ? value.Decor : HomeDecor.Natural,
            CoatColor = custom, EyeColor = Color(value.EyeColor), EarColor = Color(value.EarColor),
            EyeSize = Scale(value.EyeSize), EarSize = Scale(value.EarSize)
        };
    }

    private static Preferences Normalize(Preferences value)
    {
        var look = Normalize(PersonalLooks.Capture(value));
        return PersonalLooks.Apply(Roster.Current(value).Select(value), look) with
        {
            Softness = Math.Clamp(value.Softness, 0, 100),
            Size = Math.Clamp(value.Size, 36, 160),
            Tempo = Math.Clamp(value.Tempo, 50, 150),
            Volume = Math.Clamp(value.Volume, 0, 100),
            NightBulbPosition = float.IsFinite(value.NightBulbPosition)
                ? Math.Clamp(value.NightBulbPosition, 0, 1) : 0,
            Speed = Math.Clamp(value.Speed, 40, 200),
            Gap = Math.Clamp(value.Gap, 0, 80)
        };
    }
}
