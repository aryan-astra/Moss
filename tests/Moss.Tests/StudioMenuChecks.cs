using Moss.Core;
using Moss.Windows;

internal static class StudioMenuChecks
{
    public static void Run()
    {
        Actions();
        Rows();
    }

    private static void Actions()
    {
        var choices = new List<Act?>();
        using var picker = new ActionPicker(choices.Add);
        var menu = picker.Menu;
        var roots = menu.Items.OfType<ToolStripMenuItem>().ToArray();
        Check(roots.Select(row => row.Text).SequenceEqual(
            ["Rest", "Move", "Expressions", "Paws", "Play", "Petting", "Work along"]) &&
            menu.Items[6] is ToolStripSeparator && roots[^1].ShortcutKeyDisplayString == "Preview only",
            "Action groups or the separate keyboard preview changed");
        var groups = roots[..^1];
        var commands = groups.SelectMany(group => group.DropDownItems.OfType<ToolStripMenuItem>())
            .Append(roots[^1]).ToArray();
        Check(groups.All(group => group.HasDropDownItems && group.DropDown.Renderer == menu.Renderer),
            "Action submenu is empty or lost the shared menu style");
        Check(choices.Count == 0 && commands[0].Text == "Idle" && commands[0].Checked,
            "Creating the picker should mark Idle without playing it");

        // WinForms normally suppresses shortcut text on submenu parents. Changing
        // only the active child should also change the summary beside its group.
        using var idle = Paint(menu);
        foreach (var command in commands)
        {
            command.PerformClick();
            CheckSelection(command);
            if (command == commands[1] && !StudioArt.HighContrast)
            {
                using var sit = Paint(menu);
                var row = groups[0].Bounds;
                Check(Enumerable.Range(row.Top, row.Height).Any(y =>
                    Enumerable.Range(row.Width / 2, row.Width / 3).Any(x =>
                        idle.GetPixel(x, y) != sit.GetPixel(x, y))), "Rest did not paint its current action");
            }
        }
        var order = choices.ToArray();
        Check(order.Length == commands.Length && order.Length == Enum.GetValues<Act>().Length + 1 &&
            order.Distinct().Count() == order.Length && order[^1] is null && order[^2] == Act.Dizzy,
            "Action menu omitted or duplicated a preview");

        // From Work along, cross both wrap points and every group boundary.
        int index = order.Length - 1;
        foreach (int step in new[] { 1, -1 })
        for (int i = 0; i < order.Length; i++)
        {
            index = (index + step + order.Length) % order.Length;
            choices.Clear();
            StudioKey.Press(picker, step > 0 ? Keys.Down : Keys.Up);
            Check(choices.SequenceEqual([order[index]]), $"Arrow navigation missed {commands[index].Text}");
            CheckSelection(commands[index]);
        }

        void CheckSelection(ToolStripMenuItem selected)
        {
            Check(commands.Where(item => item.Checked).SequenceEqual([selected]) && picker.Text == selected.Text &&
                groups.All(group => group == selected.OwnerItem
                    ? group.Checked && group.ShortcutKeyDisplayString == selected.Text &&
                      group.AccessibleName?.Contains(picker.Text) == true
                    : !group.Checked && string.IsNullOrEmpty(group.ShortcutKeyDisplayString)),
                $"Action menu kept the wrong checks or summary for {selected.Text}");
        }
    }

    private static void Rows()
    {
        using var menu = new ContextMenuStrip { ShowCheckMargin = true, ShowImageMargin = false };
        var item = new ToolStripMenuItem("Play on desktop") { Checked = true, ShortcutKeyDisplayString = "Ctrl+P" };
        var disabled = new ToolStripMenuItem("Unavailable") { Enabled = false };
        menu.Items.AddRange(new ToolStripItem[] { item, new ToolStripSeparator(), disabled });
        StudioMenu.Style(menu);
        using var large = new Font(menu.Font.FontFamily, menu.Font.SizeInPoints * 1.5f);
        foreach (var font in new[] { menu.Font, large })
        {
            menu.Font = font;
            item.Select();
            using var image = Paint(menu);
            Check(menu.ClientRectangle.Contains(disabled.Bounds) && disabled.Bounds.Top > item.Bounds.Bottom &&
                item.Height >= font.Height + (StudioArt.HighContrast ? 0 : menu.LogicalToDeviceUnits(6)) &&
                item.Width >= TextRenderer.MeasureText(item.Text + " Ctrl+P", font).Width,
                $"Menu clipped a label, shortcut or row at {font.SizeInPoints}pt");
            if (StudioArt.HighContrast) continue;
            Check(Contains(item.Bounds, StudioArt.Mint) &&
                Contains(new Rectangle(item.Bounds.Location, new Size(menu.LogicalToDeviceUnits(24), item.Height)), StudioArt.Pine),
                "Selected menu item lost its highlight or check mark");
            int middle = item.Bounds.Left + item.Width / 2;
            Check(Enumerable.Range(item.Bounds.Top, menu.LogicalToDeviceUnits(3))
                .Any(y => image.GetPixel(middle, y).R < 120), "Selected menu item lost its focus outline");
            Check(!Contains(disabled.Bounds, StudioArt.Mint) && Contains(disabled.Bounds, StudioArt.Muted),
                "Disabled menu command lost its muted label or showed a highlight");

            bool Contains(Rectangle row, Color color)
            {
                for (int y = row.Top; y < row.Bottom; y++)
                for (int x = row.Left; x < row.Right; x++)
                    if (image.GetPixel(x, y).ToArgb() == color.ToArgb()) return true;
                return false;
            }
        }
    }

    private static Bitmap Paint(ContextMenuStrip menu)
    {
        menu.PerformLayout();
        var bitmap = new Bitmap(menu.Width, menu.Height);
        menu.DrawToBitmap(bitmap, menu.ClientRectangle);
        return bitmap;
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
}
