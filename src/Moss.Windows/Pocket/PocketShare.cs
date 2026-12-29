using System.Runtime.InteropServices;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using WinRT;

namespace Moss.Windows;

// One share operation per pocket window, started and disposed on its UI thread.
internal sealed class PocketShare : IDisposable
{
    private const string Unavailable = "Windows Share couldn't open. Try Copy files instead.";
    private const string Missing = "Check that all files are available locally, or try Copy files.";
    private CancellationTokenSource? active;
    private Action? unsubscribe;
    private bool disposed;

    public static bool Supported
    {
        get
        {
            try { return DataTransferManager.IsSupported(); }
            catch (Exception) { return false; }
        }
    }

    public async Task<string?> ShowAsync(nint owner, IReadOnlyList<string> paths)
    {
        if (disposed || owner == 0 || !Supported) return Unavailable;
        if (paths.Count == 0) return "Choose files to share first.";
        if (active != null) return "Windows Share is already opening.";

        // The pocket can change while a file provider is responding. Resolve the
        // entire selection before opening Share, never a partial set of files.
        string[] selection = paths.ToArray();
        using var attempt = active = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var token = attempt.Token;
        string failure = Missing;
        try
        {
            var files = await Task.Run(() => ResolveAsync(selection, token), token).WaitAsync(token);
            if (files == null) return "To send folders, use Copy files instead.";
            failure = Unavailable;
            token.ThrowIfCancellationRequested();
            attempt.CancelAfter(TimeSpan.FromSeconds(10));
            return await RequestAsync(owner, files, token);
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return failure; }
        finally
        {
            Detach();
            active = null;
        }
    }

    private static async Task<StorageFile[]?> ResolveAsync(string[] paths, CancellationToken token)
    {
        var files = new StorageFile[paths.Length];
        for (int i = 0; i < paths.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            string? key = FilePocket.PathKey(paths[i]);
            if (key == null || new DriveInfo(key[..3]).DriveType == DriveType.Network)
                throw new IOException();
            // WinRT accepts only backslashes. Preserve extended-length prefixes.
            string path = paths[i].Replace('/', '\\');
            if (Directory.Exists(path)) return null;
            files[i] = await StorageFile.GetFileFromPathAsync(path).AsTask(token);
        }
        return files;
    }

    private Task<string?> RequestAsync(nint owner, StorageFile[] files, CancellationToken token)
    {
        var interop = DataTransferManager.As<IDataTransferManagerInterop>();
        var iid = new Guid("A5CAEE9B-8708-49D1-8D36-67D25A8DA00C");
        nint pointer = interop.GetForWindow(owner, ref iid);
        DataTransferManager manager;
        try { manager = MarshalInterface<DataTransferManager>.FromAbi(pointer); }
        finally { MarshalInterface<DataTransferManager>.DisposeAbi(pointer); }

        var ready = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        void Supply(DataTransferManager sender, DataRequestedEventArgs args)
        {
            if (token.IsCancellationRequested || ready.Task.IsCompleted) return;
            try
            {
                var data = args.Request.Data;
                data.Properties.Title = files.Length == 1 ? files[0].Name : $"{files.Length} files from Moss";
                data.RequestedOperation = DataPackageOperation.Copy;
                data.SetStorageItems(files, readOnly: true);
                ready.TrySetResult(null);
            }
            catch (Exception)
            {
                ready.TrySetResult(Missing);
                try { args.Request.FailWithDisplayText(Missing); }
                catch (Exception) { } // The shell may already have dismissed the sheet.
            }
        }

        manager.DataRequested += Supply;
        unsubscribe = () =>
        {
            // Ignore a late callback even if the shell fails to revoke it.
            ready.TrySetResult(Unavailable);
            manager.DataRequested -= Supply;
        };
        token.ThrowIfCancellationRequested();
        interop.ShowShareUIForWindow(owner);
        // Keep the callback alive through data delivery. Picking a destination
        // and completing or cancelling the share remain entirely up to the user.
        return ready.Task.WaitAsync(token);
    }

    private void Detach()
    {
        var handler = unsubscribe;
        unsubscribe = null;
        try { handler?.Invoke(); }
        catch (Exception) { } // Its owning HWND may already have been destroyed.
    }

    public void Dispose()
    {
        disposed = true;
        active?.Cancel();
        Detach();
    }

    // Desktop Share uses the owner's HWND instead of a UWP CoreWindow.
    [ComImport, Guid("3A3DCD6C-3EAB-43DC-BCDE-45671CE800C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDataTransferManagerInterop
    {
        nint GetForWindow(nint owner, [In] ref Guid iid);
        void ShowShareUIForWindow(nint owner);
    }
}
