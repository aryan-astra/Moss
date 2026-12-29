using System.ComponentModel;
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
        ReceiveWhileOpen();
        Check(!panel.Arrange([], Rectangle.Empty, Area, 1) && !panel.Arrange(paths, Pet, Rectangle.Empty, 1),
            "accepted an invalid pet or work area");
        Layout(panel, [paths[1]]);
        Layout(panel, paths);
        Layout(panel, [.. paths, .. Enumerable.Range(1, 20).Select(i => $@"Z:\drafts\{i}.png")]);

        var list = panel.Controls.OfType<ListBox>().Single();
        var requests = new List<(PocketAction Action, string[] Paths)>();
        panel.Requested += (action, selected) => { requests.Add((action, selected)); panel.Finish(); };
        string shared = @"Z:\" + new string('a', 160) + @"\Projects\";
        string tail = @"\" + new string('b', 160) + @"\Exports\Report.pdf";
        string[] reports = [shared + "West" + tail, shared + "Westlake" + tail, shared + "East" + tail, @"Y:\Other\Report.pdf"];
        var labels = PocketPanel.RowLabels(reports);
        var compact = PocketPanel.RowLabels([@"Z:\Docs\memo.txt", @"C:\Docs\Memo.txt", @"Y:\Other\Readme.md"], compact: true);
        Check(compact[0].Folder != compact[1].Folder && compact[2].Folder == "Other", "short labels hid matching folders");
        Check(labels[0].Folder.StartsWith(@"…\West\", StringComparison.Ordinal) &&
            labels[1].Folder.StartsWith(@"…\Westlake\", StringComparison.Ordinal) &&
            labels[2].Folder.StartsWith(@"…\East\", StringComparison.Ordinal) &&
            labels[3] == PocketPanel.Describe(reports[3]), "hid the distinguishing folder or reordered the rows");
        panel.Arrange(reports, Pet, Area, 1);
        DrawRows(list);
        Click((Button)panel.Controls["CopyAll"]!);
        Check(requests.Single().Paths.SequenceEqual(reports), "substituted display labels for transfer paths");
        requests.Clear();
        string nested = @"\\?\Z:\" + string.Concat(Enumerable.Repeat(new string('a', 199) + @"\", 160)) + leaf;
        string boundary = new string('x', 95) + "🌱" + new string('a', 512) + "🌱" + new string('y', 127);
        Check(PocketPanel.Preview(boundary) == new string('x', 95) + "…" + new string('y', 127),
            "split a surrogate pair when shortening a display path");
        Layout(panel, [nested, paths[1]]);
        Click((Button)panel.Controls["CopyAll"]!);
        Check(requests.Single().Paths[0] == nested, "shortened the transfer path during preview");
        requests.Clear();
        panel.Arrange(paths, Pet, Area, 1);
        var select = (Button)panel.Controls["SelectAll"]!;
        Check(select.AccessibleName == "Select all", "mislabelled the initial selection toggle");
        Click(select);
        Check(list.SelectedItems.Count == paths.Length, "select all skipped rows");
        Click(select);
        Check(select.AccessibleName == "Select all" && list.SelectedItems.Count == 0 &&
            !ActionButton(panel, PocketAction.Copy).Enabled &&
            !ActionButton(panel, PocketAction.Remove).Enabled &&
            !ActionButton(panel, PocketAction.SendToFolder).Enabled,
            "offered actions without a selection");
        StudioKey.Press(list, Keys.Control | Keys.A);
        Check(list.SelectedItems.Count == paths.Length && select.AccessibleName == "Deselect all",
            "Ctrl+A missed items or left an outdated selection toggle");
        StudioKey.Press(list, Keys.Escape);
        Check(list.Items.Count == 0 && requests.Count == 0 && !panel.IsDisposed,
            "Escape retained paths, dispatched an action or disposed the panel");

        foreach (var action in new[] { PocketAction.Copy, PocketAction.Remove, PocketAction.SendToFolder })
        {
            Check(panel.Arrange(paths, Pet, Area, 1), "could not reuse the panel");
            Check(list.SelectedItems.Count == 0, "a previous selection carried over to the new files");
            list.SetSelected(0, true);
            list.SetSelected(2, true);
            string[] expected = [paths[0], paths[2]];
            Check(panel.DragPaths(0).SequenceEqual(expected) && panel.DragPaths(1).SequenceEqual([paths[1]]) &&
                panel.DragPaths(2).SequenceEqual(expected) && panel.DragPaths(-1).Length == 0,
                "a drag lost the selected group or included the wrong items");
            Click(ActionButton(panel, action));
            Check(requests.Count == 1 && requests[0].Action == action && requests[0].Paths.SequenceEqual(expected),
                $"{action} lost original paths or dispatched the wrong selection");
            Check(!panel.Waiting && list.Enabled, $"{action} left a completed request disabled");
            requests.Clear();
        }

        for (int i = 0; i < paths.Length; i++)
        {
            // Exercise the real row copy hit region. Never touch the system clipboard.
            var row = list.GetItemRectangle(i);
            int at = row.Right - 20 | (row.Top + row.Height / 2) << 16;
            SendMessageW(list.Handle, 0x201, 1, at);
            SendMessageW(list.Handle, 0x202, 0, at);
            Check(requests.Single().Action == PocketAction.Copy && requests[0].Paths.SequenceEqual([paths[i]]),
                "row action copied other selected files");
            Check(list.SelectedItems.Count == 2, "copying toggled the selection");
            requests.Clear();
        }
        Click((Button)panel.Controls["CopyAll"]!);
        Check(requests.Single().Paths.SequenceEqual(paths), "Copy all omitted the unchecked row");
        requests.Clear();
        StudioKey.Press(list, Keys.Control | Keys.A);
        StudioKey.Press(list, Keys.Delete);
        Check(requests.Single().Action == PocketAction.Remove && requests.Single().Paths.SequenceEqual(paths),
            "select all and remove omitted an item");
        requests.Clear();
        panel.Arrange([paths[1]], Pet, Area, 1);
        Check(list.SelectedItems.Count == 1 && !panel.Controls.ContainsKey("Share"), "unexpected single-file actions");
        Click(ActionButton(panel, PocketAction.Copy));
        Check(requests.Count == 1 && requests[0].Paths.SequenceEqual([paths[1]]),
            "reused a previous selection for a single file");
        requests.Clear();

        foreach (var action in new[] { PocketAction.Copy, PocketAction.SendToFolder })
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

    // A parked child has a real STA window and OLE registration but cannot
    // activate over the desktop. Exercise the popup separately from the pet.
    private static void ReceiveWhileOpen()
    {
        using var panel = new PocketPanel { TopLevel = false };
        var stash = new FilePocket();
        panel.Added += extra =>
        {
            stash.Add(extra);
            panel.RefreshItems(stash.Paths, revealLast: true);
        };
        panel.Arrange(stash.Paths, new Rectangle(Area.Left + 120, Area.Top + 440, 70, 70), Area, 1.25f);
        panel.Visible = true;
        var list = panel.Controls.OfType<ListBox>().Single();
        var origin = panel.Location;
        var cache = typeof(PocketPanel).GetField("thumbnails", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var incoming = (FileDropTarget)typeof(PocketPanel).GetField("incoming",
            BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(panel)!;
        IFileDropTarget ole = incoming;
        Check(incoming.Registered && panel.Visible, "pocket did not advertise its own drop target");
        Check(panel.Controls.Cast<Control>().Where(c => c.Visible).Single().Name == "Close" &&
            panel.AccessibleDescription!.Contains("Drop files") && cache.GetValue(panel) == null,
            "empty pocket showed unusable actions or started its decoder");
        Rectangle initial = panel.Bounds;
        using (var bitmap = new Bitmap(panel.Width, panel.Height))
            panel.DrawToBitmap(bitmap, panel.ClientRectangle);
        uint effect = 3;
        var first = new DataObject(DataFormats.FileDrop, new[] { @"Z:\One\a.jpg" });
        ole.DragEnter(first, 1, origin, ref effect);
        Check(effect == 1 && stash.Count == 0, "empty drop target rejected a file or added it before release");
        ole.Drop(first, 0, origin, ref effect);
        Check(effect == 1 && list.Visible && list.SelectedIndex == 0 && stash.Count == 1 &&
            panel.Bounds == initial && ActionButton(panel, PocketAction.Copy) is { Enabled: true, Visible: true },
            "the first drop failed to reveal its actions in place");
        stash.Add([@"Z:\Two\b.txt", @"Z:\Three\c.pdf"]);
        panel.RefreshItems(stash.Paths);
        list.SetSelected(1, true);
        var previews = cache.GetValue(panel);
        var data = new DataObject(DataFormats.FileDrop, new[] { @"Z:\New\d.png", @"Z:\NEW\d.png" });
        effect = 3;
        ole.DragEnter(data, 1, origin, ref effect);
        Check(effect == 1 && stash.Count == 3, "hover imported files or allowed a move");
        ole.Drop(data, 0, origin, ref effect);
        Check(effect == 1 && stash.Count == 4 && list.Items.Count == 4 && panel.Visible &&
            list.SelectedItems.Count == 1 && list.GetSelected(1) && panel.Location == origin,
            "incoming drop moved the popup, lost a checkmark or duplicated a file");
        Check(previews != null && previews == cache.GetValue(panel), "live drop restarted all image decoders");
        var chosen = panel.DragPaths(3);
        var outgoing = PocketTransfer.ClipboardData(chosen);
        effect = 3;
        ole.DragEnter(outgoing, 1, origin, ref effect);
        ole.Drop(outgoing, 0, origin, ref effect);
        Check(effect == 1 && chosen.SequenceEqual([stash.Paths[3]]) && stash.Count == 4,
            "a copy drag did not round-trip as a file drop");
        panel.Requested += (_, _) => { };
        Click(ActionButton(panel, PocketAction.SendToFolder));
        effect = 3;
        ole.DragEnter(data, 1, origin, ref effect);
        Check(effect == 0, "a modal folder picker accepted a second drag");
        panel.Finish();
        stash.Remove(stash.Paths[0]);
        panel.RefreshItems(stash.Paths);
        Check(list.GetSelected(0) && list.SelectedItems.Count == 1, "selection was tied to the old list index");
        stash.Clear();
        panel.RefreshItems(stash.Paths);
        Check(!panel.Visible && list.Items.Count == 0 && cache.GetValue(panel) == null,
            "empty panel kept paths or previews alive");
    }

    private static void Layout(PocketPanel panel, string[] paths)
    {
        var list = panel.Controls.OfType<ListBox>().Single();
        var original = Size.Empty;
        foreach (var pet in new[] { Pet, new Rectangle(Area.Location, Pet.Size) })
        {
            foreach (float dpi in new[] { 1f, 1.25f, 1.5f, 2f, 1f })
            {
                Arrange(pet, Area, dpi);
                if (original.IsEmpty) original = panel.Size;
                Check(panel.Width <= 300 * dpi && panel.Height <= (paths.Length == 1 ? 120 : 320) * dpi,
                    $"grew beyond compact size for {paths.Length} items at {dpi}x: {panel.Size}");
                Check(Math.Abs(panel.Width - original.Width * dpi) <= 1 &&
                    Math.Abs(panel.Height - original.Height * dpi) <= 2, $"accumulated scaling at {dpi}x");
                Check(list.Height == Math.Min(paths.Length, 4) * list.ItemHeight,
                    $"showed the wrong number of rows at {dpi}x");
                Check(!panel.Bounds.IntersectsWith(pet), $"covered the pet with space beside it at {dpi}x");
            }

            var narrow = new Rectangle(1600, 32, 280, 340);
            Arrange(new(narrow.Right - Pet.Width, narrow.Bottom - Pet.Height, Pet.Width, Pet.Height), narrow, 2);
            var small = new Rectangle(-700, -500, 320, 240);
            Arrange(new(small.Location, Pet.Size), small, 2);
        }

        void Arrange(Rectangle pet, Rectangle area, float dpi)
        {
            string context = $"{paths.Length} items, {area.Size} at {dpi}x";
            Check(panel.Arrange(paths, pet, area, dpi) && !panel.Visible && area.Contains(panel.Bounds),
                $"escaped the work area for {context}");
            Check(list.Items.Cast<string>().SequenceEqual(paths) && list.SelectedItems.Count == (paths.Length == 1 ? 1 : 0),
                $"lost paths or selection for {context}");
            Check(list.Height >= list.ItemHeight && list.Height % list.ItemHeight == 0,
                $"clipped a row for {context}");
            if (paths.Length > 1) StudioKey.Press(list, Keys.Control | Keys.A);
            var active = new List<Control>();
            foreach (Control control in panel.Controls)
            {
                // Visible is always false under a hidden form. WinForms only serializes
                // Visible when the child itself is explicitly hidden.
                bool hidden = TypeDescriptor.GetProperties(control)[nameof(Control.Visible)]!.ShouldSerializeValue(control);
                bool expectedHidden = control.Name switch
                {
                    "SelectAll" or "CopyAll" => paths.Length == 1,
                    _ => false
                };
                Check(hidden == expectedHidden, $"wrong visibility of {control.Name} for {context}");
                if (hidden) continue;
                string? name = control.AccessibleName;
                Check(!string.IsNullOrWhiteSpace(name) && control.TabStop && control.Enabled,
                    $"inaccessible {control.Name} for {context}");
                Check(control.Width >= 24 && control.Height >= 24 && panel.ClientRectangle.Contains(control.Bounds),
                    $"clipped or undersized {name} for {context}");
                Check(!active.Any(other => other.Bounds.IntersectsWith(control.Bounds)),
                    $"overlapping {name} for {context}");
                active.Add(control);
            }
        }

        if (paths.Length > 1) DrawRows(list);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint SendMessageW(nint hwnd, uint msg, nint wp, nint lp);

    private static void DrawRows(ListBox list)
    {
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
