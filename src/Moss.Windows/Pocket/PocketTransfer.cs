using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Moss.Windows;

internal static class PocketTransfer
{
    internal readonly record struct Result(bool Success, bool Cancelled, string Message);

    internal static Task<Result> CopyToFolderAsync(IReadOnlyList<string> paths, string destination, nint owner = 0) =>
        Start(paths, destination ?? "", owner);

    internal static Task<Result> CopyToClipboardAsync(IReadOnlyList<string> paths) => Start(paths, null, 0);

    // Snapshot on the UI thread. Shell progress, slow drives and a busy
    // clipboard must never hold up the pet's animation or input loop.
    static Task<Result> Start(IReadOnlyList<string> paths, string? destination, nint owner)
    {
        uint sequence = destination == null ? GetClipboardSequenceNumber() : 0;
        string[] selection = paths.ToArray();
        var completion = new TaskCompletionSource<Result>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                if (Validate(selection, destination) is { } error)
                    completion.SetResult(new(false, false, error));
                else if (destination != null)
                    completion.SetResult(Copy(selection, destination, owner));
                else if (GetClipboardSequenceNumber() != sequence)
                    completion.SetResult(new(false, true, "Clipboard changed. Copy again to replace it."));
                else
                {
                    Clipboard.SetDataObject(ClipboardData(selection), copy: true, retryTimes: 5, retryDelay: 80);
                    completion.SetResult(new(true, false, "Ready to paste."));
                }
            }
            catch (Exception)
            {
                completion.SetResult(new(false, false, destination == null
                    ? "Couldn’t update the clipboard. Try again."
                    : "Couldn’t finish copying. Check the folder and try again."));
            }
        }) { Name = "Moss pocket copy", IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    internal static DataObject ClipboardData(string[] selection)
    {
        var data = new DataObject();
        data.SetData(DataFormats.FileDrop, false, selection);
        data.SetData("Preferred DropEffect", false, new MemoryStream(BitConverter.GetBytes((int)DragDropEffects.Copy)));
        return data;
    }

    internal static string? Validate(string[] selection, string? destination)
    {
        if (selection.Length == 0) return "Choose something to copy.";
        var keys = new List<string>(selection.Length);
        foreach (var path in selection)
        {
            if (FilePocket.PathKey(path) is not { Length: > 3 } key)
                return "Choose files or folders to copy.";
            if (!Path.Exists(path)) return "An item is no longer available.";
            keys.Add(key);
        }
        if (destination == null) return null;
        if (FilePocket.PathKey(destination) is not { } folder || !Directory.Exists(destination))
            return "Choose an available folder on a drive.";

        // Check both spellings. A junction or short name can lead back into
        // the source. A merge could also overwrite another selected original.
        const string conflict = "Choose a different folder outside the items you’re copying.";
        string resolved = FinalPath(destination);
        string[] sources = selection.Select(FinalPath).ToArray();
        for (int i = 0; i < keys.Count; i++)
        {
            if (Overlaps(keys[i], folder) || Overlaps(sources[i], resolved)) return conflict;
            string target = Path.Combine(destination, Path.GetFileName(keys[i]));
            if (Path.Exists(target) && MergeOverlaps(sources, FinalPath(target))) return conflict;
        }
        return null;
    }

    internal static bool MergeOverlaps(string[] sources, string target) =>
        sources.Any(source => AtOrBelow(source, target) || AtOrBelow(target, source));

    internal static bool Overlaps(string source, string folder) =>
        string.Equals(Path.GetDirectoryName(source), folder, StringComparison.OrdinalIgnoreCase) ||
        AtOrBelow(source, folder);

    static bool AtOrBelow(string source, string path) =>
        path.StartsWith(source, StringComparison.OrdinalIgnoreCase) &&
        (path.Length == source.Length || Path.EndsInDirectorySeparator(source) || path[source.Length] == '\\');

    static string FinalPath(string path)
    {
        const uint backupSemantics = 0x02000000; // Allows a directory handle. Request no data access.
        using var handle = CreateFileW(path, 0, FileShare.ReadWrite | FileShare.Delete, 0,
            FileMode.Open, backupSemantics, 0);
        if (handle.IsInvalid) throw new IOException();
        var buffer = new StringBuilder(512);
        int length = GetFinalPathNameByHandleW(handle, buffer, buffer.Capacity, 0);
        if (length >= buffer.Capacity)
        {
            buffer.EnsureCapacity(length);
            length = GetFinalPathNameByHandleW(handle, buffer, buffer.Capacity, 0);
        }
        if (length == 0 || length >= buffer.Capacity) throw new IOException();
        return Path.TrimEndingDirectorySeparator(buffer.ToString());
    }

    static Result Copy(string[] paths, string destination, nint owner)
    {
        var operation = (IFileOperation)new FileOperation();
        IShellItem? folder = null;
        try
        {
            // Leave progress and collision dialogs to Explorer. Copy only the
            // selected items, without implicitly adding linked HTML resources.
            const uint allowUndo = 0x40, noConfirmMkdir = 0x200, noConnectedElements = 0x2000;
            operation.SetOperationFlags(allowUndo | noConfirmMkdir | noConnectedElements);
            if (owner != 0) operation.SetOwnerWindow(owner);
            Guid iid = typeof(IShellItem).GUID;
            folder = SHCreateItemFromParsingName(destination, 0, in iid);
            foreach (var path in paths)
            {
                var item = SHCreateItemFromParsingName(path, 0, in iid);
                try { operation.CopyItem(item, folder, 0, 0); }
                finally { Marshal.ReleaseComObject(item); }
            }
            int hr = operation.PerformOperations();
            operation.GetAnyOperationsAborted(out bool aborted);
            return Outcome(hr, aborted);
        }
        finally
        {
            if (folder != null) Marshal.ReleaseComObject(folder);
            Marshal.ReleaseComObject(operation);
        }
    }

    internal static Result Outcome(int hr, bool aborted)
    {
        // Explorer can return S_OK after a cancellation or partial copy.
        if ((aborted && hr >= 0) || (uint)hr is 0x800704C7 or 0x80270000 or 0x80004004)
            return new(false, true, "Copy stopped. Check the destination.");
        return hr == 0
            ? new(true, false, "Copy complete.")
            : new(false, false, "Couldn’t finish copying. Check the destination.");
    }

    [DllImport("user32.dll")]
    static extern uint GetClipboardSequenceNumber();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern SafeFileHandle CreateFileW(string path, uint access, FileShare share, nint security,
        FileMode mode, uint flags, nint template);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern int GetFinalPathNameByHandleW(SafeFileHandle file, StringBuilder path, int capacity, uint flags);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, PreserveSig = false)]
    static extern IShellItem SHCreateItemFromParsingName(string path, nint context, in Guid iid);

    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem { }

    [ComImport, Guid("3AD05575-8857-4850-9277-11B85BDB8E09")]
    class FileOperation { }

    // Unused slots from ShObjIdl_core.h keep the interop surface copy-only.
    [ComImport, Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileOperation
    {
        void Slot03(); void Slot04();
        void SetOperationFlags(uint flags);
        void Slot06(); void Slot07(); void Slot08();
        void SetOwnerWindow(nint owner);
        void Slot10(); void Slot11(); void Slot12(); void Slot13(); void Slot14(); void Slot15();
        void CopyItem(IShellItem item, IShellItem folder, nint newName, nint sink);
        void Slot17(); void Slot18(); void Slot19(); void Slot20();
        [PreserveSig] int PerformOperations();
        void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)] out bool aborted);
    }
}
