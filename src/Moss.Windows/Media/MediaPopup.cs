using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using static Moss.Windows.StudioArt;

namespace Moss.Windows;

internal sealed class MediaPopup : IDisposable
{
    private const int LogicalWidth = 284, FullHeight = 112, CompactHeight = 68;
    private readonly Transport controls;
    public bool Visible => controls.Visible;
    public Rectangle Bounds => Visible ? controls.Bounds : Rectangle.Empty;

    public MediaPopup(Action<MediaAction> send) => controls = new Transport(send);

    public void Present(MediaSnapshot state, Rectangle anchor, Rectangle area, float dpi)
    {
        if (area.Width <= 0 || area.Height <= 0)
        {
            Hide();
            return;
        }

        bool interactive = state.CanToggle || state.CanPrevious || state.CanNext;
        int height = interactive ? FullHeight : CompactHeight;
        var next = Position(anchor, area, dpi, height);
        controls.Present(next, state, interactive);
    }

    private static Rectangle Position(Rectangle pet, Rectangle area, float dpi, int height)
    {
        if (!float.IsFinite(dpi) || dpi <= 0) dpi = 1;
        float scale = Math.Min(dpi, Math.Min(area.Width / (float)LogicalWidth, area.Height / (float)height));
        int w = Math.Clamp((int)MathF.Round(LogicalWidth * scale), 1, area.Width);
        int h = Math.Clamp((int)MathF.Round(height * scale), 1, area.Height);
        int gap = (int)MathF.Round(3 * scale);
        int x = pet.Left + (pet.Width - w) / 2;
        int y = pet.Top - h - gap;
        if (y < area.Top)
        {
            y = pet.Bottom + gap;
            if (y + h > area.Bottom)
            {
                y = pet.Top + (pet.Height - h) / 2;
                x = area.Right - pet.Right > pet.Left - area.Left ? pet.Right + gap : pet.Left - w - gap;
            }
        }
        return new Rectangle(Math.Clamp(x, area.Left, area.Right - w),
            Math.Clamp(y, area.Top, area.Bottom - h), w, h);
    }

    private static (string Title, string Artist) Caption(MediaSnapshot state)
    {
        static string SingleLine(string? text) => text?.Trim().ReplaceLineEndings(" ") ?? "";
        string title = SingleLine(state.Title);
        string artist = SingleLine(state.Artist);
        string source = SingleLine(state.Source);
        if (title.Length == 0) title = state.Playing ? "Audio playing" : "Playback paused";
        if (artist.Length == 0) artist = source;
        else if (source.Length > 0 && !source.Equals(artist, StringComparison.OrdinalIgnoreCase))
            artist += "  ·  " + source;
        return (title, artist.Length > 0 ? artist : "Desktop audio");
    }

    private static void DrawCard(PaintEventArgs e, Size size, int height, string title, string artist, int meter)
    {
        var g = e.Graphics;
        g.Clear(Pine);
        Prepare(g, size, LogicalWidth, height);
        Round(g, new(1.5f, 1.5f, LogicalWidth - 3, height - 3), 17, Paper);
        DrawRecord(g, meter);
        // Meter ticks only repaint the record. Leave the two fonts and native
        // text layout out of that path, even at fractional display scales.
        if (e.ClipRectangle.Right <= size.Width * 67f / LogicalWidth) return;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        using var format = StringFormat.GenericTypographic;
        format.FormatFlags = StringFormatFlags.NoWrap;
        format.Trimming = StringTrimming.EllipsisCharacter;
        format.LineAlignment = StringAlignment.Center;
        using var heading = new Font("Segoe UI Semibold", 16, GraphicsUnit.Pixel);
        using var body = new Font("Segoe UI", 13.5f, GraphicsUnit.Pixel);
        using var ink = new SolidBrush(Ink);
        using var muted = new SolidBrush(Muted);
        g.DrawString(title, heading, ink, new RectangleF(69, 10, 196, 23), format);
        g.DrawString(artist, body, muted, new RectangleF(69, 33, 196, 20), format);
    }

