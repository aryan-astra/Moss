using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using static Moss.Windows.StudioArt;

namespace Moss.Windows;

internal sealed class MediaPopup : IDisposable
{
    private readonly record struct Layout(bool Title, int Buttons)
    {
        public int Width => Title ? Buttons == 1 ? 284 : 252 : 68 + Buttons * 48;
        public int Height => Title && Buttons > 1 ? 104 : 60;
        public int ButtonsLeft => Height > 60 ? (Width - Buttons * 48) / 2 : Width - Buttons * 48 - 8;
    }

    private readonly Transport controls;
    public bool Visible => controls.Visible;
    public Rectangle Bounds => Visible ? controls.Bounds : Rectangle.Empty;

    public MediaPopup(Action<MediaAction> send) => controls = new Transport(send);

    public void Present(MediaSnapshot state, Rectangle anchor, Rectangle area, float dpi, bool reducedMotion = false)
    {
        if (!state.HasPlayer || area.Width <= 0 || area.Height <= 0 || anchor.IsEmpty)
        {
            Hide();
            return;
        }

        int count = (state.CanPrevious ? 1 : 0) + (state.CanToggle ? 1 : 0) + (state.CanNext ? 1 : 0);
        var layout = new Layout(state.DisplayTitle.Length > 0, count);
        controls.Present(Position(anchor, area, dpi, layout), state, layout, reducedMotion);
    }

    private static Rectangle Position(Rectangle pet, Rectangle area, float dpi, Layout layout)
    {
        if (!float.IsFinite(dpi) || dpi <= 0) dpi = 1;
        int left = pet.Left - area.Left, right = area.Right - pet.Right;
        int beside = Math.Max(left, right), below = area.Bottom - pet.Bottom;
        float scale = Math.Min(dpi, Math.Min(area.Width / (float)layout.Width, area.Height / (float)layout.Height));
        int gap = (int)MathF.Round(6 * scale);
        // Keep the player at the pet's feet. A narrow work area can fit a
        // player below the pet, or a proportionally smaller one alongside.
        if (beside > gap || below > gap)
            scale = Math.Min(scale, Math.Max((beside - gap) / (float)layout.Width, (below - gap) / (float)layout.Height));
        int w = Math.Clamp((int)MathF.Round(layout.Width * scale), 1, area.Width);
        int h = Math.Clamp((int)MathF.Round(layout.Height * scale), 1, area.Height);
        bool side = beside >= w + gap;
        int x = !side ? pet.Left + (pet.Width - w) / 2 : right >= left ? pet.Right + gap : pet.Left - gap - w;
        int y = side ? pet.Bottom - h : pet.Bottom + gap;
        return new Rectangle(Math.Clamp(x, area.Left, area.Right - w),
            Math.Clamp(y, area.Top, area.Bottom - h), w, h);
    }

