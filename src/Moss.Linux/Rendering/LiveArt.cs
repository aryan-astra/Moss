using System.Runtime.InteropServices;
using Moss.Core;

namespace Moss.Linux;

// One private JavaScriptCore context per renderer, used on the GTK thread.
// Only assembly resources run here. All user choices enter as numeric pose
// fields, with no access to browser, filesystem or host callbacks.
internal sealed class LiveArt : IDisposable
{
    const string Engine = "libjavascriptcoregtk-4.1.so.0";
    const int Float64Array = 11; // JSC_TYPED_ARRAY_FLOAT64
    readonly LiveArtists artists;
    readonly double[] commands = new double[LiveArtists.Capacity];
    nint context, render, buffer;

    internal LiveArt()
    {
        context = jsc_context_new();
        if (context == 0) throw new InvalidOperationException("Could not create the artwork context.");
        try
        {
            foreach (string file in new[] { "commands", "companions", "desktop" })
            {
                using var reader = new StreamReader(typeof(LiveArt).Assembly
                    .GetManifestResourceStream($"Live.{file}.js")
                    ?? throw new InvalidOperationException($"Missing artwork script {file}."));
                g_object_unref(Evaluate(reader.ReadToEnd()));
            }
            render = Evaluate("mossFrame");
            buffer = Evaluate("mossBuffer");
            if (jsc_value_typed_array_get_type(buffer) != Float64Array)
                throw new InvalidOperationException("Expected Float64Array artwork storage.");

            var names = Evaluate("mossArt.petNames.join(',')");
            try
            {
                var text = jsc_value_to_string(names);
                try
                {
                    artists = new LiveArtists(Marshal.PtrToStringUTF8(text)
                        ?? throw new InvalidOperationException("Missing companion names."));
                }
                finally { g_free(text); }
            }
            finally { g_object_unref(names); }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal ReadOnlySpan<double> Record(Preferences options, Pose pose)
    {
        ObjectDisposedException.ThrowIf(context == 0, this);
        // FinishPixels draws one outline around the whole silhouette.
        artists.WritePose(Storage(), options, pose, singleOutline: true);
        int count;
        var result = Checked(jsc_value_function_callv(render, 0, 0));
        try { count = jsc_value_to_int32(result); }
        finally { g_object_unref(result); }
        if (count is <= 0 or > LiveArtists.Capacity)
            throw new InvalidDataException("Invalid artwork command count.");

        // The pointer returned by JSC can move on *any* subsequent JSC call.
        // Reacquire it after releasing the result and copy before returning.
        Storage()[..count].CopyTo(commands);
        if (commands[count - 1] != 0) throw new InvalidDataException("Unterminated artwork frame.");
        return commands.AsSpan(0, count);
    }

    unsafe Span<double> Storage()
    {
        var data = jsc_value_typed_array_get_data(buffer, out nuint elements);
        if (data == 0 || elements != LiveArtists.Capacity)
            throw new InvalidDataException("Invalid artwork buffer.");
        return new Span<double>((void*)data, LiveArtists.Capacity);
    }

    nint Evaluate(string source) => Checked(jsc_context_evaluate(context, source, -1));

    nint Checked(nint value)
    {
        var error = jsc_context_get_exception(context);
        if (error == 0 && value != 0) return value;
        string? message = error == 0 ? null : Marshal.PtrToStringUTF8(jsc_exception_get_message(error));
        if (error != 0) jsc_context_clear_exception(context);
        if (value != 0) g_object_unref(value);
        throw new InvalidOperationException(message ?? "Could not run the live artwork.");
    }

    public void Dispose()
    {
        if (buffer != 0) g_object_unref(buffer);
        if (render != 0) g_object_unref(render);
        if (context != 0) g_object_unref(context);
        buffer = render = context = 0;
    }

    [DllImport(Engine)] static extern nint jsc_context_new();
    [DllImport(Engine)] static extern nint jsc_context_evaluate(nint context,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string code, nint length);
    [DllImport(Engine)] static extern nint jsc_context_get_exception(nint context);
    [DllImport(Engine)] static extern void jsc_context_clear_exception(nint context);
    [DllImport(Engine)] static extern nint jsc_exception_get_message(nint error);
    [DllImport(Engine)] static extern nint jsc_value_function_callv(nint function, uint count, nint parameters);
    [DllImport(Engine)] static extern int jsc_value_typed_array_get_type(nint value);
    [DllImport(Engine)] static extern nint jsc_value_typed_array_get_data(nint value, out nuint elements);
    [DllImport(Engine)] static extern int jsc_value_to_int32(nint value);
    [DllImport(Engine)] static extern nint jsc_value_to_string(nint value);
    [DllImport("libgobject-2.0.so.0")] static extern void g_object_unref(nint instance);
    [DllImport("libglib-2.0.so.0")] static extern void g_free(nint memory);
}
