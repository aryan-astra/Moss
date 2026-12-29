using System.Drawing.Drawing2D;
using static Moss.Windows.StudioArt;

namespace Moss.Windows;

internal enum PocketAction { Copy, SendToFolder, Remove }

internal sealed partial class PocketPanel : Form
{
    private const int PanelWidth = 292, Header = 42, RowHeight = 56, SingleHeight = 66;
    internal const int CornerRadius = 14;
    private readonly PocketBadge badge = new();
    private readonly System.Windows.Forms.Timer fade = new() { Interval = 15 };
    private readonly ToolTip tips = new() { InitialDelay = 450, ReshowDelay = 90, ShowAlways = true };
    private readonly PocketList files;
    private readonly PocketButton select = new("SelectAll", Symbol.Select);
    private readonly PocketButton all = new("CopyAll", Symbol.All) { Primary = true };
    private readonly PocketButton copy = new(nameof(PocketAction.Copy), Symbol.Copy);
    private readonly PocketButton folder = new(nameof(PocketAction.SendToFolder), Symbol.Folder);
    private readonly PocketButton remove = new(nameof(PocketAction.Remove), Symbol.Remove);
    private readonly PocketButton close = new("Close", Symbol.Close);
    private PocketThumbnails? thumbnails;
    private PocketShadow? shadow;
    private FileDropTarget? incoming;
    private string[] paths = [];
    private (string Name, string Folder)[] labels = [];
    private float scale = 1;
    private long opened;
    private bool waiting, changing, dragging, dropping;
    private IReadOnlyList<string>? pending;
    private Rectangle work;
    private int restingY, travel;

    internal event Action<PocketAction, string[]>? Requested;
    internal event Action<string[]>? Added;
    internal event Action? Sent;
    internal event Action<string>? Failed;
    internal bool Waiting => waiting;
    private bool Many => paths.Length > 1;
    private int Px(int n) => (int)MathF.Round(n * scale);

    internal PocketPanel()
    {
        Text = AccessibleName = "File pocket";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Paper;
        ShowInTaskbar = false;
        TopMost = DoubleBuffered = true;
        files = new(this)
        {
            AccessibleName = "Files and folders", Name = "Items", BorderStyle = BorderStyle.None,
            DrawMode = DrawMode.OwnerDrawFixed, IntegralHeight = false, Cursor = Cursors.Hand,
            BackColor = Paper, ForeColor = Ink
        };
        Controls.AddRange([files, select, copy, all, folder, remove, close]);
        files.DrawItem += DrawFile;
        files.SelectedIndexChanged += (_, _) => { if (!changing) UpdateSelection(); };
        select.Click += (_, _) => SelectFiles(files.SelectedItems.Count != paths.Length);
        close.Click += (_, _) => Dismiss();
        copy.Click += (_, _) => Request(PocketAction.Copy);
        folder.Click += (_, _) => Request(PocketAction.SendToFolder);
        remove.Click += (_, _) => Request(PocketAction.Remove);
        all.Click += (_, _) => Request(PocketAction.Copy, paths);
        Explain(close, "Close pocket", "Close pocket  (Esc)");
        Explain(all, "Copy all", "Copy all files and folders");
        Explain(folder, "Copy to folder", "Copy to folder…");
        Explain(remove, "Remove from pocket", "Remove from pocket  (Delete). Originals stay in place.");
        fade.Tick += (_, _) =>
        {
            double t = Math.Clamp((Environment.TickCount64 - opened) / 145d, 0, 1);
            double remaining = Math.Pow(1 - t, 3);
            Top = restingY + (int)Math.Round(travel * remaining);
            Opacity = 1 - .66 * remaining;
            UpdateShadow();
            if (t >= 1) fade.Stop();
        };
    }

    private void Explain(Button button, string name, string tip)
    {
        button.AccessibleName = name;
        button.AccessibleDescription = tip;
        tips.SetToolTip(button, tip);
    }

    internal void Present(IReadOnlyList<string> items, Rectangle pet, Rectangle area, float dpi, bool reducedMotion)
    {
        if (waiting || dragging) return;
        if (!Arrange(items, pet, area, dpi)) { Dismiss(); return; }
        bool animate = !Visible && !reducedMotion && !HighContrast && SystemInformation.IsMenuAnimationEnabled;
        restingY = Top;
        int shift = Px(6);
        travel = area.Bottom - Bottom >= shift ? shift : -Math.Min(shift, Top - area.Top);
        Opacity = animate ? .34 : 1;
        if (animate) Top += travel;
        if (!Visible) Show();
        Activate();
        UpdateShadow();
        if (paths.Length == 0) close.Focus();
        else files.Focus();
        if (animate)
        {
            opened = Environment.TickCount64;
            fade.Start();
        }
    }

