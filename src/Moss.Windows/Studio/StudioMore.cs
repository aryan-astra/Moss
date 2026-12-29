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
        AccessibleDescription = "Gestures, keyboard shortcuts, GitHub and support";
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
        var help = new ToolStripMenuItem("Gestures and shortcuts") { ShortcutKeyDisplayString = "F1" };
        help.Click += (_, _) => ShowGuide(this);
        menu.Items.Add(help);
        menu.Items.Add(new ToolStripSeparator());
        Link("Star on GitHub", "https://github.com/aryan-astra/Moss");
        Link("Donate", "https://buymeacoffee.com/ryanlovescaffeine");
    }

    internal static void ShowGuide(IWin32Window owner) => MessageBox.Show(owner,
        "In the preview\n" +
        "Click or rub the head to pet. Wiggle quickly for Dizzy.\n" +
        "Click beside the pet for the left paw, right-click for the right,\n" +
        "or middle-click for both. Space taps a paw.\n" +
        "Hold still above the pet, then move to guide the paws.\n" +
        "Drag right away or use the arrows to turn. Home faces forward.\n\n" +
        "Try keyboard\n" +
        "Type or click in the focused preview to move the paws.\n" +
        "Escape returns to your action. Reduce motion keeps the keys still.\n\n" +
        "Night light\n" +
        "Tug the bulb sharply downward to switch Windows Night light.\n" +
        "Slide the ridged plate along the top edge to move the mount.\n" +
        "Pull slowly to stretch the chain. Park the bulb at the magnet.\n\n" +
        "File pocket\n" +
        "Drop local files from Explorer on your desktop pet.\n" +
        "Click the pet or pocket to copy or share the files.\n" +
        "The pocket empties when Moss closes. Originals stay in place.\n\n" +
        "Studio shortcuts\n" +
        "Ctrl+Tab or Ctrl+1–4    Switch sections\n" +
        "Up or Down    Change the preview when Action has focus\n" +
        "Ctrl+Alt+Shift+M    Pause or resume when available\n" +
        "Escape    Close Studio",
        "Moss gestures and shortcuts", MessageBoxButtons.OK, MessageBoxIcon.Information);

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
