using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Moss.Core;

namespace Moss.Support.Insights;

internal enum ErrorFeature { App, Renderer, Update, Storage, Lamp, Pocket, Audio, Studio }
internal enum ErrorCode { Argument, State, Io, Access, Timeout, Memory, Interop, Unexpected }

internal readonly record struct ErrorSignature(ErrorFeature Feature, ErrorCode Code, string Fingerprint)
{
    public static ErrorSignature From(Exception error, ErrorFeature feature)
    {
        var code = error switch
        {
            ArgumentException => ErrorCode.Argument,
            InvalidOperationException => ErrorCode.State,
            IOException => ErrorCode.Io,
            UnauthorizedAccessException => ErrorCode.Access,
            TimeoutException => ErrorCode.Timeout,
            OutOfMemoryException => ErrorCode.Memory,
            ExternalException => ErrorCode.Interop,
            _ => ErrorCode.Unexpected
        };

        // Only code locations in the two Moss binaries. Never read the exception
        // text, Data, file information, type names or frames from other modules.
        Span<int> locations = stackalloc int[2 + 8 * 3];
        locations[0] = (int)feature;
        locations[1] = (int)code;
        int length = 2;
        var trace = new StackTrace(error, false);
        for (int i = 0; i < Math.Min(trace.FrameCount, 64) && length < locations.Length; ++i)
        {
            if (trace.GetFrame(i) is not { } frame || Location(frame) is not { } location) continue;
            locations[length++] = location.Module;
            locations[length++] = location.Token;
            locations[length++] = frame.GetILOffset();
        }
        byte[] hash = SHA256.HashData(MemoryMarshal.AsBytes(locations[..length]));
        return new(feature, code, Convert.ToHexStringLower(hash.AsSpan(0, 8)));
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026",
        Justification = "Stack metadata is optional. Missing frames are skipped and only feature and code are required.")]
    private static (int Module, int Token)? Location(StackFrame frame)
    {
        try
        {
            if (frame.GetMethod() is not { } method) return null;
            var assembly = method.Module.Assembly;
            if (assembly == typeof(InsightsClient).Assembly) return (1, method.MetadataToken);
            if (assembly == typeof(Roster).Assembly) return (2, method.MetadataToken);
        }
        catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException or MemberAccessException) { }
        return null;
    }
}

// No disk queue. Only usage has an ID. A terminating process can leave one
// scrubbed crash signature for the next diagnostics-enabled launch.
internal sealed class InsightsFiles(string directory, string destination)
{
    // Keep a bounded pair of files even when the preview port changes frequently.
    private readonly string scope = destination + "|";
    private readonly string identity = Path.Combine(directory, "usage-id");
    private readonly string crash = Path.Combine(directory, "crash");
    private string? cached;
    private bool checkedCrash;

    public string Installation(DateOnly day)
    {
        string month = day.ToString("yyyyMM", CultureInfo.InvariantCulture);
        cached ??= Read(identity);
        if (cached is not { Length: 38 } || !cached.StartsWith(month, StringComparison.Ordinal) ||
            !Hex(cached[6..]))
        {
            cached = month + Guid.NewGuid().ToString("N");
            Save(identity, cached);
        }
        return cached[6..];
    }

    public void ForgetUsage()
    {
        cached = ""; // Never reload a revoked ID, even if deletion failed.
        Delete(identity);
    }

    public void ForgetCrash()
    {
        checkedCrash = true;
        Delete(crash);
    }

    public void SaveCrash(DateOnly day, ErrorSignature signature) =>
        Save(crash, FormattableString.Invariant(
            $"{day.DayNumber}|{InsightsClient.Version}|{(int)signature.Code}|{signature.Fingerprint}"));

    public ErrorSignature? TakeCrash(DateOnly day)
    {
        if (checkedCrash) return null;
        string? saved = Read(crash);
        ForgetCrash();
        if (saved?.Split('|') is [var date, var version, var code, { Length: 16 } hash] &&
            version == InsightsClient.Version && Hex(hash) &&
            int.TryParse(date, NumberStyles.None, CultureInfo.InvariantCulture, out int stamp) &&
            day.DayNumber - stamp is >= 0 and <= 7 &&
            int.TryParse(code, NumberStyles.None, CultureInfo.InvariantCulture, out int kind) &&
            Enum.IsDefined((ErrorCode)kind))
            return new(ErrorFeature.App, (ErrorCode)kind, hash);
        return null;
    }

    private static bool Hex(string value) => value.All(char.IsAsciiHexDigitLower);

    private string? Read(string path)
    {
        try
        {
            using var file = File.OpenRead(path);
            if (file.Length > 96 + scope.Length) return null;
            Span<byte> buffer = stackalloc byte[(int)file.Length];
            file.ReadExactly(buffer);
            string saved = System.Text.Encoding.ASCII.GetString(buffer);
            return saved.StartsWith(scope, StringComparison.Ordinal) ? saved[scope.Length..] : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    private void Save(string path, string value) => SupportFiles.Save(path,
        stream => stream.Write(System.Text.Encoding.ASCII.GetBytes(scope + value)));

    private static void Delete(string path)
    {
        try { File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