    // Keep the open panel stationary as the pet circles the file list.
    internal void RefreshItems(IReadOnlyList<string> items, bool revealLast = false)
    {
        if (!Visible || waiting) return;
        if (dragging)
        {
            pending = items;
            return;
        }
        if (items.Count == 0) { Dismiss(); return; }
        bool firstDrop = paths.Length == 0;
        var checkedPaths = Many ? files.SelectedItems.Cast<string>().ToHashSet(StringComparer.OrdinalIgnoreCase) : null;
        int first = Math.Max(0, files.TopIndex);
        if (!Arrange(items, Bounds, work, scale, stationary: true)) { Dismiss(); return; }
        Opacity = 1;
        UpdateShadow();
        if (Many && checkedPaths is { Count: > 0 })
        {
            changing = true;
            for (int i = 0; i < paths.Length; i++)
                if (checkedPaths.Contains(paths[i])) SendMessageW(files.Handle, 0x0185, 1, i);
            // Refresh the managed selection once after batching native changes.
            files.SetSelected(0, checkedPaths.Contains(paths[0]));
            changing = false;
            UpdateSelection();
        }
        files.TopIndex = revealLast ? paths.Length - 1 : Math.Min(first, paths.Length - 1);
        if (firstDrop && ContainsFocus) files.Focus();
    }

    internal bool Arrange(IReadOnlyList<string> items, Rectangle pet, Rectangle area, float dpi, bool stationary = false)
    {
        if (pet.Width <= 0 || pet.Height <= 0 || area.Width <= 0 || area.Height <= 0)
            return false;
        fade.Stop();
        bool empty = items.Count == 0, many = items.Count > 1;
        int rowHeight = many ? RowHeight : SingleHeight, footer = many ? 46 : 8;
        scale = Math.Min(float.IsFinite(dpi) && dpi > 0 ? dpi : 1,
            Math.Min(area.Width / (float)PanelWidth, area.Height / (float)(Header + rowHeight + footer)));
        work = area;
        int row = Math.Clamp(Px(rowHeight), 1, 255);
        // Reserve one row for the empty drop target. The first file can
        // replace it without moving or resizing the pocket under the cursor.
        int rows = Math.Clamp((area.Height - Px(Header) - Px(footer)) / row, 1, Math.Clamp(items.Count, 1, 4));
        int bottom = Px(Header) + rows * row;
        int w = Math.Max(1, Px(PanelWidth)), h = Math.Min(area.Height, bottom + Px(footer));
        int left = pet.Left - area.Left, right = area.Right - pet.Right, gap = Px(8);
        bool alongside = Math.Max(left, right) >= w + gap;
        int x = alongside ? right >= left ? pet.Right + gap : pet.Left - gap - w : pet.Left + (pet.Width - w) / 2;
        int y = alongside ? pet.Bottom - h : area.Bottom - pet.Bottom >= pet.Top - area.Top
            ? pet.Bottom + gap : pet.Top - gap - h;
        if (stationary) (x, y) = (Left, Top);
        SuspendLayout();
        changing = true;
        files.BeginUpdate();
        try
        {
            Bounds = new(Math.Clamp(x, area.Left, area.Right - w), Math.Clamp(y, area.Top, area.Bottom - h), w, h);
            using var outline = RoundPath(ClientRectangle, CornerRadius * scale);
            Region = new Region(outline);
            // Keep unchanged visible images on a live drop. DrawFile evicts
            // rows that leave the viewport and refreshes changed pixel sizes.
            ClearRows(keepPreviews: stationary);
            paths = items.ToArray();
            labels = RowLabels(paths, compact: true);
            AccessibleDescription = empty
                ? "Empty pocket. Drop files or folders here."
                : "Temporary files and folders. Drag to copy. Removing an item leaves the original in place.";
            files.Visible = copy.Visible = folder.Visible = remove.Visible = !empty;
            if (!empty) thumbnails ??= new(files.Invalidate);
            files.SelectionMode = many ? SelectionMode.MultiSimple : SelectionMode.One;
            files.SetBounds(Px(8), Px(Header), w - Px(many ? 16 : 62), rows * row);
            files.ItemHeight = row;
            files.AccessibleDescription = many
                ? "Space selects a file. Ctrl+A selects all. Ctrl+C copies the selection. Ctrl+Shift+C copies the focused file."
                : "Ctrl+C copies the file. Drag to copy it to another app.";
            close.Place(scale, Px(254), Px(6), 30, 30);
            select.Visible = all.Visible = many;
            select.Place(scale, Px(10), bottom + Px(6), 138, 32);
            all.Place(scale, Px(157), Px(6), 88, 30);
            copy.Primary = !many;
            if (many)
            {
                copy.Place(scale, Px(170), bottom + Px(6), 34, 32);
                folder.Place(scale, Px(209), bottom + Px(6), 34, 32);
                remove.Place(scale, Px(248), bottom + Px(6), 34, 32);
            }
            else
            {
                copy.Place(scale, Px(244), Px(57), 36, 36);
                folder.Place(scale, Px(178), Px(6), 32, 30);
                remove.Place(scale, Px(213), Px(6), 32, 30);
            }
            Explain(copy, many ? "Copy selection" : "Copy file", many ? "Copy selection  (Ctrl+C)" : "Copy  (Ctrl+C)");
            if (!empty)
            {
                files.Items.AddRange(paths);
                if (!many) files.SetSelected(0, true);
                files.TopIndex = 0;
            }
        }
        finally
        {
            changing = false;
            files.EndUpdate();
            ResumeLayout();
        }
        UpdateSelection();
        Invalidate(true);
        return true;
    }

