using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using OleData = System.Runtime.InteropServices.ComTypes.IDataObject;

namespace Moss.Windows;

// OLE calls this public interface through the managed COM callable wrapper.
[ComVisible(true), Guid("00000122-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IFileDropTarget
{
    void DragEnter(OleData data, uint keys, Point screen, ref uint effect);
    void DragOver(uint keys, Point screen, ref uint effect);
    void DragLeave();
    void Drop(OleData data, uint keys, Point screen, ref uint effect);
}

// The owner creates and disposes this target on the window's STA, before
// destroying the HWND. RegisterDragDrop holds a COM reference until revoked.
[ComVisible(true), ClassInterface(ClassInterfaceType.None)]
internal sealed class FileDropTarget : IFileDropTarget, IDisposable
{
    private const uint Copy = 1;
    private readonly nint handle;
    private readonly Action<bool> hover;
    private readonly Action<string[]> receive;
    private readonly Func<bool>? accepting;
    private bool hovering;
    private int revision;

    public bool Registered { get; private set; }
    public Point Entry { get; private set; }

    public FileDropTarget(nint handle, Action<bool> hover, Action<string[]> receive, Func<bool>? accepting = null)
    {
        this.handle = handle;
        this.hover = hover;
        this.receive = receive;
        this.accepting = accepting;
        if (handle == 0 || OleInitialize(0) < 0) return;
        try { Registered = RegisterDragDrop(handle, this) == 0; }
        catch (COMException) { }
        finally
        {
            if (!Registered) OleUninitialize();
        }
    }

    private static FORMATETC FileFormat() => new()
    {
        cfFormat = 15, // CF_HDROP
        dwAspect = DVASPECT.DVASPECT_CONTENT,
        lindex = -1,
        tymed = TYMED.TYMED_HGLOBAL
    };

    void IFileDropTarget.DragEnter(OleData data, uint keys, Point screen, ref uint effect)
    {
        // Query the format only. Neither keep the source alive nor request
        // the file names until the user finishes the drop.
        int start = revision;
        try
        {
            var format = FileFormat();
            if (!Registered || (effect & Copy) == 0 || accepting?.Invoke() == false || data.QueryGetData(ref format) != 0)
                Cancel();
            else if (start == revision && !hovering)
            {
                Entry = screen;
                hovering = true;
                hover(true);
            }
        }
        catch (Exception) { Cancel(); } // A provider can disconnect mid-drag.
        effect = hovering ? Copy : 0;
    }

    void IFileDropTarget.DragOver(uint keys, Point screen, ref uint effect)
    {
        if ((effect & Copy) == 0) Cancel();
        effect = hovering ? Copy : 0;
    }

    void IFileDropTarget.DragLeave() => Cancel();

    void IFileDropTarget.Drop(OleData data, uint keys, Point screen, ref uint effect)
    {
        bool accept = hovering && (effect & Copy) != 0;
        effect = 0;
        try
        {
            int start = revision;
            string[] paths = accept ? ReadPaths(data) : [];
            // COM calls can pump the STA and let the owner hide this pet.
            if (start != revision) return;
            Cancel();
            if (!Registered || paths.Length == 0 || accepting?.Invoke() == false) return;
            receive(paths);
            effect = Copy;
        }
        catch (Exception) { Cancel(); }
    }

    private static string[] ReadPaths(OleData data)
    {
        var format = FileFormat();
        data.GetData(ref format, out var medium);
        try
        {
            nint drop = medium.unionmember;
            if (medium.tymed != TYMED.TYMED_HGLOBAL || drop == 0) return [];
            uint count = DragQueryFileW(drop, uint.MaxValue, null, 0);
            // DragQueryFile walks the list to reach each index. Don't let a
            // pathological drop keep the desktop message pump busy indefinitely.
            if (count is 0 or > 4096) return [];
            var paths = new List<string>((int)count);
            for (uint i = 0; i < count; ++i)
            {
                uint length = DragQueryFileW(drop, i, null, 0);
                if (length is 0 or >= 32768) continue;
                var buffer = new char[length + 1];
                if (DragQueryFileW(drop, i, buffer, length + 1) != length) continue;
                string path = new(buffer, 0, (int)length);
                if (FilePocket.PathKey(path) is { Length: > 3 }) paths.Add(path);
            }
            return paths.ToArray();
        }
        finally { ReleaseStgMedium(ref medium); }
    }

    public void Cancel()
    {
        revision++;
        if (!hovering) return;
        hovering = false;
        try { hover(false); }
        catch (Exception) { } // Never throw through OLE or interrupt revocation.
    }

    public void Dispose()
    {
        if (!Registered) return;
        Registered = false;
        Cancel();
        try { RevokeDragDrop(handle); }
        finally { OleUninitialize(); }
    }

    [DllImport("ole32.dll")]
    private static extern int OleInitialize(nint reserved);
    [DllImport("ole32.dll")]
    private static extern void OleUninitialize();
    [DllImport("ole32.dll")]
    private static extern int RegisterDragDrop(nint handle, IFileDropTarget target);
    [DllImport("ole32.dll")]
    private static extern int RevokeDragDrop(nint handle);
    [DllImport("ole32.dll")]
    private static extern void ReleaseStgMedium(ref STGMEDIUM medium);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint DragQueryFileW(nint drop, uint index, [Out] char[]? path, uint size);
}
