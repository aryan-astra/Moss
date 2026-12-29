using System.Reflection;
using Moss.Windows;

internal static class PocketPanelChecks
{
    private static readonly Rectangle Area = new(-2500, -1700, 1920, 1200);
    private static readonly Rectangle Pet = new(Area.Right - 80, Area.Bottom - 80, 80, 80);

    public static void Run()
    {
        // Two identical leaf names must still resolve to distinct original paths.
        const string leaf = "雪 & 🌱.png";
        string parent = @"\\?\Z:\études\" + new string('あ', 150) + @"\" + new string('b', 130);
        string[] paths = [parent + @"\" + leaf, @"Z:\drafts\" + leaf, @"Y:\Café\"];
        Check(PocketPanel.Describe(paths[0]) == (leaf, parent), "truncated the underlying Unicode path");
        Check(PocketPanel.Describe(paths[2]) == ("Café", @"Y:\"), "lost a folder name");
        Check(PocketPanel.Describe(@"Z:\") == (@"Z:\", ""), "mislabelled a drive root");

        using var panel = new PocketPanel();
        Check(!panel.Arrange([], Pet, Area, 1) && !panel.Arrange(paths, Pet, Rectangle.Empty, 1),
            "accepted an empty pocket or invalid work area");
        Layout(panel, paths);

        var list = panel.Controls.OfType<ListBox>().Single();
        var requests = new List<(PocketAction Action, string[] Paths)>();
        panel.Requested += (action, selected) => requests.Add((action, selected));
        string nested = @"\\?\Z:\" + string.Concat(Enumerable.Repeat(new string('a', 199) + @"\", 160)) + leaf;
        string boundary = new string('x', 95) + "🌱" + new string('a', 512) + "🌱" + new string('y', 127);
        Check(PocketPanel.Preview(boundary) == new string('x', 95) + "…" + new string('y', 127),
            "split a surrogate pair when shortening a display path");
        Layout(panel, [nested, paths[1]]);
        Click(ActionButton(panel, PocketAction.Copy));
        Check(requests.Single().Paths[0] == nested, "shortened the transfer path during preview");
        requests.Clear();
        panel.Arrange(paths, Pet, Area, 1);
        Click((Button)panel.Controls["SelectAll"]!);
        Check(list.SelectedItems.Count == 0 && !ActionButton(panel, PocketAction.Copy).Enabled &&
            !ActionButton(panel, PocketAction.Remove).Enabled && !ActionButton(panel, PocketAction.Share).Enabled &&
            !ActionButton(panel, PocketAction.SendToFolder).Enabled,
            "offered actions without a selection");
        StudioKey.Press(list, Keys.Control | Keys.A);
        Check(list.SelectedItems.Count == paths.Length, "Ctrl+A missed items");
        StudioKey.Press(list, Keys.Escape);
        Check(list.Items.Count == 0 && requests.Count == 0 && !panel.IsDisposed,
            "Escape retained paths, dispatched an action or disposed the panel");

        foreach (var action in new[] { PocketAction.Copy, PocketAction.Remove, PocketAction.Clear })
        {
            Check(panel.Arrange(paths, Pet, Area, 1), "could not reuse the panel");
            Check(list.SelectedItems.Count == paths.Length, "did not restore initial selection");
            list.SetSelected(1, false);
            Click(ActionButton(panel, action));
            string[] expected = action == PocketAction.Clear ? paths : [paths[0], paths[2]];
            Check(requests.Count == 1 && requests[0].Action == action && requests[0].Paths.SequenceEqual(expected),
                $"{action} lost the original paths or dispatched the wrong selection");
            Check(list.Items.Count == 0 && !panel.IsDisposed, $"{action} retained old rows or disposed the panel");
            requests.Clear();
        }

        panel.ShareEnabled = false;
        panel.Arrange([paths[1]], Pet, Area, 1);
        Check(list.SelectedItems.Count == 1 && !ActionButton(panel, PocketAction.Share).Enabled,
            "mishandled a single file on a system without Share");
        Click(ActionButton(panel, PocketAction.Copy));
        Check(requests.Count == 1 && requests[0].Paths.SequenceEqual([paths[1]]),
            "reused a previous selection for a single file");
        requests.Clear();

        foreach (var action in new[] { PocketAction.Share, PocketAction.SendToFolder })
        {
            // No application handlers are installed, so these requests never open system dialogs.
            using var picker = new PocketPanel();
            picker.Requested += (command, selected) => requests.Add((command, selected));
            picker.Arrange(paths, Pet, Area, 1);
            var items = picker.Controls.OfType<ListBox>().Single();
            items.ClearSelected();
            items.SetSelected(1, true);
            Click(ActionButton(picker, action));
            Check(!items.Enabled && !picker.Controls.OfType<Button>().Any(b => b.Enabled),
                $"{action} allowed further edits while waiting for its owner");
            Check(requests.Count == 1 && requests[0].Action == action && requests[0].Paths.SequenceEqual([paths[1]]),
                $"{action} did not request exactly the selected file");
            requests.Clear();
        }
    }

    private static void Layout(PocketPanel panel, string[] paths)
    {
        int originalWidth = 0;
        foreach (float dpi in new[] { 1f, 1.25f, 2f, 1f })
        {
            Check(panel.Arrange(paths, Pet, Area, dpi) && !panel.Visible && Area.Contains(panel.Bounds),
                $"escaped the work area at {dpi}x");
            if (originalWidth == 0) originalWidth = panel.Width;
            Check(Math.Abs(panel.Width - originalWidth * dpi) <= 1, $"accumulated scaling at {dpi}x");
        }

        var small = new Rectangle(-700, -500, 320, 240);
        var edge = new Rectangle(small.Location, Pet.Size);
        Check(panel.Arrange(paths, edge, small, 2) && small.Contains(panel.Bounds), "overflowed a small display");
        var list = panel.Controls.OfType<ListBox>().Single();
        Check(list.Items.Cast<string>().SequenceEqual(paths), "shortened the paths stored in the list");
        foreach (Control control in panel.Controls)
            Check(control.Width > 0 && control.Height > 0 && panel.ClientRectangle.Contains(control.Bounds),
                $"clipped {control.Name} on a small display");
        // A hidden native list can skip owner-draw notifications during DrawToBitmap.
        // Render both names with identical state. Only their parent paths should differ.
        var draw = typeof(ListBox).GetMethod("OnDrawItem", BindingFlags.Instance | BindingFlags.NonPublic)!
            .CreateDelegate<Action<DrawItemEventArgs>>(list);
        var row = new Rectangle(0, 0, list.ClientSize.Width, list.ItemHeight);
        using var first = new Bitmap(row.Width, row.Height);
        using var second = new Bitmap(row.Width, row.Height);
        using (var graphics = Graphics.FromImage(first))
            draw(new(graphics, list.Font, row, 0, DrawItemState.Selected));
        using (var graphics = Graphics.FromImage(second))
            draw(new(graphics, list.Font, row, 1, DrawItemState.Selected));
        for (int y = 0; y < row.Height; y++)
        for (int x = 0; x < row.Width; x++)
            if (first.GetPixel(x, y) != second.GetPixel(x, y)) return;
        throw new InvalidOperationException("Pocket rows with distinct parent paths rendered identically");
    }

    private static Button ActionButton(PocketPanel panel, PocketAction action) =>
        (Button)panel.Controls[action.ToString()]!;

    private static void Click(Button button)
    {
        // PerformClick requires a visible parent. Invoke the enabled control's click handler directly.
        Check(button.Enabled, $"disabled {button.Name} with a valid selection");
        typeof(Button).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(button, [EventArgs.Empty]);
    }

    private static void Check(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException($"Pocket panel {reason}");
    }
}