    private static void DrawCard(PaintEventArgs e, Size size, Layout layout, string title, string artist, int meter)
    {
        var g = e.Graphics;
        g.Clear(Pine);
        Prepare(g, size, layout.Width, layout.Height);
        Round(g, new(1.5f, 1.5f, layout.Width - 3, layout.Height - 3), 15, Line);
        Round(g, new(1.5f, 1.5f, layout.Width - 3, layout.Height - 5), 15, Paper);
        var saved = g.Save();
        g.TranslateTransform(-4, -2.5f);
        DrawRecord(g, meter);
        g.Restore(saved);
        // Meter ticks only repaint the record. Leave the two fonts and native
        // text layout out of that path, even at fractional display scales.
        if (!layout.Title || e.ClipRectangle.Right <= size.Width * 61f / layout.Width) return;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        using var format = StringFormat.GenericTypographic;
        format.FormatFlags = artist.Length == 0 ? StringFormatFlags.LineLimit : StringFormatFlags.NoWrap;
        format.Trimming = StringTrimming.EllipsisCharacter;
        format.LineAlignment = StringAlignment.Center;
        using var heading = new Font("Georgia", 14, FontStyle.Bold, GraphicsUnit.Pixel);
        using var body = new Font("Segoe UI", 13, GraphicsUnit.Pixel);
        using var ink = new SolidBrush(Ink);
        using var muted = new SolidBrush(Muted);
        float width = (layout.Buttons == 1 ? layout.ButtonsLeft - 4 : layout.Width - 12) - 64;
        g.DrawString(title, heading, ink, new RectangleF(64, 9, width, artist.Length > 0 ? 22 : 40), format);
        if (artist.Length > 0)
            g.DrawString(artist, body, muted, new RectangleF(64, 30, width, 19), format);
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

    private static void DrawButton(Graphics g, MediaAction action, bool playing, bool hot, bool down)
    {
        bool center = action == MediaAction.Toggle;
        Color track = center ? down ? Ink : hot ? Leaf : Pine : down ? Mint : hot ? Lime : Sage;
        using var fill = new SolidBrush(track);
        using var symbol = new SolidBrush(center ? Paper : Pine);
        using var rim = new SolidBrush(center || HighContrast ? Ink : Mint);
        int inset = center ? 3 : 6;
        int diameter = 44 - inset * 2;
        g.FillEllipse(rim, inset, inset + 1, diameter, diameter);
        g.TranslateTransform(0, down ? 1 : -1);
        g.FillEllipse(fill, inset, inset, diameter, diameter);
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
        private Layout layout;
        private int meter;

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

        public void Present(Rectangle bounds, MediaSnapshot state, Layout next, bool reducedMotion)
        {
            bool resized = Size != bounds.Size || Region == null;
            bool change = last == null || last.Session != state.Session || last.Playing != state.Playing || last.Title != state.Title ||
                last.Artist != state.Artist || last.Source != state.Source || last.CanToggle != state.CanToggle ||
                last.CanPrevious != state.CanPrevious || last.CanNext != state.CanNext;
            int level = state.Playing && !reducedMotion && float.IsFinite(state.Level)
                ? (int)MathF.Round(Math.Clamp(state.Level, 0, 1) * 8) : 0;
            layout = next;
            if (Bounds != bounds) Bounds = bounds;
            if (resized)
            {
                using var shape = RoundPath(ClientRectangle, Math.Min(Width * 16f / layout.Width, Height / 2f));
                Region = new Region(shape);
            }
            if (resized || change)
            {
                UpdateControls(state, bounds);
                meter = level;
                Invalidate();
            }
            else if (level != meter)
            {
                meter = level;
                // Include the rounded line caps and their antialiased edges.
                float sx = ClientSize.Width / (float)layout.Width, sy = ClientSize.Height / (float)layout.Height;
                Invalidate(Rectangle.FromLTRB((int)(44 * sx), (int)(32 * sy),
                    (int)MathF.Ceiling(60 * sx), (int)MathF.Ceiling(52 * sy)));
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

        private void UpdateControls(MediaSnapshot state, Rectangle bounds)
        {
            title = state.DisplayTitle;
            artist = state.DisplayArtist;
            AccessibleName = !layout.Title ? "Playback controls" : artist.Length == 0 ? title : $"{title} · {artist}";
            hint.SetToolTip(this, !layout.Title ? null : artist.Length == 0 ? title : $"{title}\n{artist}");
            int X(int n) => (int)MathF.Round(n * bounds.Width / (float)layout.Width);
            int Y(int n) => (int)MathF.Round(n * bounds.Height / (float)layout.Height);
            int left = layout.ButtonsLeft + 2;
            int top = layout.Height - 52;
            foreach (var button in buttons)
            {
                var action = button.Action;
                if (button.Capture) button.Capture = false;
                button.Visible = button.Enabled = MediaMonitor.Allows(state, action);
                if (!button.Enabled)
                {
                    button.AccessibleDescription = null;
                    hint.SetToolTip(button, null);
                    continue;
                }
                button.Bounds = Rectangle.FromLTRB(X(left), Y(top), X(left + 44), Y(top + 44));
                left += 48;
                button.Playing = state.Playing;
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
            DrawCard(e, ClientSize, layout, title, artist, meter);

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
            DrawButton(g, Action, Playing, hot, hot && Capture);
        }
    }

    public void Hide() => controls.Dismiss();
    public void Dispose() => controls.Dispose();
}
