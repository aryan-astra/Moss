using Moss.Windows;

internal static class FileDropChecks
{
    public static void Run()
    {
        const uint Copy = 1, Move = 2;
        // Register on a real layered HWND but never show it or start a desktop drag.
        using var window = new PlayTarget((_, _) => { });
        var events = new List<string>();
        var batches = new List<string[]>();
        using var target = new FileDropTarget(window.Handle, over => events.Add(over ? "enter" : "leave"),
            paths => { events.Add("drop"); batches.Add(paths); });
        Check(target.Registered, "could not register on the hidden pet");
        IFileDropTarget ole = target;

        // DataObject supplies a native CF_HDROP in memory, without using the clipboard.
        string[] paths = [@"Z:\Moss fixtures\雪 🌱.png", @"Z:\Moss fixtures\Photos"];
        var files = new DataObject(DataFormats.FileDrop, paths);
        var text = new DataObject(DataFormats.UnicodeText, paths[0]);
        Check(Enter(text) == 0 && Enter(files, Move) == 0 && Drop(files) == 0 &&
            events.Count == 0, "accepted text, a move-only drag or a drop without a valid enter");

        Check(Enter(files) == Copy && Over() == Copy && Over() == Copy && events.SequenceEqual(["enter"]),
            "did not maintain a single copy hover");
        ole.DragLeave();
        Check(Over() == 0 && Drop(files) == 0 && events.SequenceEqual(["enter", "leave"]),
            "accepted a stale drop after leaving");

        events.Clear();
        Check(Enter(files) == Copy, "could not re-enter");
        target.Cancel();
        target.Cancel();
        Check(Drop(files) == 0 && events.SequenceEqual(["enter", "leave"]),
            "cancellation leaked a drop or repeated a hover callback");

        events.Clear();
        Check(Enter(files) == Copy && Over(Move) == 0 && Drop(files) == 0 &&
            events.SequenceEqual(["enter", "leave"]), "kept hovering after losing copy permission");
        events.Clear();
        Check(Enter(files) == Copy && Drop(text) == 0 && events.SequenceEqual(["enter", "leave"]) &&
            batches.Count == 0, "received files from an invalid or cancelled drag");

        events.Clear();
        Check(Enter(files) == Copy && Drop(files) == Copy && Drop(files) == 0 &&
            events.SequenceEqual(["enter", "leave", "drop"]) && batches.Single().SequenceEqual(paths),
            "failed to deliver the original Unicode selection exactly once after clearing hover");

        events.Clear();
        Check(Enter(files) == Copy, "did not accept another drag");
        target.Dispose();
        target.Dispose();
        Check(!target.Registered && Drop(files) == 0 && Enter(files) == 0 &&
            events.SequenceEqual(["enter", "leave"]) && batches.Count == 1,
            "disposal retained hover or accepted more files");
        using var replacement = new FileDropTarget(window.Handle, _ => { }, _ => { });
        Check(replacement.Registered, "disposal left the HWND registered with OLE");

        uint Enter(DataObject data, uint effect = Copy | Move)
        {
            ole.DragEnter(data, 1, default, ref effect);
            return effect;
        }

        uint Over(uint effect = Copy | Move)
        {
            ole.DragOver(1, default, ref effect);
            return effect;
        }

        uint Drop(DataObject data)
        {
            uint effect = Copy | Move;
            ole.Drop(data, 0, default, ref effect);
            return effect;
        }

        static void Check(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException($"File drop {reason}");
        }
    }
}
