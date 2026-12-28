using System.Reflection;
using System.Runtime.InteropServices;
using Moss.Core;

namespace Moss.Windows;

// The shipped app runs embedded drawing functions only. No DOM, files,
// downloads or native callbacks are exposed to the script. The entire pose
// and path list cross the engine boundary in one reusable ArrayBuffer.
internal sealed class LiveArt
{
    const string Engine = "chakra.dll";
    const int Capacity = LiveArtists.Capacity;
    static readonly object Gate = new();
    static LiveArt? shared;
    internal static string? Failure { get; private set; }
    nint runtime, context, render, receiver, storage;
    readonly LiveArtists artists;

    static LiveArt() => AppDomain.CurrentDomain.ProcessExit += (_, _) => { lock (Gate) shared?.Release(); };

    // Only Moss.DesignLab supplies trusted local sources in its own process.
    // Construct before replacing the current runtime so compile errors are harmless.
    internal static void SetDesignPreview(string?[]? scripts)
    {
        lock (Gate)
        {
            var next = scripts == null ? null : new LiveArt(scripts);
            shared?.Release();
            shared = next;
            Failure = null;
        }
    }

    internal static unsafe int Record(Preferences options, Pose pose, ref double[] copy)
    {
        // Desktop, preview and studio can render concurrently, and Task.Run
        // may move the next frame to a different thread. Bind for one call,
        // then rasterize the independent copy outside the lock.
        lock (Gate)
        {
            if (Failure != null) return 0;
            try
            {
                shared ??= new LiveArt();
                var js = shared;
                Check(JsSetCurrentContext(js.context));
                try
                {
                    var args = new Span<double>((void*)js.storage, Capacity);
                    js.artists.WritePose(args, options, pose, singleOutline: true);
                    var self = js.receiver;
                    Check(JsCallFunction(js.render, ref self, 1, out var result));
                    Check(JsNumberToInt(result, out var count));
                    if (count <= 0 || count > args.Length || args[count - 1] != 0)
                        throw new InvalidOperationException("Invalid drawing command stream");
                    if (copy.Length < count) copy = new double[Math.Max(4096, count * 2)];
                    args[..count].CopyTo(copy);
                    return count;
                }
                finally { Check(JsSetCurrentContext(0)); }
            }
            catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException or
                InvalidOperationException or BadImageFormatException)
            {
                Failure = error.Message;
                System.Diagnostics.Trace.WriteLine("Live artwork unavailable: " + Failure);
                shared?.Release();
                return 0;
            }
        }
    }

    static string Embedded(string name)
    {
        using var source = new StreamReader(Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("Live." + name + ".js")
            ?? throw new InvalidOperationException("Missing artwork: " + name));
        return source.ReadToEnd();
    }

    LiveArt(string?[]? preview = null)
    {
        Check(JsCreateRuntime(0, 0, out runtime));
        try
        {
            Check(JsCreateContext(runtime, out context));
            Check(JsAddRef(context, out _));
            Check(JsSetCurrentContext(context));
            try
            {
                // All three scripts share one private global object. It roots
                // the typed array and function for the lifetime of the runtime.
                var scripts = new[] { "commands", "companions", "desktop" };
                for (int i = 0; i < scripts.Length; i++)
                    Check(JsRunScript(preview?[i] ?? Embedded(scripts[i]), i, scripts[i] + ".js", out _));
                Check(JsRunScript("mossFrame", 3, "frame.js", out render));
                Check(JsRunScript("mossBuffer.buffer", 4, "buffer.js", out var buffer));
                // Match stable IDs once. A web gallery reorder must never
                // silently change the drawing selected on the desktop.
                Check(JsRunScript("mossArt.petNames.join(',')", 5, "artists.js", out var names));
                Check(JsStringToPointer(names, out var text, out var size));
                artists = new LiveArtists(Marshal.PtrToStringUni(text, (int)size)!);
                Check(JsGetArrayBufferStorage(buffer, out storage, out uint length));
                if (length != Capacity * sizeof(double)) throw new InvalidOperationException("Buffer length mismatch");
                Check(JsGetGlobalObject(out receiver));
            }
            finally { Check(JsSetCurrentContext(0)); }
        }
        catch
        {
            Release();
            throw;
        }
    }

    void Release()
    {
        if (runtime == 0) return;
        if (context != 0) JsRelease(context, out _);
        JsDisposeRuntime(runtime);
        runtime = context = 0;
    }

    static void Check(int code)
    {
        if (code == 0) return;
        var detail = string.Empty;
        if (code is 0x30001 or 0x30002 && JsGetAndClearException(out var exception) == 0 &&
            JsConvertValueToString(exception, out var value) == 0 &&
            JsStringToPointer(value, out var text, out var size) == 0)
            detail = " " + Marshal.PtrToStringUni(text, (int)size);
        throw new InvalidOperationException($"JSRT 0x{code:x}.{detail}");
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport(Engine)] static extern int JsCreateRuntime(int attributes, nint callback, out nint runtime);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport(Engine)] static extern int JsDisposeRuntime(nint runtime);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport(Engine)] static extern int JsCreateContext(nint runtime, out nint context);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport(Engine)] static extern int JsSetCurrentContext(nint context);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport(Engine)] static extern int JsAddRef(nint value, out uint count);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport(Engine)] static extern int JsRelease(nint value, out uint count);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport(Engine, CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern int JsRunScript(string script, nint sourceContext, string sourceUrl, out nint result);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport(Engine)] static extern int JsGetArrayBufferStorage(nint value, out nint buffer, out uint length);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport(Engine)] static extern int JsGetGlobalObject(out nint global);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport(Engine)] static extern int JsCallFunction(nint function, ref nint args, ushort count, out nint result);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport(Engine)] static extern int JsNumberToInt(nint result, out int number);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport(Engine)] static extern int JsGetAndClearException(out nint error);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport(Engine)] static extern int JsConvertValueToString(nint value, out nint str);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport(Engine)] static extern int JsStringToPointer(nint str, out nint text, out nuint length);
}
