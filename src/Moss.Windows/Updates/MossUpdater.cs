using System.IO.Compression;
using System.Security.Cryptography;
using Velopack;
using Velopack.Locators;
using Velopack.Sources;

namespace Moss.Windows.Updates;

internal sealed class MossUpdater
{
    internal const string Releases = "https://github.com/aryan-astra/Moss/releases/latest";
    internal const string Id = "AryanAstra.Moss";
    internal static readonly string Version = typeof(Program).Assembly.GetName().Version!.ToString(3);
    private readonly UpdateManager manager;
    private readonly IVelopackLocator location;

    internal static MossUpdater? Open()
    {
        if (!VelopackLocator.IsCurrentSet) return null;
        return Open(VelopackLocator.Current, new SimpleWebSource(Releases + "/download/", timeout: .5));
    }

    internal static MossUpdater? Open(IVelopackLocator location, IUpdateSource source)
    {
        // A standalone copy must never update a nearby installation.
        if (location.AppId != Id || location.IsPortable || location.Channel != "win" ||
            location.CurrentlyInstalledVersion?.ToFullString() != Version ||
            location.PackagesDir == null || !File.Exists(location.UpdateExePath)) return null;
        return new(location, source);
    }

    private MossUpdater(IVelopackLocator location, IUpdateSource source)
    {
        this.location = location;
        manager = new UpdateManager(source, new UpdateOptions { ExplicitChannel = "win" }, location);
    }

    internal static bool Compatible(VelopackAsset asset, SemanticVersion current) =>
        asset.Type == VelopackAssetType.Full && asset.PackageId == Id &&
        asset.Version is { IsPrerelease: false, HasMetadata: false, Revision: <= 0 } version &&
        version > current && asset.FileName == $"{Id}-{version.ToFullString()}-full.nupkg" &&
        asset.Size is > 0 and <= 256 * 1024 * 1024 &&
        asset.SHA256 is { Length: 64 } hash && hash.All(char.IsAsciiHexDigit);

    internal async Task<Pending?> PrepareAsync(CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        var update = await manager.CheckForUpdatesAsync().ConfigureAwait(false);
        cancel.ThrowIfCancellationRequested();
        if (update == null) return null;
        var asset = update.TargetFullRelease;
        if (update.IsDowngrade || !Compatible(asset, manager.CurrentVersion!))
            throw new InvalidDataException("Incompatible Moss release.");

        var file = Path.Combine(location.PackagesDir!, asset.FileName);
        var pending = new Pending(manager, asset, file, location.UpdateExePath!);
        pending.CheckPaths();
        // Velopack skips the download and checksum when a package is cached.
        if (File.Exists(file))
        {
            if (pending.Verified()) return pending;
            File.Delete(file);
        }

        // Publish and consume full packages only. Never follow delta URLs in the feed.
        await manager.DownloadUpdatesAsync(new UpdateInfo(asset, false), cancelToken: cancel)
            .ConfigureAwait(false);
        cancel.ThrowIfCancellationRequested();
        if (!pending.Verified()) throw new InvalidDataException("Incomplete Moss update.");
        return pending;
    }

    internal sealed class Pending(UpdateManager manager, VelopackAsset asset, string package, string updater)
    {
        public string Version => asset.Version.ToFullString();

        internal void CheckPaths()
        {
            if (new DirectoryInfo(Path.GetDirectoryName(package)!).LinkTarget != null ||
                new FileInfo(package).LinkTarget != null || new FileInfo(package + ".partial").LinkTarget != null ||
                new FileInfo(updater).LinkTarget != null)
                throw new IOException("Unexpected link in the Moss update cache.");
        }

        internal bool Verified()
        {
            CheckPaths();
            using var input = File.OpenRead(package);
            if (input.Length != asset.Size ||
                !Convert.ToHexString(SHA256.HashData(input)).Equals(asset.SHA256, StringComparison.OrdinalIgnoreCase))
                return false;

            // DownloadUpdatesAsync extracts this exact file as Update.exe. Check
            // it against the verified archive even if we reused a cached package.
            using var zip = new ZipArchive(input, ZipArchiveMode.Read);
            var entry = zip.GetEntry("lib/app/Squirrel.exe");
            if (entry == null || entry.Length is <= 0 or > 32 * 1024 * 1024) return false;
            using var actual = File.OpenRead(updater);
            using var expected = entry.Open();
            return actual.Length == entry.Length && SHA256.HashData(actual).SequenceEqual(SHA256.HashData(expected));
        }

        public void ApplyOnExit(bool restart)
        {
            if (!Verified()) throw new InvalidDataException("The staged update changed.");
            manager.WaitExitThenApplyUpdates(asset, silent: true, restart: restart);
        }
    }
}
