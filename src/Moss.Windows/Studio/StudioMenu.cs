using System.Drawing.Drawing2D;
using static Moss.Windows.StudioArt;

namespace Moss.Windows;

// A click on the invoking button closes an open menu on mouse-down.
// Ignore the matching mouse-up so it doesn't immediately reopen.
internal sealed class StudioPopup : ContextMenuStrip
{
    bool dismissing;

    public void Attach(Button button)
    {
        StudioMenu.Style(this);
        VisibleChanged += (_, _) => button.Invalidate();
        Closed += (_, e) => dismissing = e.CloseReason == ToolStripDropDownCloseReason.AppClicked
            && MouseButtons == MouseButtons.Left && Hover(button);
        button.MouseUp += (_, _) => dismissing = false;
    }

    public bool ShouldOpen(EventArgs e)
    {
        if (dismissing && e is MouseEventArgs) return false;
        if (!Visible) return true;
        Close();
        return false;
    }
}

internal static class StudioMenu
{
    internal static void Style(ContextMenuStrip menu) => StyleDropDown(menu, new Renderer());

    private static void StyleDropDown(ToolStripDropDown menu, Renderer renderer)
    {
        menu.Renderer = renderer;
        PadItems(menu);
        menu.Opening += (_, _) => PadItems(menu);
        foreach (var item in menu.Items.OfType<ToolStripMenuItem>())
            if (item.HasDropDownItems) StyleDropDown(item.DropDown, renderer);
    }

    private static void PadItems(ToolStripDropDown menu)
    {
        // Keep the OS menu font and automatic widths, including the shortcut column.
        int pad = menu.LogicalToDeviceUnits(HighContrast ? 1 : 5);
        foreach (var item in menu.Items.OfType<ToolStripMenuItem>())
            item.Padding = new Padding(0, pad, 0, pad);
    }

    private sealed class Renderer : ToolStripSystemRenderer
    {
        private static float Scale(ToolStripItem item) => (item.Owner?.DeviceDpi ?? 96) / 96f;

        private static Color Foreground(ToolStripItem item, bool secondary = false) =>
            !item.Enabled ? Muted : item.Pressed ? OnPine : secondary ? Muted :
            item.Selected || item is ToolStripMenuItem { Checked: true } ? Pine : Ink;

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            if (HighContrast) { base.OnRenderToolStripBackground(e); return; }
            using var paper = new SolidBrush(Paper);
            e.Graphics.FillRectangle(paper, e.AffectedBounds);
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
        {
            if (HighContrast) base.OnRenderImageMargin(e);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            if (HighContrast) { base.OnRenderToolStripBorder(e); return; }
            using var edge = new Pen(Line);
            e.Graphics.DrawRectangle(edge, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (HighContrast) { base.OnRenderMenuItemBackground(e); return; }
            var item = e.Item;
            if (!item.Enabled || !(item.Selected || item.Pressed)) return;
            float s = Scale(item);
            var g = e.Graphics;
            var mode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // A checked row already has green text. Keep the focus outline
            // visible even when the keyboard returns to that same row.
            Round(g, new(4 * s, s, item.Width - 8 * s, item.Height - 2 * s),
                7 * s, item.Pressed ? Pine : Mint, Pine, s);
            g.SmoothingMode = mode;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            if (HighContrast) { base.OnRenderItemText(e); return; }
            var item = e.Item;
            var box = new Rectangle(e.TextRectangle.X, 0, e.TextRectangle.Width, item.Height);
            var format = e.TextFormat | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
            // Without a check column, balance the leading inset against the reserved arrow space.
            if (item.Owner is ToolStripDropDownMenu { ShowCheckMargin: false, ShowImageMargin: false } menu)
                box.Offset(menu.LogicalToDeviceUnits(item.RightToLeft == RightToLeft.Yes ? -7 : 7), 0);
            TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, box,
                Foreground(item, e.Text != item.Text), format);

            // WinForms measures a submenu's shortcut but only paints it on leaf commands.
            if (item is ToolStripMenuItem { HasDropDownItems: true, ShowShortcutKeys: true,
                    ShortcutKeyDisplayString: { Length: > 0 } hint })
                TextRenderer.DrawText(e.Graphics, hint, e.TextFont, box,
                    Foreground(item, true), format ^ TextFormatFlags.Right);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            if (HighContrast) { base.OnRenderItemCheck(e); return; }
            var item = e.Item;
            var g = e.Graphics;
            float s = Scale(item);
            float x = e.ImageRectangle.Left + e.ImageRectangle.Width / 2f;
            var state = g.Save();
            g.TranslateTransform(x + (item.RightToLeft == RightToLeft.Yes ? -3 : 3) * s, item.Height / 2f);
            g.ScaleTransform(s, s);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var badge = new SolidBrush(Foreground(item));
            g.FillEllipse(badge, -7.5f, -7.5f, 15, 15);
            Tick(g, 0, 0, item.Pressed && item.Enabled ? Pine : OnPine);
            g.Restore(state);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            if (HighContrast || e.Item is not { } item || e.Direction is ArrowDirection.Up or ArrowDirection.Down)
            {
                base.OnRenderArrow(e);
                return;
            }
            float s = Scale(item);
            float x = e.ArrowRectangle.Left + e.ArrowRectangle.Width / 2f;
            float y = item.Height / 2f;
            float dx = e.Direction == ArrowDirection.Left ? -2 * s : 2 * s;
            using var pen = new Pen(Foreground(item, true), 1.6f * s)
                { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            var mode = e.Graphics.SmoothingMode;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.DrawLines(pen, new PointF[] { new(x - dx, y - 4 * s), new(x + dx, y), new(x - dx, y + 4 * s) });
            e.Graphics.SmoothingMode = mode;
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            if (HighContrast) { base.OnRenderSeparator(e); return; }
            int inset = (int)Math.Round(12 * Scale(e.Item));
            int y = e.Item.Height / 2;
            using var pen = new Pen(Line);
            e.Graphics.DrawLine(pen, inset, y, e.Item.Width - inset, y);
        }
    }
}
