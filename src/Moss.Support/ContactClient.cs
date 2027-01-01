using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Moss.Support;

#if WINDOWS
internal sealed record ContactTechnical(string Version, int WindowsBuild, string Mode)
{
    internal static ContactTechnical Current(bool sculpted) =>
        new(MossService.Version, Environment.OSVersion.Version.Build, sculpted ? "3d" : "2d");
    internal bool ValidOs => WindowsBuild is >= 10000 and <= 99999;
    internal string Description => $"Windows build {WindowsBuild}";
}
#else
internal sealed record ContactTechnical(string Version, int OsMajor, string Mode)
{
    public string Platform => MossService.Platform;
    internal static ContactTechnical Current(bool sculpted) =>
        new(MossService.Version, Environment.OSVersion.Version.Major, sculpted ? "3d" : "2d");
    internal bool ValidOs => OsMajor is >= 1 and <= 999;
    internal string Description => $"Linux kernel {OsMajor}";
}
#endif

// Only the Windows decoder can construct a sanitized attachment.
internal sealed partial class ContactScreenshot
{
    internal string Mime { get; }
    internal byte[] Data { get; }
    private ContactScreenshot(string mime, byte[] data) => (Mime, Data) = (mime, data);
}

internal sealed record ContactDraft(string Kind, string Subject, string Message,
    string? Name = null, string? Email = null, ContactTechnical? Technical = null,
    ContactScreenshot? Screenshot = null)
{
    internal ContactDraft Trimmed() => this with
    {
        Subject = Subject.Trim(), Message = Message.Trim(),
        Name = string.IsNullOrWhiteSpace(Name) ? null : Name.Trim(),
        Email = string.IsNullOrWhiteSpace(Email) ? null : Email.Trim()
    };
}

internal sealed record ContactResult(bool Saved, string Id, string Message, bool Duplicate = false);

