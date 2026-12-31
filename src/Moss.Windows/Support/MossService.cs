using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Moss.Windows;

// Preview builds can only speak to a separately started, loopback development
// Worker. Do not infer a server from the website, update feed or owner address.
internal static class MossService
{
    private static readonly Uri? Origin = LocalOrigin(Environment.GetEnvironmentVariable("MOSS_SERVICE_URL"));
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
        if (Origin == null) throw new InvalidOperationException("Local Moss service is not configured.");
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
            using var json = JsonDocument.Parse(body);
            var root = json.RootElement;
            return root.ValueKind == JsonValueKind.Object &&
                root.TryGetProperty("accepted", out var value) && value.ValueKind == JsonValueKind.Number &&
                value.TryGetInt32(out int count) && count is 0 or 1;
        }
        catch (JsonException) { return false; }
    }
}
