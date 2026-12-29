using static Moss.Windows.StudioArt;

namespace Moss.Windows;

internal sealed class StudioMore : Button
{
    private readonly StudioPopup menu = new() { ShowImageMargin = false };
    internal ToolStripMenuItem Keyboard { get; } = new();

    public StudioMore()
    {
        AccessibleName = "More options";
        AccessibleRole = AccessibleRole.ButtonDropDown;
        AccessibleDescription = "Keyboard preview, gestures and shortcuts.";
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
        SetTyping(false);
        menu.Items.Add(Keyboard);
        var help = new ToolStripMenuItem("Gestures")
        {
            ShortcutKeys = Keys.F1, ShortcutKeyDisplayString = "F1",
            AccessibleDescription = "Show gestures and keyboard shortcuts. F1."
        };
        help.Click += (_, _) => ShowGuide(this);
        menu.Items.Add(help);
        menu.Attach(this);
    }

    internal void SetTyping(bool typing)
    {
        Keyboard.Text = Keyboard.AccessibleName = typing ? "Done typing" : "Try keyboard";
        Keyboard.ShortcutKeyDisplayString = typing ? "Esc" : "";
        Keyboard.AccessibleDescription = typing
            ? "Return to your previous action. Escape."
            : "Type in the preview. Reduce motion keeps the keys still.";
    }

    internal static void ShowGuide(IWin32Window owner) => MessageBox.Show(owner,
        "In the preview\n" +
        "Click or rub the head to pet. Wiggle quickly for Dizzy.\n" +
        "Click beside the pet for the left paw, right-click for the right,\n" +
        "or middle-click for both. Space taps a paw.\n" +
        "Hold still above the pet, then move to guide the paws.\n" +
        "Drag right away or use the arrows to turn. Home faces forward.\n\n" +
        "Try keyboard\n" +
        "Choose Try keyboard in More options, then type or click in the preview.\n" +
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

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        if (!menu.ShouldOpen(e)) return;
        menu.Show(this, new Point(Width, Height), ToolStripDropDownDirection.BelowLeft);
        menu.Items[0].Select();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Paper);
        Prepare(g, ClientSize, 36, 36);
        if (menu.Visible || Hover(this)) Round(g, new(1, 0, 34, 32), 8, Sage);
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
