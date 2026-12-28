using System.Diagnostics;
using System.Text;
using Moss.Core;
using Moss.Windows;

// The lab runs from scripts/design-lab. Only the lab reads source files.
internal sealed class Artwork : IDisposable
{
    const string Live = "../../src/Moss.Windows/Art/Live/";
    const string Art = "../art/";
    readonly CancellationTokenSource stop = new();
    (string Name, DateTime Modified, long Length)[]? artists;
    (DateTime Commands, DateTime Desktop)? adapters;
    Task<string>? bundle;
    string?[]? current, previous;

    public string? Error { get; private set; }
    public int Version { get; private set; }

    public Artwork() => Refresh();

    public void Refresh()
    {
        try
        {
            // A conditional drawing error may only surface in a particular pose.
            if (current != null && LiveArt.Failure is { } failure)
            {
                LiveArt.SetDesignPreview(previous);
                current = previous;
                previous = null;
                Error = failure;
                Version++;
            }

            // Coalesce saves during compilation. Never block the frame server on Node.
            if (bundle is { IsCompleted: false }) return;
            var files = new DirectoryInfo(Art + "artists").GetFiles("*.js")
                .OrderBy(f => f.Name, StringComparer.Ordinal)
                .Select(f => (f.Name, Modified: f.LastWriteTimeUtc, f.Length)).ToArray();
            // A clean build already contains the bundled artists. Only run Node
            // at startup if a source was saved after the last sync.
            bool changed = artists == null
                ? files.Max(f => f.Modified) > File.GetLastWriteTimeUtc(Live + "companions.js")
                : !files.SequenceEqual(artists);
            artists = files;
            if (changed)
            {
                adapters = null;
                bundle = Bundle(stop.Token);
                return;
            }

            var snapshot = (File.GetLastWriteTimeUtc(Live + "commands.js"),
                File.GetLastWriteTimeUtc(Live + "desktop.js"));
            if (adapters == snapshot) return;
            var commands = File.ReadAllText(Live + "commands.js");
            var desktop = File.ReadAllText(Live + "desktop.js");
            adapters = snapshot;
            string?[] next = [commands, bundle?.GetAwaiter().GetResult(), desktop];
            LiveArt.SetDesignPreview(next);
            try
            {
                // Some incorrect edits parse successfully but throw in a single artist.
                double[] buffer = [];
                foreach (bool anime in new[] { false, true })
                foreach (var pet in Roster.Companions)
                    if (LiveArt.Record(pet.Select(new() { Anime = anime }), new(Act.Idle), ref buffer) <= 1)
                        throw new InvalidOperationException($"{pet.Name}: {LiveArt.Failure ?? "Empty drawing"}");
            }
            catch
            {
                LiveArt.SetDesignPreview(current);
                throw;
            }
            previous = current;
            current = next;
            Error = null;
            Version++;
        }
        catch (Exception error) { Error = error.Message; }
    }

    static async Task<string> Bundle(CancellationToken stop)
    {
        if (!File.Exists(Art + "node_modules/typescript/package.json"))
            throw new InvalidOperationException("Run npm ci --prefix scripts/art --ignore-scripts from the repo root to preview artist edits.");
        using var compiler = Process.Start(new ProcessStartInfo("node", "sync.mjs --stdout")
        {
            WorkingDirectory = Path.GetFullPath(Art), UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        }) ?? throw new InvalidOperationException("Could not start Node.js.");
        var output = compiler.StandardOutput.ReadToEndAsync();
        var errors = compiler.StandardError.ReadToEndAsync();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));
        try { await compiler.WaitForExitAsync(timeout.Token).ConfigureAwait(false); }
        catch (OperationCanceledException)
        {
            compiler.Kill();
            throw new TimeoutException("Artwork compilation timed out.");
        }
        if (compiler.ExitCode != 0) throw new InvalidOperationException((await errors).Trim());
        return await output;
    }

    public void Dispose()
    {
        stop.Cancel();
        stop.Dispose();
        LiveArt.SetDesignPreview(null);
    }
}
