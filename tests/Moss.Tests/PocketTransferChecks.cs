using Moss.Windows;

internal static class PocketTransferChecks
{
    public static void Run()
    {
        Check(PocketTransfer.Overlaps(@"C:\Moss\Draft.txt", @"C:\moss"), "Same file");
        Check(PocketTransfer.Overlaps(@"C:\Moss", @"C:\"), "Same folder under drive root");
        Check(PocketTransfer.Overlaps(@"C:\Moss", @"C:\MOSS"), "Folder into itself");
        Check(PocketTransfer.Overlaps(@"C:\Moss", @"C:\moss\sub\folder"), "Descendant");
        Check(!PocketTransfer.Overlaps(@"C:\Moss", @"C:\Mosses"), "Similar sibling name");
        Check(!PocketTransfer.Overlaps(@"C:\Moss", @"D:\Moss"), "Different drives");
        string[] merge = [@"D:\incoming\Photos", @"C:\out\Photos\kitten.png"];
        Check(PocketTransfer.MergeOverlaps(merge, @"C:\out\Photos"), "Merge over another selected item");
        Check(!PocketTransfer.MergeOverlaps(merge, @"C:\existing\Photos"), "Let Explorer handle a normal merge");

        // Use the existing test assembly and directories as read-only inputs.
        string file = typeof(PocketTransferChecks).Assembly.Location;
        string folder = Path.GetDirectoryName(file)!;
        string parent = Path.GetDirectoryName(folder)!;
        Check(PocketTransfer.Validate([], null) != null, "Empty selection");
        Check(PocketTransfer.Validate([file, folder], null) == null, "Files and folders");
        Check(PocketTransfer.Validate([file, Path.Combine(file, "gone")], null) != null, "One missing item");
        Check(PocketTransfer.Validate([file], file) != null, "Destination is a file");
        Check(PocketTransfer.Validate([file], folder) != null, "Self copy");
        Check(PocketTransfer.Validate([parent], folder) != null, "Copy into a child");
        Check(PocketTransfer.Validate([file], parent) == null, "Available destination");

        // Build the payload in memory. Never read or replace the live clipboard.
        string[] paths = [@"C:\work\資料.txt", @"D:\camp photos"];
        var data = PocketTransfer.ClipboardData(paths);
        Check(data.TryGetData<string[]>(DataFormats.FileDrop, false, out var drop) && drop.SequenceEqual(paths),
            "Original paths in drop order");
        Check(data.TryGetData<MemoryStream>("Preferred DropEffect", false, out var effect) &&
            effect.Position == 0 && effect.ToArray().SequenceEqual(new byte[] { 1, 0, 0, 0 }), "Copy only");

        Check(PocketTransfer.Outcome(0, false) is { Success: true, Cancelled: false }, "Completed");
        Check(PocketTransfer.Outcome(0, true) is { Success: false, Cancelled: true }, "Interrupted after S_OK");
        Check(PocketTransfer.Outcome(unchecked((int)0x800704C7), false) is { Success: false, Cancelled: true },
            "Cancelled by user");
        Check(PocketTransfer.Outcome(unchecked((int)0x80070005), true) is { Success: false, Cancelled: false },
            "Access denied");
    }

    static void Check(bool ok, string detail)
    {
        if (!ok) throw new Exception($"Pocket transfer: {detail}");
    }
}