    private static void DrawRecord(Graphics g, int meter)
    {
        using var pine = new SolidBrush(Pine);
        using var lime = new SolidBrush(Lime);
        using var gold = new SolidBrush(Color.FromArgb(251, 185, 95));
        using var grooves = new Pen(Color.FromArgb(78, Mint), 1.1f);
        g.FillEllipse(pine, 16, 12, 41, 41);
        for (int r = 13; r < 19; r += 3)
        {
            g.DrawArc(grooves, 36.5f - r, 32.5f - r, r * 2, r * 2, 185, 83);
            g.DrawArc(grooves, 36.5f - r, 32.5f - r, r * 2, r * 2, 5, 83);
        }
        g.FillEllipse(gold, 27.5f, 23.5f, 18, 18);
        g.FillEllipse(pine, 34.5f, 30.5f, 4, 4);
        using var leaf = new GraphicsPath();
        leaf.AddBezier(46, 22, 43, 12, 49, 7, 60, 8);
        leaf.AddBezier(60, 8, 60, 16, 55, 22, 46, 22);
        g.FillPath(lime, leaf);
        using var stem = new Pen(Leaf, 1.4f) { EndCap = LineCap.Round };
        g.DrawPath(stem, leaf);
        g.DrawLine(stem, 44, 24, 54, 13);
        if (meter == 0) return;
        using var bars = new Pen(Leaf, 2.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        for (int i = 0; i < 3; i++)
        {
            float y = 51 - (i == 1 ? 4 + meter : 2 + .5f * meter);
            g.DrawLine(bars, 52 + i * 4, y, 52 + i * 4, 51);
        }
    }

    private static readonly MediaAction[] Actions = [MediaAction.Previous, MediaAction.Toggle, MediaAction.Next];
    private static int ButtonX(MediaAction action) => action switch
    {
        MediaAction.Previous => 68, MediaAction.Next => 172, _ => 120
    };
    private static bool Available(MediaSnapshot state, MediaAction action) => action switch
    {
        MediaAction.Previous => state.CanPrevious, MediaAction.Next => state.CanNext, _ => state.CanToggle
    };

    private static void DrawButton(Graphics g, MediaAction action, bool playing, bool enabled, bool hot, bool down)
    {
        bool center = action == MediaAction.Toggle;
        Color track = !enabled ? Color.FromArgb(242, 241, 231) :
            center ? down ? Ink : hot ? Leaf : Pine : down ? Mint : hot ? Lime : Color.FromArgb(232, 239, 216);
        using var fill = new SolidBrush(track);
        using var symbol = new SolidBrush(!enabled ? Color.FromArgb(154, 158, 144) : center ? Paper : Pine);
        int inset = center ? 2 : 5;
        g.FillEllipse(fill, inset, inset, 44 - inset * 2, 44 - inset * 2);
        if (down) g.TranslateTransform(0, 1);
        if (center)
        {
            if (playing)
            {
                Round(g, new(15.5f, 14, 4.5f, 16), 1.4f, symbol.Color);
                Round(g, new(24, 14, 4.5f, 16), 1.4f, symbol.Color);
            }
            else g.FillPolygon(symbol, new Point[] { new(17, 13), new(31, 22), new(17, 31) });
            return;
        }
        if (action == MediaAction.Previous)
        {
            g.TranslateTransform(44, 0);
            g.ScaleTransform(-1, 1);
        }
        g.FillPolygon(symbol, new Point[] { new(15, 15), new(25, 22), new(15, 29) });
        Round(g, new(25.5f, 15, 3, 14), 1, symbol.Color);
    }

    // A single clipped window keeps clicks inside the card from falling
    // through to another app. Only the transport buttons dispatch actions.
    private sealed class Transport : Form
    {
        private readonly ToolTip hint = new() { ShowAlways = true, InitialDelay = 350 };
        private readonly TransportButton[] buttons;
        private MediaSnapshot? last;
        private string title = "", artist = "";
        private int meter, logicalHeight;

        public Transport(Action<MediaAction> send)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;
            BackColor = Paper;
            DoubleBuffered = true;
            SetStyle(ControlStyles.Selectable, false);
            AccessibleRole = AccessibleRole.ToolBar;
            buttons = Actions.Select(action => new TransportButton(action, send)).ToArray();
            Controls.AddRange(buttons);
        }

        protected override bool ShowWithoutActivation => true;
        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                // Form.TopMost calls SetWindowPos without SWP_NOACTIVATE on
                // handle creation. Set WS_EX_TOPMOST directly to preserve focus.
                cp.ExStyle |= 0x08000000 | 0x80 | 0x8; // NOACTIVATE | TOOLWINDOW | TOPMOST
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x21) { m.Result = 3; return; } // WM_MOUSEACTIVATE, MA_NOACTIVATE
            if (m.Msg == 0x02E0) { m.Result = 0; return; } // Already placed in monitor pixels
            base.WndProc(ref m);
        }

        public void Present(Rectangle bounds, MediaSnapshot state, bool interactive)
        {
            bool resized = Size != bounds.Size || Region == null;
            bool change = last == null || last.Playing != state.Playing || last.Title != state.Title ||
                last.Artist != state.Artist || last.Source != state.Source || last.CanToggle != state.CanToggle ||
                last.CanPrevious != state.CanPrevious || last.CanNext != state.CanNext;
            int level = state.Playing ? Math.Clamp((int)MathF.Round(state.Level * 8), 0, 8) : 0;
            if (Bounds != bounds) Bounds = bounds;
            if (resized)
            {
                using var shape = RoundPath(ClientRectangle, Math.Min(Width * 18f / LogicalWidth, Height / 2f));
                Region = new Region(shape);
            }
            if (resized || change)
            {
                UpdateControls(state, bounds, interactive);
                meter = level;
                Invalidate();
            }
            else if (level != meter)
            {
                meter = level;
                // Include the rounded line caps and their antialiased edges.
                float sx = ClientSize.Width / (float)LogicalWidth, sy = ClientSize.Height / (float)logicalHeight;
                Invalidate(Rectangle.FromLTRB((int)(48 * sx), (int)(35 * sy),
                    (int)MathF.Ceiling(64 * sx), (int)MathF.Ceiling(55 * sy)));
            }
            last = state;
            if (!Visible) Show();
        }

        public void Dismiss()
        {
            if (last == null) return;
            Hide();
            last = null;
            title = artist = "";
            AccessibleName = null;
            hint.SetToolTip(this, null);
            foreach (var button in buttons) button.AccessibleDescription = null;
        }

        private void UpdateControls(MediaSnapshot state, Rectangle bounds, bool interactive)
        {
            (title, artist) = Caption(state);
            AccessibleName = $"{title} · {artist}";
            hint.SetToolTip(this, $"{title}\n{artist}");
            logicalHeight = interactive ? FullHeight : CompactHeight;
            int X(int n) => (int)MathF.Round(n * bounds.Width / (float)LogicalWidth);
            int Y(int n) => (int)MathF.Round(n * bounds.Height / (float)FullHeight);
            foreach (var button in buttons)
            {
                var action = button.Action;
                int left = ButtonX(action);
                button.Visible = interactive;
                button.Bounds = Rectangle.FromLTRB(X(left), Y(58), X(left + 44), Y(102));
                button.Playing = state.Playing;
                button.Enabled = Available(state, action);
                button.AccessibleName = action switch
                {
                    MediaAction.Previous => "Previous track",
                    MediaAction.Next => "Next track",
                    _ => state.Playing ? "Pause" : "Play"
                };
                button.AccessibleDescription = AccessibleName;
                hint.SetToolTip(button, button.AccessibleName);
                button.Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e) =>
            DrawCard(e, ClientSize, logicalHeight, title, artist, meter);

        protected override void Dispose(bool disposing)
        {
            if (disposing) hint.Dispose();
            base.Dispose(disposing);
        }
    }

    private sealed class TransportButton : Button
    {
        public MediaAction Action { get; }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Playing { get; set; }

        public TransportButton(MediaAction action, Action<MediaAction> send)
        {
            Action = action;
            TabStop = false;
            SetStyle(ControlStyles.Selectable, false);
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.PushButton;
            Click += (_, _) => { if (Enabled) send(Action); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Paper);
            Prepare(g, ClientSize, 44, 44);
            bool hot = Enabled && Hover(this);
            DrawButton(g, Action, Playing, Enabled, hot, hot && Capture);
        }
    }

    public void Hide() => controls.Dismiss();
    public void Dispose() => controls.Dispose();
}
