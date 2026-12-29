using System.Runtime.InteropServices;

namespace Moss.Windows;

// The COM callable wrapper requires a public callback interface.
[ComVisible(true), Guid("146C3C17-F12E-4E22-8C27-F894B9B79C69"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IEditChanged
{
    void HandleAutomationEvent(nint sender, int eventId);
}

// These are the complete set of UIA properties requested by work-along.
// The read-only flag describes editability. Never request the value itself.
internal enum EditProperty
{
    RuntimeId = 30000, Bounds = 30001, Process = 30002, ControlType = 30003,
    Focused = 30008, Enabled = 30010, Password = 30019, Offscreen = 30022,
    HasTextPattern = 30040, ReadOnly = 30046
}

internal sealed class EditAutomation : IEditProbe
{
    const int TextChanged = 20015, ElementOnly = 1;
    IClient? client;
    ICache? cache;
    IElement? subscribed;
    Signal? signal;
    int[]? identity;
    long token;

    internal static bool Eligible(Func<EditProperty, bool, object?> read, int process, Rectangle client,
        out Rectangle bounds)
    {
        const int ComboBox = 50003, Edit = 50004, Document = 50030;
        bounds = Rectangle.Empty;
        // RichEdit omits IsOffscreen. Only that flag can use UIA's default,
        // backed by an independent check against the foreground client.
        // In particular, never default IsPassword or Value.IsReadOnly.
        object? Get(EditProperty property) => read(property, property != EditProperty.Offscreen);
        if (client.Width <= 0 || client.Height <= 0 ||
            Get(EditProperty.Process) is not int pid || pid != process ||
            Get(EditProperty.ControlType) is not (Edit or Document or ComboBox) ||
            Get(EditProperty.Password) is not false || Get(EditProperty.ReadOnly) is not false ||
            Get(EditProperty.Focused) is not true || Get(EditProperty.Enabled) is not true ||
            Get(EditProperty.Offscreen) is not false || Get(EditProperty.HasTextPattern) is not true ||
            Get(EditProperty.Bounds) is not double[] { Length: 4 } rect ||
            !(Math.Abs(rect[0]) < 1e7 && Math.Abs(rect[1]) < 1e7 &&
              rect[2] is >= 1 and < 1e7 && rect[3] is >= 1 and < 1e7)) return false;
        bounds = Rectangle.Intersect(client, Rectangle.FromLTRB((int)Math.Floor(rect[0]), (int)Math.Floor(rect[1]),
            (int)Math.Ceiling(rect[0] + rect[2]), (int)Math.Ceiling(rect[1] + rect[3])));
        return bounds.Width > 0 && bounds.Height > 0;
    }

    public EditReport Read(EditWindow target)
    {
        IElement? element = null;
        try
        {
            // Only consume notifications that precede this validation. A
            // focus switch within one browser HWND can change protection.
            long change = signal?.Latest ?? 0;
            if (EditWindow.Current(out _) != target) return Reject();
            if (client == null)
            {
                var instance = (IClient)new Client();
                instance.SetConnectionTimeout(180);
                instance.SetTransactionTimeout(180);
                client = instance;
            }
            if (cache == null)
            {
                var request = client.CreateCacheRequest();
                foreach (var property in Enum.GetValues<EditProperty>()) request.AddProperty(property);
                cache = request;
            }
            element = client.GetFocusedElementBuildCache(cache);
            if (element == null || !Eligible(element.GetCachedPropertyValueEx, target.Process,
                    PointerDisplay.Client(target.Foreground), out var bounds) ||
                element.GetCachedPropertyValueEx(EditProperty.RuntimeId, true) is not int[] { Length: > 0 } id ||
                EditWindow.Current(out _) != target) return Reject();
            if (!id.AsSpan().SequenceEqual(identity))
            {
                Reset();
                var next = new Signal();
                client.AddAutomationEventHandler(TextChanged, element, ElementOnly, 0, next);
                subscribed = element;
                element = null;
                identity = id;
                signal = next;
                token++;
                change = 0;
            }
            return new(token, bounds, change);
        }
        catch (Exception)
        {
            // Providers can disconnect, time out or supply malformed variants.
            // No provider exception or diagnostic payload leaves this worker.
            return Reject();
        }
        finally
        {
            if (element != null) Marshal.ReleaseComObject(element);
        }
    }

    EditReport Reject()
    {
        Reset();
        return default;
    }

    public void Reset()
    {
        if (subscribed == null) return;
        try { client!.RemoveAutomationEventHandler(TextChanged, subscribed, signal!); }
        catch (COMException) { } // The old provider may already have gone away.
        Marshal.ReleaseComObject(subscribed);
        subscribed = null;
        signal = null;
        identity = null;
    }

    public void Dispose()
    {
        Reset();
        if (cache != null) Marshal.ReleaseComObject(cache);
        if (client != null) Marshal.ReleaseComObject(client);
    }

    // A fresh sink per subscription isolates late events. No provider object
    // crosses threads or enters managed code through the callback.
    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    internal sealed class Signal : IEditChanged
    {
        long latest;
        public long Latest => Interlocked.Read(ref latest);
        public void HandleAutomationEvent(nint sender, int eventId)
        {
            if (eventId == TextChanged) Interlocked.Exchange(ref latest, Environment.TickCount64);
        }
    }

    // Minimal UIAutomationClient.h declarations. Numbered placeholders keep
    // unused vtable slots private to this adapter, without a WPF dependency.
    [ComImport, Guid("E22AD333-B25F-460C-83D0-0581107395C9")]
    class Client { }

    [ComImport, Guid("34723AFF-0C9D-49D0-9896-7AB52DF8CD8A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IClient
    {
        void Slot03(); void Slot04(); void Slot05(); void Slot06(); void Slot07();
        void Slot08(); void Slot09(); void Slot10(); void Slot11();
        IElement GetFocusedElementBuildCache(ICache cache);
        void Slot13(); void Slot14(); void Slot15(); void Slot16(); void Slot17(); void Slot18(); void Slot19();
        ICache CreateCacheRequest();
        void Slot21(); void Slot22(); void Slot23(); void Slot24(); void Slot25(); void Slot26();
        void Slot27(); void Slot28(); void Slot29(); void Slot30(); void Slot31();
        void AddAutomationEventHandler(int id, IElement element, int scope, nint cache, IEditChanged sink);
        void RemoveAutomationEventHandler(int id, IElement element, IEditChanged sink);
        void Slot34(); void Slot35(); void Slot36(); void Slot37(); void Slot38(); void Slot39();
        void Slot40(); void Slot41(); void Slot42(); void Slot43(); void Slot44(); void Slot45();
        void Slot46(); void Slot47(); void Slot48(); void Slot49(); void Slot50(); void Slot51();
        void Slot52(); void Slot53(); void Slot54(); void Slot55(); void Slot56(); void Slot57();
        void Slot58(); void Slot59(); void Slot60();
        void SetConnectionTimeout(uint milliseconds);
        void Slot62();
        void SetTransactionTimeout(uint milliseconds);
    }

    [ComImport, Guid("B32A92B5-BC25-4078-9C08-D7EE95C48E03"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICache
    {
        void AddProperty(EditProperty property);
    }

    [ComImport, Guid("D22108AA-8AC5-49A5-837B-37BBB3D7591E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IElement
    {
        void Slot03(); void Slot04(); void Slot05(); void Slot06(); void Slot07();
        void Slot08(); void Slot09(); void Slot10(); void Slot11(); void Slot12();
        [return: MarshalAs(UnmanagedType.Struct)]
        object? GetCachedPropertyValueEx(EditProperty property, [MarshalAs(UnmanagedType.Bool)] bool ignoreDefault);
    }
}
