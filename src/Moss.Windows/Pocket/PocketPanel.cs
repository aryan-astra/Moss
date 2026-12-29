using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using static Moss.Windows.StudioArt;

namespace Moss.Windows;

internal enum PocketAction { Copy, SendToFolder, Share, Remove, Clear }

internal sealed class PocketPanel : Form
{
    private const int PanelWidth = 390, RowHeight = 54, Footer = 102;
    private readonly PocketBadge badge = new();
    private readonly ToolTip hint = new() { InitialDelay = 400, ShowAlways = true };
    private readonly System.Windows.Forms.Timer fade = new() { Interval = 16 };
    private readonly ListBox files = new()
    {
        AccessibleName = "Items in the file pocket", BorderStyle = BorderStyle.None,
        DrawMode = DrawMode.OwnerDrawFixed, IntegralHeight = false, Cursor = Cursors.Hand,
        BackColor = Paper, ForeColor = Ink
    };
    private readonly PocketButton copy = new("Copy files", PocketAction.Copy);
    private readonly PocketButton folder = new("Copy to folder…", PocketAction.SendToFolder);
    private readonly PocketButton share = new("Share…", PocketAction.Share);
    private readonly PocketButton remove = new("Remove from pocket", PocketAction.Remove);
    private readonly PocketButton clear = new("Clear pocket", PocketAction.Clear);
    private readonly PocketButton select = new("Select all") { Name = "SelectAll" };
    private readonly PocketButton close = new("Close pocket") { Name = "Close" };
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
        files.MouseMove += (_, e) =>
        {
            int i = files.IndexFromPoint(e.Location);
            string path = i < 0 ? "" : Preview((string)files.Items[i]!);
            if (hint.GetToolTip(files) != path) hint.SetToolTip(files, path);
        };
        files.MouseLeave += (_, _) => hint.SetToolTip(files, null);
        files.MouseWheel += (_, _) => hint.SetToolTip(files, null);
        select.Click += (_, _) => SelectFiles(files.SelectedItems.Count != files.Items.Count);
        close.Click += (_, _) => Dismiss();
        foreach (var button in Controls.OfType<PocketButton>())
            if (button.Action is { } action) button.Click += (_, _) => Request(action);

        Hint(close, "Close pocket (Esc)");
        Hint(copy, "Copy the selection to the clipboard, ready to paste.");
        Hint(folder, "Choose a folder for a copy of the selection.");
        Hint(share, "Choose an app in Windows Share to send the selected files.");
        Hint(remove, "Remove only the selection from this pocket. Originals stay in place.");
        Hint(clear, "Empty the whole pocket. Originals stay in place.");
        fade.Tick += (_, _) =>
        {
            Opacity = Math.Min(1, .4 + (Environment.TickCount64 - opened) / 180d);
            if (Opacity >= 1) fade.Stop();
        };

