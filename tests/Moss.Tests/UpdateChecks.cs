using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Moss.Windows.Updates;
using Velopack;
using Velopack.Locators;
using Velopack.Sources;

internal static class UpdateChecks
{
    public static void Run()
    {
        Task.Run(CheckStaging).GetAwaiter().GetResult();
        Console.WriteLine("Stable Windows feed, staging and update integrity passed");
    }

    static async Task CheckStaging()
    {
        var folder = Directory.CreateTempSubdirectory("Moss-updates-");
        try
        {
            CheckSchedule(folder.FullName);
            var cache = folder.CreateSubdirectory("packages").FullName;
            var updater = Path.Combine(folder.FullName, "Update.exe");
            File.WriteAllText(updater, "initial dummy");
            var feed = new LocalFeed();
            var source = new SimpleWebSource(MossUpdater.Releases + "/download/", feed);
            MossUpdater? Open(string id = MossUpdater.Id, string channel = "win") =>
                MossUpdater.Open(new TestVelopackLocator(id, MossUpdater.Version, cache,
                    folder.FullName, folder.FullName, updater, channel), source);
            if (MossUpdater.Open() != null || Open("Other.App") != null || Open(channel: "beta") != null)
                throw new Exception("A non-Moss installation received automatic updates");

            var updates = Open() ?? throw new Exception("Missing installer support");
            var current = SemanticVersion.Parse(MossUpdater.Version);
            foreach (var invalid in new[] {
                feed.Index("1.0.0"), feed.Index(MossUpdater.Version), feed.Index("900.1.0-rc.1"),
                feed.Index(id: "Other.App"), feed.Index(file: "https://example.invalid/update.nupkg"),
                feed.Index(file: "../update.nupkg"), feed.Index(hash: ""), feed.Index(size: long.MaxValue)
            })
                if (MossUpdater.Compatible(VelopackAssetFeed.FromJson(invalid).Assets[0], current))
                    throw new Exception($"Accepted invalid Windows release: {invalid}");

            var pending = await updates.PrepareAsync(default) ?? throw new Exception("Missing pending update");
            if (!pending.Verified() || pending.Version != LocalFeed.Version || feed.Requests != 1)
                throw new Exception("Update was not staged");
            if ((await updates.PrepareAsync(default))?.Verified() != true || feed.Requests != 1)
                throw new Exception("Valid package was not reused");
            File.AppendAllText(updater, "changed");
            if (pending.Verified()) throw new Exception("Changed updater accepted");
            var file = Path.Combine(cache, LocalFeed.Name);
            File.WriteAllText(file, "damaged");
            if ((await updates.PrepareAsync(default))?.Verified() != true || feed.Requests != 2)
                throw new Exception("Damaged cache was not replaced");
            File.AppendAllText(file, "changed");
            if (pending.Verified()) throw new Exception("Changed package accepted");
            try
            {
                await updates.PrepareAsync(new CancellationToken(true));
                throw new Exception("Cancelled check started");
            }
            catch (OperationCanceledException) { }
        }
        finally { folder.Delete(true); }
    }

    static void CheckSchedule(string folder)
    {
        var schedule = new UpdateSchedule(folder);
        var now = DateTime.UtcNow;
        if (!schedule.Enabled || schedule.Delay(now) != TimeSpan.FromSeconds(30))
            throw new Exception("Updates should wait until after startup");
        schedule.MarkChecked(now);
        if (schedule.Delay(now.AddHours(18)) != TimeSpan.FromHours(6) ||
            schedule.Delay(now.AddDays(-1)) != TimeSpan.FromSeconds(30) ||
            schedule.Delay(now.AddDays(4)) != TimeSpan.FromSeconds(30))
            throw new Exception("Invalid update cadence");
        var reopened = new UpdateSchedule(folder);
        if (reopened.Delay(DateTime.UtcNow.AddMinutes(1)) < TimeSpan.FromHours(23) ||
            !reopened.SetEnabled(false) || schedule.Enabled || !schedule.SetEnabled(true) || !reopened.Enabled)
            throw new Exception("Update settings did not survive restart");
    }

    // Exercise the real Win32 Velopack download and extraction path entirely
    // offline. The package contains plain text and is never launched.
    private sealed class LocalFeed : HttpClientFileDownloader
    {
        public const string Version = "900.1.0";
        public const string Name = MossUpdater.Id + "-" + Version + "-full.nupkg";
        readonly byte[] archive;
        public int Requests { get; private set; }

        public LocalFeed()
        {
            using var buffer = new MemoryStream();
            using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
            {
                using (var manifest = new StreamWriter(zip.CreateEntry(MossUpdater.Id + ".nuspec").Open()))
                    manifest.Write($"<package><metadata><id>{MossUpdater.Id}</id><version>{Version}</version></metadata></package>");
                using var updater = new StreamWriter(zip.CreateEntry("lib/app/Squirrel.exe").Open());
                updater.Write("test only");
            }
            archive = buffer.ToArray();
        }

        public string Index(string version = Version, string id = MossUpdater.Id, string? file = null,
            string? hash = null, long? size = null) => JsonSerializer.Serialize(new
        {
            Assets = new[] { new {
                PackageId = id, Version = version, Type = "Full", FileName = file ?? $"{id}-{version}-full.nupkg",
                Size = size ?? archive.Length, SHA256 = hash ?? Convert.ToHexString(SHA256.HashData(archive))
            } }
        });

        public override Task<string> DownloadString(string url, IDictionary<string, string>? headers, double timeout)
        {
            if (new Uri(url).GetLeftPart(UriPartial.Path) != MossUpdater.Releases + "/download/releases.win.json")
                throw new Exception($"Unexpected release index {url}");
            return Task.FromResult(Index());
        }

        public override Task DownloadFile(string url, string targetFile, Action<int> progress,
            IDictionary<string, string>? headers, double timeout, CancellationToken cancelToken = default)
        {
            if (url != MossUpdater.Releases + "/download/" + Name) throw new Exception($"Unexpected package {url}");
            ++Requests;
            return File.WriteAllBytesAsync(targetFile, archive, cancelToken);
        }
    }
}
