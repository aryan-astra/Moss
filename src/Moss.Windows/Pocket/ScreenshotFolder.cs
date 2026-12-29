using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace Moss.Windows;

internal static class ScreenshotFolder
{
    internal const int MaxBytes = 48 * 1024 * 1024;
    const FileAttributes Unavailable = FileAttributes.Offline | (FileAttributes)0x00440000; // RECALL_ON_*
    internal static bool Fits(int width, int height) => width is > 0 and <= 32768 &&
        height is > 0 and <= 32768 && (long)width * height <= 34_000_000;

    internal static DateTime StartTime()
    {
        // File timestamps follow the system tick. A more precise wall clock
        // can appear newer than a file just created during the same tick.
        GetSystemTimeAsFileTime(out long time);
        return DateTime.FromFileTimeUtc(time);
    }

    internal static string? Resolve()
    {
        Guid id = new("b7bede81-df94-4682-a7d8-57a52620b86f"); // FOLDERID_Screenshots
        int hr = SHGetKnownFolderPath(in id, 0x4000, 0, out nint path); // DONT_VERIFY, no creation
        try { return hr == 0 ? Marshal.PtrToStringUni(path) : null; }
        finally { Marshal.FreeCoTaskMem(path); }
    }

    // A locally available OneDrive file can be a cloud reparse point.
    // Reject links and unhydrated data without opening the target.
    internal static bool Local(string path, bool allowCloud = true)
    {
        if (FilePocket.PathKey(path) is not { Length: > 3 } key ||
            new DriveInfo(key[..3]).DriveType is not (DriveType.Fixed or DriveType.Removable or DriveType.Ram))
            return false;
        string current = key[..3];
        foreach (string part in key[3..].Split('\\'))
        {
            current = Path.Combine(current, part);
            var entry = new DirectoryInfo(current);
            if (entry.Exists && entry.Attributes.HasFlag(FileAttributes.ReparsePoint) &&
                (!allowCloud || entry.LinkTarget != null))
                return false;
        }
        return true;
    }

    internal static FileSystemWatcher? Watch(string? folder, DateTime since, Action<string> created)
    {
        if (folder == null || !Local(folder)) return null;
        // Before the first snip Windows may not have made Screenshots yet.
        // Wait for that directory name only, then bind directly to it.
        bool missing = !Directory.Exists(folder);
        string? root = missing ? Path.GetDirectoryName(folder) : folder;
        if (root == null || root.Length <= 3 || !Directory.Exists(root)) return null;
        var watcher = new FileSystemWatcher(root, missing ? Path.GetFileName(folder) : "*.png")
        {
            NotifyFilter = missing ? NotifyFilters.DirectoryName : NotifyFilters.FileName
        };
        var gate = new object();
        bool attached = !missing;
        string? first = null;
        long attachedAt = 0;
        void Attach()
        {
            lock (gate)
            {
                if (attached) return;
                try
                {
                    var target = new DirectoryInfo(folder);
                    if (!target.Exists || (target.Attributes & Unavailable) != 0 || !Local(folder)) return;
                    watcher.EnableRaisingEvents = false;
                    watcher.Path = folder;
                    watcher.Filter = "*.png";
                    watcher.NotifyFilter = NotifyFilters.FileName;
                    watcher.EnableRaisingEvents = true;
                    attached = true;
                    // Windows can create the folder and first PNG together.
                    // Reconcile one name only on a brand new directory, after
                    // arming the watcher. The normal file age checks still apply.
                    if (target.CreationTimeUtc < since) return;
                    first = Directory.EnumerateFiles(folder, "*.png").FirstOrDefault();
                    attachedAt = Environment.TickCount64;
                    if (first != null) created(first);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or
                    ObjectDisposedException or ArgumentException) { }
            }
        }
        void OnFile(object sender, FileSystemEventArgs args)
        {
            if (string.Equals(args.FullPath, folder, StringComparison.OrdinalIgnoreCase)) Attach();
            else if (string.Equals(Path.GetDirectoryName(args.FullPath), folder, StringComparison.OrdinalIgnoreCase))
            {
                lock (gate)
                {
                    if (string.Equals(first, args.FullPath, StringComparison.OrdinalIgnoreCase))
                    {
                        first = null;
                        if (Environment.TickCount64 - attachedAt < 2000) return;
                    }
                }
                created(args.FullPath);
            }
        }
        watcher.Created += OnFile;
        watcher.Renamed += OnFile;
        try
        {
            watcher.EnableRaisingEvents = true;
            if (missing && Directory.Exists(folder)) Attach();
            return watcher;
        }
        catch { watcher.Dispose(); throw; }
    }

    // Reject a rename of a pre-existing file as well as a copied historical
    // image. Do not decode until the writer has finished and the PNG is whole.
    internal static FileStream? Open(string path, DateTime since)
    {
        if (!string.Equals(Path.GetExtension(path), ".png", StringComparison.OrdinalIgnoreCase) ||
            !Local(Path.GetDirectoryName(path)!)) return null;
        var file = new FileInfo(path);
        if (!file.Exists) throw new IOException();
        if ((file.Attributes & Unavailable) != 0 ||
            file.Attributes.HasFlag(FileAttributes.ReparsePoint) && file.LinkTarget != null ||
            file.CreationTimeUtc < since || file.LastWriteTimeUtc < since || file.Length > MaxBytes)
            return null;

        var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        try
        {
            Span<byte> header = stackalloc byte[24];
            Span<byte> end = stackalloc byte[12];
            stream.ReadExactly(header);
            stream.Seek(-end.Length, SeekOrigin.End);
            stream.ReadExactly(end);
            if (stream.Length > MaxBytes ||
                !header.StartsWith((ReadOnlySpan<byte>)[137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82]) ||
                !Fits(BinaryPrimitives.ReadInt32BigEndian(header[16..]), BinaryPrimitives.ReadInt32BigEndian(header[20..])))
                throw new InvalidDataException();
            // Some encoders close and reopen a file before writing IEND.
            // Treat this like a short read, so it gets a bounded retry.
            if (!end.SequenceEqual((ReadOnlySpan<byte>)[0, 0, 0, 0, 73, 69, 78, 68, 174, 66, 96, 130]))
                throw new EndOfStreamException();
            stream.Position = 0;
            return stream;
        }
        catch { stream.Dispose(); throw; }
    }

    [DllImport("shell32.dll", ExactSpelling = true)]
    static extern int SHGetKnownFolderPath(in Guid id, uint flags, nint token, out nint path);
    [DllImport("kernel32.dll")]
    static extern void GetSystemTimeAsFileTime(out long time);
}