    private void SelectFiles(bool choose)
    {
        if (files.Items.Count == 0) return;
        if (Many) SendMessageW(files.Handle, 0x0185, choose ? 1 : 0, -1); // LB_SETSEL
        files.SetSelected(0, choose);
    }

    private void UpdateSelection()
    {
        int count = files.SelectedItems.Count;
        if (Many)
        {
            select.CheckedAll = count == paths.Length;
            select.Partial = count > 0 && !select.CheckedAll;
            select.Text = count == 0 ? "Select all" : $"{count} of {paths.Length} selected";
            string title = select.CheckedAll ? "Deselect all" : "Select all";
            Explain(select, title, title + "  (Ctrl+A)");
            select.Invalidate();
        }
        copy.Enabled = folder.Enabled = remove.Enabled = count > 0;
    }

    internal string[] DragPaths(int row)
    {
        if ((uint)row >= paths.Length) return [];
        return Many && files.GetSelected(row) && files.SelectedItems.Count > 1
            ? files.SelectedItems.Cast<string>().ToArray() : [paths[row]];
    }

    private void DragFrom(int row)
    {
        if (waiting || dragging) return;
        string[] selected = DragPaths(row);
        if (selected.Length == 0) return;
        dragging = true;
        try
        {
            if (files.DoDragDrop(PocketTransfer.ClipboardData(selected), DragDropEffects.Copy) == DragDropEffects.Copy)
                Sent?.Invoke();
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.ExternalException or InvalidOperationException)
        {
            Failed?.Invoke("Moss couldn’t start the drag. The files are still in your pocket.");
        }
        finally
        {
            dragging = false;
            if (pending != null)
            {
                var next = pending;
                pending = null;
                RefreshItems(next, revealLast: true);
            }
        }
    }

    private void CopyRow(int index)
    {
        if ((uint)index < paths.Length) Request(PocketAction.Copy, [paths[index]]);
    }

    private void Request(PocketAction action, string[]? selected = null)
    {
        if (waiting || dragging || Requested == null) return;
        selected ??= files.SelectedItems.Cast<string>().ToArray();
        if (selected.Length == 0) return;
        waiting = true;
        incoming?.Cancel();
        foreach (Control child in Controls) child.Enabled = false;
        Invalidate();
        Requested(action, selected);
    }

    internal void Finish()
    {
        if (!waiting) return;
        waiting = false;
        foreach (Control child in Controls) child.Enabled = true;
        UpdateSelection();
        Invalidate();
    }

    private void Dismiss()
    {
        if (waiting || dragging) return;
        if (Visible) Hide();
        else ClearRows();
    }

    private void ClearRows(bool keepPreviews = false)
    {
        files.Cancel();
        if (!keepPreviews)
        {
            thumbnails?.Dispose();
            thumbnails = null;
        }
        pending = null;
        paths = [];
        labels = [];
        files.Items.Clear();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        incoming = new FileDropTarget(Handle, active =>
        {
            dropping = active;
            Invalidate();
        }, items => Added?.Invoke(items), () => Visible && !dragging && !waiting);
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        shadow?.Hide();
        incoming?.Dispose();
        incoming = null;
        base.OnHandleDestroyed(e);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        e.Cancel = true;
        base.OnDpiChanged(e);
    }

