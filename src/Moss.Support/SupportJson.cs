using System.Text.Json.Serialization;

namespace Moss.Support;

// Explicit payloads keep the wire format independent of UI state and usable
// in trimmed builds where reflection-based serialization is disabled.
internal sealed record ContactRequest(string Id, string Kind, string Subject, string Message,
    string? Name, string? Email, ContactTechnical? Technical, ContactImage? Screenshot)
{
#if !WINDOWS
    public string Platform => MossService.Platform;
#endif
}

internal sealed record ContactImage(string Mime, byte[] Base64);

internal sealed record InsightRequest(string Id, string Category, Dictionary<string, int> Counts,
    string? Installation, string? Feature, string? Code, string? Fingerprint)
{
    public int Schema => 1;
    public string Platform => MossService.Platform;
    public string Version => MossService.Version;
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, AllowDuplicateProperties = false,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(ContactRequest))]
[JsonSerializable(typeof(InsightRequest))]
[JsonSerializable(typeof(SavedPrivacy))]
internal sealed partial class SupportJson : JsonSerializerContext;
