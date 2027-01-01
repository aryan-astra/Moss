using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Moss.Support;

// Only a build with reporting disabled can opt into a loopback development Worker.
internal static class MossService
{
#if WINDOWS
    internal const string Platform = "windows";
#else
    internal const string Platform = "linux";
#endif
    internal static readonly string Version = typeof(MossService).Assembly.GetName().Version!.ToString(3);
    private static readonly Uri? Origin = ReadOrigin();
    private static readonly Lazy<HttpClient> Client = new(() => new HttpClient(new SocketsHttpHandler
    {
        UseCookies = false,
        UseProxy = false,
        ActivityHeadersPropagator = null,
        AllowAutoRedirect = false,
        ConnectTimeout = TimeSpan.FromSeconds(3),
        MaxConnectionsPerServer = 3,
        PooledConnectionIdleTimeout = TimeSpan.FromSeconds(30)
    }) { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 16 * 1024 });

    internal static bool Available => Origin != null;
    internal static bool IsPreview => Origin?.Scheme == Uri.UriSchemeHttp;
    internal static string Destination => Origin?.GetLeftPart(UriPartial.Authority) ?? "";

    private static Uri? ReadOrigin()
    {
        using var stream = typeof(MossService).Assembly.GetManifestResourceStream("Moss.service-origin.txt");
        if (stream == null || stream.Length > 263) return null;
        using var reader = new StreamReader(stream);
        return ResolveOrigin(reader.ReadToEnd(), Environment.GetEnvironmentVariable("MOSS_SERVICE_URL"));
    }

    internal static Uri? ResolveOrigin(string config, string? preview)
    {
        if (config.EndsWith('\n')) config = config[..^1];
        if (config.EndsWith('\r')) config = config[..^1];
        if (config == "disabled") return LocalOrigin(preview);
        const string scheme = "https://";
        if (!config.StartsWith(scheme, StringComparison.Ordinal)) return null;
        var host = config[scheme.Length..];
        if (host.Length > 253 || host.EndsWith(".localhost", StringComparison.Ordinal)) return null;
        var labels = host.Split('.');
        if (labels.Length < 2 || !labels[^1].Any(char.IsAsciiLetterLower) ||
            labels.Any(label => label.Length is 0 or > 63 || label[0] == '-' || label[^1] == '-' ||
                !label.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-'))) return null;
        return Uri.TryCreate(config, UriKind.Absolute, out var uri) && uri.HostNameType == UriHostNameType.Dns &&
            uri.Host == host ? uri : null;
    }

    internal static Uri? LocalOrigin(string? setting)
    {
        if (setting == null || !Uri.TryCreate(setting, UriKind.Absolute, out var uri) ||
            uri.Scheme != "http" || uri.Host != "127.0.0.1" || uri.Port < 1024) return null;
        string expected = $"http://127.0.0.1:{uri.Port}";
        return setting == expected || setting == expected + "/" ? uri : null;
    }

    internal static async Task<HttpResponseMessage> PostAsync(string route, byte[] payload,
        CancellationToken cancellationToken)
    {
        if (Origin == null) throw new InvalidOperationException("Moss service is not configured.");
        if (route is not ("/v1/contact" or "/v1/insights"))
            throw new ArgumentOutOfRangeException(nameof(route));

        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(Origin, route))
        {
            Content = new ByteArrayContent(payload)
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return await Client.Value.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }

    internal static async Task<bool> ReportAsync(byte[] payload, CancellationToken token)
    {
        if (!Available) return false;
        try
        {
            using var response = await PostAsync("/v1/insights", payload, token).ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.OK ||
                response.Content.Headers.ContentType?.MediaType != "application/json") return false;
            return Accepted(await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false));
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException)
        {
            return false;
        }
    }

    internal static bool Accepted(ReadOnlyMemory<byte> body)
    {
        try
        {
            using var json = JsonDocument.Parse(body, new() { AllowDuplicateProperties = false });
            var root = json.RootElement;
            return root.ValueKind == JsonValueKind.Object &&
                root.TryGetProperty("accepted", out var value) && value.ValueKind == JsonValueKind.Number &&
                value.TryGetInt32(out int count) && count is 0 or 1;
        }
        catch (JsonException) { return false; }
    }
}