    private void UpdateShadow()
    {
        if (!TopLevel || !Visible || HighContrast || !IsHandleCreated)
        {
            shadow?.Hide();
            return;
        }
        try
        {
            (shadow ??= new()).ShowBehind(Handle, Bounds, scale, (byte)Math.Round(255 * Opacity));
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // A failed decorative layer must leave the native file list usable.
            shadow?.Hide();
        }
    }

    protected override void OnSystemColorsChanged(EventArgs e)
    {
        base.OnSystemColorsChanged(e);
        UpdateShadow();
    }

    protected override void OnLocationChanged(EventArgs e)
    {
        base.OnLocationChanged(e);
        // Windows can move the panel when a display or work area changes.
        // Layout and fade steps already sync after setting both position and opacity.
        if (Visible && !changing && !fade.Enabled) UpdateShadow();
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        shadow?.PlaceBehind(Handle);
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible) return;
        shadow?.Hide();
        fade.Stop();
        incoming?.Cancel();
        Finish();
        ClearRows();
    }

    // Explorer must be able to take focus while the user starts an incoming
    // drag. Leave the small window available until closed or an action ends.
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Dismiss();
        }
        base.OnFormClosing(e);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (waiting || dragging) return base.ProcessCmdKey(ref msg, keyData);
        if (keyData == Keys.Escape) Dismiss();
        else if (paths.Length == 0) return base.ProcessCmdKey(ref msg, keyData);
        else if (keyData == (Keys.Control | Keys.A)) SelectFiles(true);
        else if (keyData == (Keys.Control | Keys.Shift | Keys.C)) CopyRow(files.Current);
        else if (keyData == (Keys.Control | Keys.C))
        {
            if (files.SelectedItems.Count == 0) CopyRow(files.Current);
            else Request(PocketAction.Copy);
        }
        else if (keyData == Keys.Delete) Request(PocketAction.Remove);
        else return base.ProcessCmdKey(ref msg, keyData);
        return true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        float h = ClientSize.Height / scale;
        g.Clear(Paper);
        Prepare(g, ClientSize, PanelWidth, (int)MathF.Round(h));
        Round(g, new(.65f, .65f, PanelWidth - 1.3f, h - 1.3f), 13.5f, Paper,
            dropping || HighContrast ? Pine : Color.FromArgb(164, 186, 172), dropping ? 3 : 1.2f);

        var state = g.Save();
        g.TranslateTransform(4, 2);
        g.ScaleTransform(.8f, .8f);
        badge.Draw(g, paths.Length, new(1, 0, dropping ? 1 : 0, 0, 0), true);
        g.Restore(state);
        Label(g, dropping ? "Add to pocket" : waiting ? "Working…" : "File pocket",
            new(43, 0, 113, Header), Pine, 15, Face.Title);
        using var rule = new Pen(Line, 1);
        g.DrawLine(rule, 249, 12, 249, 30);
        if (paths.Length == 0)
        {
            Round(g, new(10, Header, PanelWidth - 20, h - Header - 10), 9,
                dropping ? Mint : Sage, dropping || HighContrast ? Pine : Line);
            float mid = (Header + h - 10) / 2;
            Glyph(g, Symbol.Drop, 48, mid, Pine);
            Label(g, dropping ? "Release to add to pocket" : "Drop files or folders here",
                new(68, mid - 14, 206, 28), Pine, 13, Face.Strong);
        }
        if (Many) g.DrawLine(rule, 14, h - 45, PanelWidth - 14, h - 45);
    }

    internal static (string Name, string Folder) Describe(string path)
    {
        string clean = Path.TrimEndingDirectorySeparator(path);
        string name = Path.GetFileName(clean);
        return (name.Length > 0 ? name : clean, Path.GetDirectoryName(clean) ?? "");
    }

    // When several rows share a filename and parent name, a middle
    // ellipsis can hide the only difference. Skip the common directories
    // before shortening previews. Keep the original paths in the list.
    internal static (string Name, string Folder)[] RowLabels(IReadOnlyList<string> paths, bool compact = false)
    {
        var rows = paths.Select(Describe).ToArray();
        var groups = Enumerable.Range(0, rows.Length).GroupBy(
            i => Path.Combine(Path.GetFileName(rows[i].Folder), rows[i].Name), StringComparer.OrdinalIgnoreCase);
        foreach (var group in groups)
        {
            if (group.Count() < 2)
            {
                int index = group.First();
                if (compact && Path.GetFileName(rows[index].Folder) is { Length: > 0 } parent)
                    rows[index].Folder = parent;
                continue;
            }
            string first = rows[group.First()].Folder;
            int shared = first.Length;
            foreach (int i in group.Skip(1))
            {
                string folder = rows[i].Folder;
                int length = 0;
                while (length < shared && length < folder.Length &&
                    char.ToUpperInvariant(first[length]) == char.ToUpperInvariant(folder[length])) length++;
                shared = length;
            }
            int start = shared == 0 ? -1 : first.LastIndexOf('\\', shared - 1);
            if (start <= 2) continue;
            foreach (int i in group) rows[i].Folder = "…" + rows[i].Folder[start..];
        }
        for (int i = 0; i < rows.Length; i++)
            rows[i] = (Preview(rows[i].Name), Preview(rows[i].Folder));
        return rows;
    }

    // GDI+ can fail inside EllipsisPath on long Win32 paths. Bound both
    // UI previews before measurement. Keep the exact original for actions.
    internal static string Preview(string text)
    {
        if (text.Length <= 256) return text;
        int prefix = char.IsHighSurrogate(text[95]) ? 95 : 96;
        int suffix = char.IsLowSurrogate(text[^128]) ? 127 : 128;
        return string.Concat(text.AsSpan(0, prefix), "…", text.AsSpan(^suffix));
    }

    private void DrawFile(object? sender, DrawItemEventArgs e)
    {
        if (changing || e.Index < 0 || e.Index >= paths.Length || e.Bounds.Width <= 0 || e.Bounds.Height <= 0) return;
        var g = e.Graphics;
        var state = g.Save();
        g.TranslateTransform(e.Bounds.X, e.Bounds.Y);
        int w = (int)MathF.Round(e.Bounds.Width / scale);
        int h = Many ? RowHeight : SingleHeight;
        Prepare(g, e.Bounds.Size, w, h);
        bool picked = Many && (e.State & DrawItemState.Selected) != 0;
        bool focus = (e.State & DrawItemState.Focus) != 0 && (e.State & DrawItemState.NoFocusRect) == 0;
        using var paper = new SolidBrush(Paper);
        g.FillRectangle(paper, 0, 0, w, h);
        if (picked || focus) Round(g, new(1, 1, w - 2, h - 2), 9, picked ? Sage : Paper, focus ? Pine : default, 1.7f);
        if (Many)
        {
            Checkbox(g, 16, h / 2f, picked, false);
            if (files.HotCopy == e.Index)
                Round(g, new(w - 35, h / 2f - 15, 30, 30), 8, picked ? Mint : Sage, HighContrast ? Pine : default);
            Glyph(g, Symbol.Copy, w - 20, h / 2f, Pine);
        }
        int x = Many ? 33 : 5, size = Many ? 44 : 56;
        string path = paths[e.Index];
        var (name, folderName) = labels[e.Index];
        thumbnails?.SetVisible(paths, files.TopIndex, files.Height / files.ItemHeight);
        var photo = thumbnails?.Get(path, Px(size));
        PreviewArt(g, new(x, (h - size) / 2, size, size), photo, thumbnails?.IsFolder(path) == true, name);
        if (ScreenshotCollector.IsTemporary(path)) folderName = "Snipping Tool";
        int start = x + size + 10, room = w - start - (Many ? 40 : 4);
        if (room > 0)
        {
            using var format = new StringFormat(StringFormatFlags.NoWrap)
            {
                Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisPath
            };
            static string Typeface(string text, string fallback) =>
                text.AsSpan().IndexOfAnyInRange('\uD800', '\uDFFF') >= 0 ? "Segoe UI Emoji" : fallback;
            using var strong = new Font(Typeface(name, "Segoe UI Semibold"), 13, GraphicsUnit.Pixel);
            using var body = new Font(Typeface(folderName, "Segoe UI"), 11.75f, GraphicsUnit.Pixel);
            using var ink = new SolidBrush(Ink);
            using var muted = new SolidBrush(Muted);
            g.DrawString(name, strong, ink, new RectangleF(start, h / 2 - (folderName.Length == 0 ? 10 : 19), room, 20), format);
            g.DrawString(folderName, body, muted, new RectangleF(start, h / 2 + 1, room, 18), format);
        }
        g.Restore(state);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            incoming?.Dispose();
            incoming = null;
            thumbnails?.Dispose();
            thumbnails = null;
            shadow?.Dispose();
            shadow = null;
            fade.Dispose();
            badge.Dispose();
            tips.Dispose();
        }
        base.Dispose(disposing);
    }
}