// One client per open form. Retain only the retry ID and a digest of the last
// unconfirmed request, never the old message or a removed screenshot.
internal sealed class ContactClient(
    Func<string, byte[], CancellationToken, Task<HttpResponseMessage>>? send = null,
    bool offline = false)
{
    internal const string Address = "aryan.connectit@gmail.com";
    internal static bool Available => MossService.Available;
    internal bool CanSend => !offline && (send != null || Available);

    internal bool IsPreview => send != null || MossService.IsPreview;

    private byte[]? pending;
    private string id = "";
    private int sending;

    internal static string? Validate(ContactDraft draft)
    {
        if (draft.Kind is not ("bug" or "idea" or "question" or "praise" or "other"))
            return "Choose a topic.";
        if (!ValidText(draft.Subject) || draft.Subject.Trim().Length is < 1 or > 120)
            return "Write a one-line subject of up to 120 characters.";
        if (!ValidText(draft.Message, multiline: true) || draft.Message.Trim().Length is < 1 or > 4000)
            return "Write a message of up to 4,000 characters.";
        if (draft.Name is { } name && (!ValidText(name) || name.Trim().Length > 80))
            return "Use one line and up to 80 characters for your name.";
        if (draft.Email is { } email && (!ValidText(email) || !ValidEmail(email.Trim())))
            return "Enter one email address or leave it blank.";
        if (draft.Technical is { } info && (info.Mode is not ("2d" or "3d") ||
            !info.ValidOs || info.Version.Length > 32 ||
            !Regex.IsMatch(info.Version, @"\A(0|[1-9][0-9]*)(\.(0|[1-9][0-9]*)){2}\z")))
            return "Uncheck technical details to continue.";
        return null;
    }

    private static bool ValidText(string text, bool multiline = false)
    {
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (multiline && c is '\t' or '\r' or '\n') continue;
            if (char.IsControl(c) || !multiline && c is '\u2028' or '\u2029') return false;
            if (!char.IsSurrogate(c)) continue;
            if (!char.IsSurrogatePair(text, i)) return false;
            i++;
        }
        return true;
    }

    private static bool ValidEmail(string email)
    {
        if (email.Length == 0) return true;
        if (email.Length > 254 || email.Split('@') is not [var local, var domain] ||
            local.Length is < 1 or > 64 || local[0] == '.' || local[^1] == '.' || local.Contains("..") ||
            !local.All(c => char.IsAsciiLetterOrDigit(c) || "!#$%&'*+/=?^_`{|}~.-".Contains(c))) return false;
        var labels = domain.Split('.');
        return labels.Length > 1 && labels[^1].Any(char.IsAsciiLetter) &&
            labels.All(s => s.Length is > 0 and <= 63 && s[0] != '-' && s[^1] != '-' &&
                s.All(c => c == '-' || char.IsAsciiLetterOrDigit(c)));
    }

    internal async Task<ContactResult> SendAsync(ContactDraft draft, CancellationToken cancellationToken)
    {
        static ContactResult Failed(string reason) => new(false, "", reason);
        if (Validate(draft) is { } error) return Failed(error);
        if (!CanSend) return Failed("Open an email draft and send it in your email app.");
        if (Interlocked.Exchange(ref sending, 1) != 0) return Failed("Already sending.");
        const string unknown = "Moss couldn’t confirm receipt. You can retry this message.";
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            byte[] payload = Request(draft.Trimmed());
            using var response = await (send ?? MossService.PostAsync)("/v1/contact", payload, cancellationToken)
                .ConfigureAwait(false);
            if (response.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.Created))
                return Failed(response.StatusCode switch
                {
                    HttpStatusCode.BadRequest => "Check your message and contact details.",
                    HttpStatusCode.Conflict => "This reference is in use. Check your message before editing it.",
                    HttpStatusCode.RequestEntityTooLarge => draft.Screenshot == null
                        ? "Shorten the message and try again." : "Remove the screenshot or choose a smaller one.",
                    HttpStatusCode.TooManyRequests => "Please wait a few minutes before trying again.",
                    _ => unknown
                });

            if (!string.Equals(response.Content.Headers.ContentType?.MediaType, "application/json",
                StringComparison.OrdinalIgnoreCase)) return Failed(unknown);
            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            using var receipt = JsonDocument.Parse(bytes, new() { AllowDuplicateProperties = false });
            var root = receipt.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("saved", out var saved) || saved.ValueKind != JsonValueKind.True ||
                !root.TryGetProperty("id", out var key) || key.ValueKind != JsonValueKind.String ||
                !key.ValueEquals(id) ||
                !root.TryGetProperty("duplicate", out var duplicate) ||
                duplicate.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) return Failed(unknown);
            pending = null;
            return new(true, id, IsPreview ? "Saved on this PC. Email delivery is off." : "Message received.",
                duplicate.GetBoolean());
        }
        catch (Exception e) when (e is HttpRequestException or IOException or OperationCanceledException
            or TimeoutException or JsonException or InvalidDataException)
        {
            return Failed(unknown);
        }
        finally { Volatile.Write(ref sending, 0); }
    }

    private byte[] Request(ContactDraft draft)
    {
        byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(new ContactRequest(
            id, draft.Kind, draft.Subject, draft.Message, draft.Name, draft.Email, draft.Technical,
            draft.Screenshot is { } image ? new(image.Mime, image.Data) : null), SupportJson.Default.ContactRequest);

        if (pending != null)
        {
            var retry = Encode();
            if (pending.AsSpan().SequenceEqual(SHA256.HashData(retry))) return retry;
        }
        id = Guid.NewGuid().ToString("D");
        var payload = Encode();
        pending = SHA256.HashData(payload);
        return payload;
    }

    private static string Subject(ContactDraft draft) => $"[Moss {draft.Kind}] {draft.Subject}";

    private static string Body(ContactDraft draft)
    {
        string body = draft.Message.ReplaceLineEndings("\r\n");
        if (draft.Name != null) body += $"\r\n\r\nFrom: {draft.Name}";
        if (draft.Email != null) body += $"\r\nReply to: {draft.Email}";
        if (draft.Technical is { } info)
            body += $"\r\n\r\nMoss {info.Version}, {info.Description}, {info.Mode}";
        return body;
    }

    internal static string EmailText(ContactDraft draft)
    {
        draft = draft.Trimmed();
        return Subject(draft) + "\r\n\r\n" + Body(draft);
    }

    internal static string? EmailUri(ContactDraft draft)
    {
        if (Validate(draft) != null) return null;
        draft = draft.Trimmed();
        string uri = $"mailto:{Address}?subject={Uri.EscapeDataString(Subject(draft))}" +
            $"&body={Uri.EscapeDataString(Body(draft))}";
        return uri.Length <= 2000 ? uri : null; // Offer copy instead of a truncated message.
    }

    // Shell launch cannot confirm that a draft opened or that anyone sent it.
    internal static bool OpenEmail(ContactDraft draft)
    {
        if (EmailUri(draft) is not { } uri) return false;
        try
        {
            Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true })?.Dispose();
            return true;
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException) { return false; }
    }
}
