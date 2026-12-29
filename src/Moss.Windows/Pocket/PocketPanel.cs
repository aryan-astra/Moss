using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using static Moss.Windows.StudioArt;

namespace Moss.Windows;

internal enum PocketAction { Copy, SendToFolder, Share, Remove, Clear }

internal sealed class PocketPanel : Form
{
    private const int PanelWidth = 292, Header = 46, SelectionBar = 26, RowHeight = 44, Footer = 70;
    private readonly PocketBadge badge = new();
    private readonly System.Windows.Forms.Timer fade = new() { Interval = 16 };
    private readonly ListBox files = new()
    {
        AccessibleName = "Items in the file pocket", BorderStyle = BorderStyle.None,
        DrawMode = DrawMode.OwnerDrawFixed, IntegralHeight = false,
        BackColor = Paper, ForeColor = Ink
    };
    private readonly PocketButton copy = new("Copy files", PocketAction.Copy);
    private readonly PocketButton folder = new("Copy to folder…", PocketAction.SendToFolder);
    private readonly PocketButton share = new("Share…", PocketAction.Share);
    private readonly PocketButton remove = new("Remove from pocket", PocketAction.Remove);
    private readonly PocketButton clear = new("Clear pocket", PocketAction.Clear);
    private readonly PocketButton select = new("Select all") { Name = "SelectAll" };
    private readonly PocketButton close = new("Close pocket") { Name = "Close" };
    private (string Name, string Folder)[] labels = [];
    private float scale = 1;
    private long opened;
    private bool waiting;

    internal event Action<PocketAction, string[]>? Requested;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool ShareEnabled { get; set; } = true;

    internal PocketPanel()
    {
        Text = AccessibleName = "File pocket";
        AccessibleDescription = "The pocket empties when Moss closes. Removing items leaves the originals in place.";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Paper;
        ShowInTaskbar = false;
        TopMost = DoubleBuffered = true;
        Controls.AddRange([files, select, copy, folder, share, remove, clear, close]);
        files.DrawItem += DrawFile;
        files.SelectedIndexChanged += (_, _) => UpdateSelection();
        select.Click += (_, _) => SelectFiles(files.SelectedItems.Count != files.Items.Count);
        close.Click += (_, _) => Dismiss();
        foreach (var button in Controls.OfType<PocketButton>())
            if (button.Action is { } action) button.Click += (_, _) => Request(action);

        close.AccessibleDescription = "Close pocket (Esc)";
        copy.AccessibleDescription = "Copy the selection to the clipboard, ready to paste.";
        folder.AccessibleDescription = "Choose a folder for a copy of the selection.";
        share.AccessibleDescription = "Choose an app in Windows Share to send the selected files.";
        remove.AccessibleDescription = "Remove only the selection from this pocket. Originals stay in place.";
        clear.AccessibleDescription = "Empty the whole pocket. Originals stay in place.";
        fade.Tick += (_, _) =>
        {
            Opacity = Math.Min(1, .4 + (Environment.TickCount64 - opened) / 180d);
            if (Opacity >= 1) fade.Stop();
        };
    }

    internal void Present(IReadOnlyList<string> paths, Rectangle pet, Rectangle workArea, float dpi, bool reducedMotion)
    {
        if (waiting) return;
        if (!Arrange(paths, pet, workArea, dpi))
        {
            Dismiss();
            return;
        }
        bool animate = !Visible && !reducedMotion && !HighContrast && SystemInformation.IsMenuAnimationEnabled;
        fade.Stop();
        Opacity = animate ? .4 : 1;
        if (!Visible) Show();
        Activate();
        files.Focus();
        if (animate)
        {
            opened = Environment.TickCount64;
            fade.Start();
        }
    }