        void Hint(Control control, string text) => hint.SetToolTip(control, control.AccessibleDescription = text);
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
        int header = many ? 98 : 68;
        scale = Math.Min(float.IsFinite(dpi) && dpi > 0 ? dpi : 1,
            Math.Min(workArea.Width / (float)PanelWidth, workArea.Height / (float)(header + RowHeight + Footer)));
        int Px(int n) => (int)MathF.Round(n * scale);
        int row = Math.Clamp(Px(RowHeight), 1, 255);
        int rows = Math.Clamp((workArea.Height - Px(header) - Px(Footer)) / row, 1, Math.Min(5, paths.Count));
        int bottom = Px(header) + rows * row;
        int w = Math.Max(1, Px(PanelWidth)), h = Math.Min(workArea.Height, bottom + Px(Footer));
        int left = pet.Left - workArea.Left, right = workArea.Right - pet.Right, gap = Px(8);
        bool alongside = Math.Max(left, right) >= w + gap;
        int x = alongside ? right >= left ? pet.Right + gap : pet.Left - gap - w : pet.Left + (pet.Width - w) / 2;
        int y = alongside ? pet.Bottom - h : workArea.Bottom - pet.Bottom >= pet.Top - workArea.Top
            ? pet.Bottom + gap : pet.Top - gap - h;
        SuspendLayout();
        Bounds = new(Math.Clamp(x, workArea.Left, workArea.Right - w), Math.Clamp(y, workArea.Top, workArea.Bottom - h), w, h);
        using var outline = RoundPath(ClientRectangle, 17 * scale);
        Region = new Region(outline);
        files.Items.Clear();
        files.SelectionMode = many ? SelectionMode.MultiSimple : SelectionMode.One;
        files.SetBounds(Px(16), Px(header), w - 2 * Px(16), rows * row);
        files.ItemHeight = row;
        files.AccessibleDescription = many ? "Use the arrow keys to move, Space to toggle and Ctrl+A to select all."
            : "One item selected.";
        close.Place(scale, Px(338), Px(14), 36, 36);
        select.Visible = clear.Visible = many;
        select.Place(scale, Px(258), Px(62), 116);
        share.Visible = ShareEnabled;
        int top = bottom + Px(12);
        copy.Place(scale, Px(16), top, ShareEnabled ? 104 : 150, 42);
        folder.Place(scale, Px(ShareEnabled ? 126 : 172), top, ShareEnabled ? 150 : 202, 42);
        share.Place(scale, Px(282), top, 92, 42);
        remove.Place(scale, Px(many ? 16 : 105), bottom + Px(58), 180);
        clear.Place(scale, Px(258), bottom + Px(58), 116);
        files.BeginUpdate();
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
        else files.Items.Clear();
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
        hint.SetToolTip(files, null);
        files.Items.Clear();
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
        Round(g, new(1.5f, 1.5f, PanelWidth - 3, height - 3), 16, Line);
        Round(g, new(1.5f, 1.5f, PanelWidth - 3, height - 5), 16, Paper);
        var state = g.Save();
        g.TranslateTransform(10, 9);
        badge.Draw(g, 1, new(1, 0, 0, 0, 0), reducedMotion: true);
        g.Restore(state);
        Label(g, "File pocket", new(60, 10, 260, 27), Pine, 20, Face.Title);
        Label(g, waiting ? "Waiting for Windows…" : "Empties when Moss closes.", new(60, 35, 260, 19), Muted, 13);
        if (files.Items.Count > 1)
            Label(g, $"{files.SelectedItems.Count} of {files.Items.Count} selected",
                new(22, 62, 230, 32), Ink, 14, Face.Strong);
    }

    internal static (string Name, string Folder) Describe(string path)
    {
        string clean = Path.TrimEndingDirectorySeparator(path);
        string name = Path.GetFileName(clean);
        return (name.Length > 0 ? name : clean, Path.GetDirectoryName(clean) ?? "");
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
        Round(g, new(2, 2, w - 4, RowHeight - 4), 10, picked ? Sage : Paper, focus ? Pine : Line, focus ? 2 : 1);
        Round(g, new(14, 18, 18, 18), 5, picked ? Pine : Paper, picked ? Pine : Track, 1.5f);
        if (picked) Tick(g, 23, 27, OnPine);

        var (name, folderName) = Describe((string)files.Items[e.Index]!);
        name = Preview(name);
        folderName = Preview(folderName);
        using var format = StringFormat.GenericTypographic;
        format.FormatFlags = StringFormatFlags.NoWrap;
        format.Trimming = StringTrimming.EllipsisPath;
        format.LineAlignment = StringAlignment.Center;
        // GDI+ does not substitute the Windows emoji face for surrogate pairs.
        static string Typeface(string text, string fallback) =>
            text.AsSpan().IndexOfAnyInRange('\uD800', '\uDFFF') >= 0 ? "Segoe UI Emoji" : fallback;
        using var strong = new Font(Typeface(name, "Segoe UI Semibold"), 14, GraphicsUnit.Pixel);
        using var body = new Font(Typeface(folderName, "Segoe UI"), 12, GraphicsUnit.Pixel);
        using var ink = new SolidBrush(Ink);
        using var muted = new SolidBrush(Muted);
        g.DrawString(name, strong, ink, new RectangleF(44, folderName.Length == 0 ? 16 : 6, w - 58, 22), format);
        g.DrawString(folderName, body, muted, new RectangleF(44, 27, w - 58, 19), format);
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

        internal void Place(float scale, int x, int y, int w, int h = 32)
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
                Round(g, new(1, 1, width - 2, height - 2), 10, fill, hot || primary ? Pine : Line);
            if (Focused && ShowFocusCues) FocusRing(g, new(4, 4, width - 8, height - 8), 7, ink);

            using var pen = new Pen(ink, 1.65f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            float center = height / 2f;
            if (Name == "Close")
            {
                g.DrawLine(pen, 13, 13, 23, 23);
                g.DrawLine(pen, 23, 13, 13, 23);
                return;
            }
            bool icon = framed || Action == PocketAction.Remove;
            int indent = icon ? 24 : 0;
            Label(g, Text, new(indent, 0, width - indent, height), ink, 14, Face.Strong, StringAlignment.Center);
            if (!icon) return;
            g.TranslateTransform(width / 2f - (Action switch
            {
                PocketAction.Copy => 41, PocketAction.SendToFolder => 60,
                PocketAction.Share => 36, _ => 74
            }), center - 8);
            switch (Action)
            {
                case PocketAction.Copy:
                    Round(g, new(1, 1, 10, 10), 2, fill, ink, 1.6f);
                    Round(g, new(5, 5, 10, 10), 2, fill, ink, 1.6f);
                    break;
                case PocketAction.SendToFolder:
                    g.DrawPolygon(pen, new Point[] { new(0, 2), new(6, 2), new(8, 4), new(16, 4), new(16, 14), new(0, 14) });
                    g.DrawLine(pen, 0, 7, 16, 7);
                    break;
                case PocketAction.Share:
                    g.DrawLines(pen, new Point[] { new(2, 7), new(2, 15), new(15, 15), new(15, 7) });
                    g.DrawLines(pen, new Point[] { new(4, 5), new(8, 1), new(12, 5) });
                    g.DrawLine(pen, 8, 1, 8, 10);
                    break;
                case PocketAction.Remove:
                    g.DrawEllipse(pen, 1, 1, 14, 14);
                    g.DrawLine(pen, 5, 8, 11, 8);
                    break;
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            fade.Dispose();
            hint.Dispose();
            badge.Dispose();
        }
        base.Dispose(disposing);
    }
}
