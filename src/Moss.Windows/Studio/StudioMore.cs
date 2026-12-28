using System.ComponentModel;
using System.Diagnostics;
using static Moss.Windows.StudioArt;

namespace Moss.Windows;

internal sealed class StudioMore : Button
{
    private readonly ContextMenuStrip menu = new() { ShowImageMargin = false };
    internal IEnumerable<string> Addresses => menu.Items.OfType<ToolStripMenuItem>()
        .Select(link => link.Tag).OfType<string>();

    public StudioMore()
    {
        AccessibleName = "More options";
        AccessibleRole = AccessibleRole.ButtonDropDown;
        AccessibleDescription = "Keyboard shortcuts, GitHub and support";
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
        var help = new ToolStripMenuItem("Keyboard and gestures");
        help.Click += (_, _) => MessageBox.Show(this,
            "Ctrl+Tab or Ctrl+1–4    Switch sections\nEscape    Close Studio\n" +
            "Ctrl+Alt+Shift+M    Pause or resume when available\n\n" +
            "In the preview\n" +
            "Left and right arrows    Turn the pet\nHome    Face forward\nSpace    Tap a paw\n" +
            "Click or rub the head to pet. Wiggle to make your pet dizzy.\n" +
            "Hold still to reach, then move to guide the paws.\nDrag the preview to turn.",
            "Moss controls", MessageBoxButtons.OK, MessageBoxIcon.Information);
        menu.Items.Add(help);
        menu.Items.Add(new ToolStripSeparator());
        Link("Star on GitHub", "https://github.com/aryan-astra/Moss");
        Link("Donate", "https://buymeacoffee.com/ryanlovescaffeine");
    }

    private void Link(string title, string address)
    {
        var item = new ToolStripMenuItem(title) { Tag = address, AccessibleDescription = $"Open {address} in your browser" };
        item.Click += (_, _) =>
        {
            try
            {
                using var browser = Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });
            }
            catch (Exception error) when (error is Win32Exception or InvalidOperationException)
            {
                MessageBox.Show(this, $"Moss couldn't open a browser. Visit {address}", title,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        };
        menu.Items.Add(item);
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        menu.Show(this, new Point(Width, Height), ToolStripDropDownDirection.BelowLeft);
        menu.Items[0].Select();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Paper);
        Prepare(g, ClientSize, 36, 36);
        if (Hover(this)) Round(g, new(1, 0, 34, 32), 8, Sage);
        using var ink = new SolidBrush(Pine);
        for (int x = 9; x < 28; x += 7) g.FillEllipse(ink, x, 14, 4, 4);
        if (Focused && ShowFocusCues) FocusRing(g, new(2, 2, 32, 28), 7, Pine);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) menu.Dispose();
        base.Dispose(disposing);
    }
}