    // Use the pet's monitor pixels throughout, including when reopening on another display.
    internal bool Arrange(IReadOnlyList<string> paths, Rectangle pet, Rectangle workArea, float dpi)
    {
        if (paths.Count == 0 || pet.Width <= 0 || pet.Height <= 0 || workArea.Width <= 0 || workArea.Height <= 0)
            return false;
        bool many = paths.Count > 1;
        int header = Header + (many ? SelectionBar : 0);
        scale = Math.Min(float.IsFinite(dpi) && dpi > 0 ? dpi : 1,
            Math.Min(workArea.Width / (float)PanelWidth, workArea.Height / (float)(header + RowHeight + Footer)));
        int Px(int n) => (int)MathF.Round(n * scale);
        int row = Math.Clamp(Px(RowHeight), 1, 255);
        int rows = Math.Clamp((workArea.Height - Px(header) - Px(Footer)) / row, 1, Math.Min(4, paths.Count));
        int bottom = Px(header) + rows * row;
        int w = Math.Max(1, Px(PanelWidth)), h = Math.Min(workArea.Height, bottom + Px(Footer));
        int left = pet.Left - workArea.Left, right = workArea.Right - pet.Right, gap = Px(8);
        bool alongside = Math.Max(left, right) >= w + gap;
        int x = alongside ? right >= left ? pet.Right + gap : pet.Left - gap - w : pet.Left + (pet.Width - w) / 2;
        int y = alongside ? pet.Bottom - h : workArea.Bottom - pet.Bottom >= pet.Top - workArea.Top
            ? pet.Bottom + gap : pet.Top - gap - h;
        SuspendLayout();
        Bounds = new(Math.Clamp(x, workArea.Left, workArea.Right - w), Math.Clamp(y, workArea.Top, workArea.Bottom - h), w, h);
        using var outline = RoundPath(ClientRectangle, 14 * scale);
        Region = new Region(outline);
        ClearRows();
        files.SelectionMode = many ? SelectionMode.MultiSimple : SelectionMode.One;
        files.Cursor = many ? Cursors.Hand : Cursors.Default;
        files.SetBounds(Px(9), Px(header), w - 2 * Px(9), rows * row);
        files.ItemHeight = row;
        files.AccessibleDescription = many ? "Use the arrow keys to move, Space to toggle and Ctrl+A to select all."
            : "One item selected.";
        close.Place(scale, Px(252), Px(8), 30, 30);
        select.Visible = clear.Visible = many;
        // Anchor the button to the list edge even when the two heights round up independently.
        select.Place(scale, Px(190), Px(Header + SelectionBar) - Px(SelectionBar), 92, SelectionBar);
        share.Visible = ShareEnabled;
        int top = bottom + Px(6);
        copy.Place(scale, Px(10), top, ShareEnabled ? 94 : 110, 32);
        folder.Place(scale, Px(ShareEnabled ? 108 : 124), top, ShareEnabled ? 112 : 158, 32);
        share.Place(scale, Px(224), top, 58, 32);
        remove.Place(scale, Px(many ? 10 : 72), bottom + Px(40), 148, 26);
        clear.Place(scale, Px(190), bottom + Px(40), 92, 26);
        files.BeginUpdate();
        labels = RowLabels(paths);
        files.Items.AddRange(paths.ToArray());
        SelectFiles(true);
        files.TopIndex = 0;
        files.EndUpdate();
        ResumeLayout();
        Invalidate(true);
        return true;
    }

    private void SelectFiles(bool all)
    {
        if (files.Items.Count == 0) return;
        // One LB_SETSEL batch avoids rebuilding the selection once per item on
        // large drops. SetSelected refreshes the managed collection and events.
        if (files.Items.Count > 1) SendMessageW(files.Handle, 0x0185, all ? 1 : 0, -1);
        files.SetSelected(0, all);
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint SendMessageW(nint hwnd, uint message, nint wParam, nint lParam);

    private void UpdateSelection()
    {
        int count = files.SelectedItems.Count;
        select.Text = select.AccessibleName = count == files.Items.Count ? "Deselect all" : "Select all";
        copy.Enabled = folder.Enabled = remove.Enabled = count > 0;
        share.Enabled = ShareEnabled && count > 0;
        Invalidate();
    }

    private void Request(PocketAction action)
    {
        if (waiting || Requested == null || action == PocketAction.Share && !ShareEnabled) return;
        var items = action == PocketAction.Clear ? files.Items.Cast<string>() : files.SelectedItems.Cast<string>();
        string[] paths = items.ToArray();
        if (paths.Length == 0) return;
        // These native dialogs need the active owner HWND. The caller hides it after the dialog returns.
        waiting = action is PocketAction.SendToFolder or PocketAction.Share;
        if (waiting)
        {
            foreach (Control child in Controls) child.Enabled = false;
            Invalidate();
        }
        else Dismiss();
        Requested(action, paths);
    }

    private void Dismiss()
    {
        if (waiting) return;
        if (Visible) Hide();
        else ClearRows();
    }

    private void ClearRows()
    {
        files.Items.Clear();
        labels = [];
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        // Arrange already accounts for the target monitor's scale.
        e.Cancel = true;
        base.OnDpiChanged(e);
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible) return;
        if (waiting)
        {
            waiting = false;
            foreach (Control child in Controls) child.Enabled = true;
        }
        fade.Stop();
        ClearRows();
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        Dismiss();
    }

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
        if (waiting) return base.ProcessCmdKey(ref msg, keyData);
        if (keyData == Keys.Escape) Dismiss();
        else if (keyData == (Keys.Control | Keys.A)) SelectFiles(true);
        else return base.ProcessCmdKey(ref msg, keyData);
        return true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        float height = ClientSize.Height / scale;
        g.Clear(Pine);
        Prepare(g, ClientSize, PanelWidth, (int)MathF.Round(height));
        Round(g, new(1, 1, PanelWidth - 2, height - 2), 13, Paper);
        var state = g.Save();
        g.TranslateTransform(5, 5);
        g.ScaleTransform(.8f, .8f);
        badge.Draw(g, 1, new(1, 0, 0, 0, 0), reducedMotion: true);
        g.Restore(state);
        Label(g, "File pocket", new(44, 4, 204, 22), Pine, 16, Face.Title);
        Label(g, waiting ? "Waiting for Windows…" : "Empties when Moss closes.", new(44, 24, 204, 18), Muted, 12);
        if (files.Items.Count > 1)
            Label(g, $"{files.SelectedItems.Count} of {files.Items.Count} selected",
                new(20, Header, 168, SelectionBar), Ink, 13, Face.Strong);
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
    internal static (string Name, string Folder)[] RowLabels(IReadOnlyList<string> paths)
    {
        var rows = paths.Select(Describe).ToArray();
        var groups = Enumerable.Range(0, rows.Length).GroupBy(
            i => Path.Combine(Path.GetFileName(rows[i].Folder), rows[i].Name), StringComparer.OrdinalIgnoreCase);
        foreach (var group in groups)
        {
            if (group.Count() < 2) continue;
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
        if (e.Index < 0 || e.Index >= files.Items.Count || e.Bounds.Width <= 0 || e.Bounds.Height <= 0) return;
        var g = e.Graphics;
        var state = g.Save();
        g.TranslateTransform(e.Bounds.X, e.Bounds.Y);
        int w = (int)MathF.Round(e.Bounds.Width / scale);
        Prepare(g, e.Bounds.Size, w, RowHeight);
        bool picked = (e.State & DrawItemState.Selected) != 0;
        bool focus = (e.State & DrawItemState.Focus) != 0 && (e.State & DrawItemState.NoFocusRect) == 0;
        using var paper = new SolidBrush(Paper);
        g.FillRectangle(paper, 0, 0, w, RowHeight);
        Round(g, new(2, 2, w - 4, RowHeight - 4), 8, picked ? Sage : Paper, focus ? Pine : Line, focus ? 2 : 1);
        bool many = files.Items.Count > 1;
        if (many)
        {
            Round(g, new(12, 14, 16, 16), 4, picked ? Pine : Paper, picked ? Pine : Track, 1.5f);
            if (picked) Tick(g, 20, 22, OnPine);
        }

        var (name, folderName) = labels[e.Index];
        using var format = new StringFormat(StringFormatFlags.NoWrap)
        {
            Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisPath
        };
        // GDI+ does not substitute the Windows emoji face for surrogate pairs.
        static string Typeface(string text, string fallback) =>
            text.AsSpan().IndexOfAnyInRange('\uD800', '\uDFFF') >= 0 ? "Segoe UI Emoji" : fallback;
        using var strong = new Font(Typeface(name, "Segoe UI Semibold"), 13, GraphicsUnit.Pixel);
        using var body = new Font(Typeface(folderName, "Segoe UI"), 12, GraphicsUnit.Pixel);
        using var ink = new SolidBrush(Ink);
        using var muted = new SolidBrush(Muted);
        int left = many ? 37 : 12;
        g.DrawString(name, strong, ink, new RectangleF(left, folderName.Length == 0 ? 12 : 4, w - left - 10, 20), format);
        g.DrawString(folderName, body, muted, new RectangleF(left, 22, w - left - 10, 18), format);
        g.Restore(state);
    }

    private sealed class PocketButton : Button
    {
        internal readonly PocketAction? Action;
        private int width, height;

        internal PocketButton(string label, PocketAction? action = null)
        {
            Text = AccessibleName = label;
            Action = action;
            Name = action?.ToString();
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
        }

        internal void Place(float scale, int x, int y, int w, int h)
        {
            width = w;
            height = h;
            SetBounds(x, y, (int)MathF.Round(w * scale), (int)MathF.Round(h * scale));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Paper);
            Prepare(g, ClientSize, width, height);
            bool primary = Enabled && Action == PocketAction.Copy;
            bool framed = Action is PocketAction.Copy or PocketAction.SendToFolder or PocketAction.Share;
            bool hot = Enabled && Hover(this);
            Color ink = !Enabled ? HighContrast ? SystemColors.GrayText : Muted : primary ? OnPine : Pine;
            Color fill = primary ? hot && !Capture ? Leaf : Pine : hot ? Capture ? Mint : Sage : Paper;
            if (framed || hot)
                Round(g, new(1, 1, width - 2, height - 2), 8, fill, hot || primary ? Pine : Line);
            if (Focused && ShowFocusCues) FocusRing(g, new(4, 4, width - 8, height - 8), 5, ink);

            if (Name == "Close")
            {
                using var pen = new Pen(ink, 1.65f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawLine(pen, 10, 10, 20, 20);
                g.DrawLine(pen, 20, 10, 10, 20);
                return;
            }
            int indent = Action == PocketAction.Copy ? 18 : 0;
            Label(g, Text, new(indent, 0, width - indent, height), ink, 13, Face.Strong, StringAlignment.Center);
            if (Action == PocketAction.Copy)
            {
                float x = width / 2f - 37;
                Round(g, new(x, 10, 9, 9), 2, fill, ink, 1.4f);
                Round(g, new(x + 4, 14, 9, 9), 2, fill, ink, 1.4f);
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            fade.Dispose();
            badge.Dispose();
        }
        base.Dispose(disposing);
    }
}
