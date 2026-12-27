using System.ComponentModel;
using Moss.Core;
using static Moss.Windows.StudioArt;

namespace Moss.Windows;

internal class StudioButton : Button
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Primary { get; init; }

    public StudioButton(string title)
    {
        Text = AccessibleName = title;
        BackColor = Linen;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Linen);
        int w = Primary ? 149 : 118;
        Prepare(g, ClientSize, w, 41);
        if (Primary && !Enabled)
        {
            Round(g, new(1, 1, w - 2, 39), 10, Sage, Line);
            Round(g, new(11, 14, 21, 14), 3, Paper, Leaf, 1.5f);
            using var key = new SolidBrush(Leaf);
            for (int i = 0; i < 4; i++)
                g.FillRectangle(key, 14 + 4 * i, 18, 2.5f, 2.5f);
            g.FillRectangle(key, 16, 23, 11, 2);
            Label(g, Text, new(39, 0, 107, 41), Muted, 14, Face.Strong);
            return;
        }
        bool hot = Hover(this);
        bool down = Capture && hot;
        Color ink = Primary ? OnPine : Ink;
        Color fill = Primary ? hot && !down ? Leaf : Pine : down ? Mint : hot ? Sage : Paper;
        Round(g, new(1, 1, w - 2, 39), 10, fill, Primary ? fill : hot ? Pine : Muted);
        if (Primary)
        {
            using var triangle = new SolidBrush(ink);
            g.FillPolygon(triangle, new Point[] { new(13, 14), new(23, 21), new(13, 28) });
            Label(g, Text, new(30, 0, 115, 41), ink, 14, Face.Strong);
        }
        else
        {
            Label(g, Text, new(12, 0, 82, 41), ink, 15, Face.Strong);
            using var pen = new Pen(ink, 1.7f);
            g.DrawLines(pen, new Point[] { new(95, 19), new(100, 24), new(105, 19) });
        }
        if (Focused && ShowFocusCues) FocusRing(g, new(5, 5, w - 10, 31), 6, ink);
    }
}

internal sealed class GestureButton : Button
{
    private readonly Act action;

    public GestureButton(Act action, string instruction)
    {
        this.action = action;
        Text = instruction;
        AccessibleName = $"Preview {action}";
        AccessibleDescription = instruction;
        BackColor = Linen;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Linen);
        Prepare(g, ClientSize, 276, 32);
        Label(g, Text, new(0, 0, 181, 32), Ink, 14.5f);
        bool hot = Hover(this);
        Round(g, new(184, 2, 91, 28), 10, hot ? Capture ? Mint : Sage : Paper, hot ? Pine : Muted);
        Label(g, action.ToString(), new(219, 1, 52, 29), Ink, 15, Face.Strong);
        if (Focused && ShowFocusCues) FocusRing(g, new(185, 3, 89, 26), 9, Pine);
        if (action == Act.Pat)
        {
            using var heart = new System.Drawing.Drawing2D.GraphicsPath();
            heart.AddBezier(205, 23, 189, 12, 202, 5, 205, 12);
            heart.AddBezier(205, 12, 208, 5, 221, 12, 205, 23);
            using var blush = new SolidBrush(HighContrast ? Ink : Color.FromArgb(196, 76, 73));
            g.FillPath(blush, heart);
        }
        else
        {
            using var star = new SolidBrush(HighContrast ? Ink : Color.FromArgb(166, 102, 19));
            using var orbit = new Pen(star, 1.7f);
            g.DrawArc(orbit, 197, 12, 17, 8, 30, 283);
            g.FillPolygon(star, new Point[] { new(212, 6), new(214, 10), new(218, 12), new(214, 14),
                new(212, 18), new(210, 14), new(206, 12), new(210, 10) });
        }
    }
}

internal sealed class ActionPicker : StudioButton
{
    private readonly ContextMenuStrip menu = new() { ShowImageMargin = false, ShowCheckMargin = true };
    private readonly Dictionary<Act, ToolStripMenuItem> actions = [];
    // A demonstration has no desktop Act. Keep it outside the action enum.
    private readonly ToolStripMenuItem work = new("Work along")
    {
        ShortcutKeyDisplayString = "Preview only",
        AccessibleDescription = "Watch your companion type and use a mouse in the meadow."
    };
    private readonly Action<Act?> choose;
    private Act? current;

    public ActionPicker(Action<Act?> choose) : base("Idle")
    {
        this.choose = choose;
        AccessibleRole = AccessibleRole.ButtonDropDown;
        AccessibleDescription = "Press Enter to open the action menu. Use Up or Down to try the previous or next action.";
        // Short submenus also fit a compact desktop at high scaling.
        foreach (var action in Enum.GetValues<Act>())
        {
            string groupName = action switch
            {
                Act.Idle or Act.Sit or Act.Lie or Act.Sleep or Act.Wake or Act.Yawn or Act.Stretch => "Rest",
                Act.Walk or Act.Run or Act.Bound or Act.Jump or Act.Land or Act.Pounce => "Move",
                Act.Left or Act.Right or Act.Both or Act.Drag or Act.Kick or Act.Wave => "Paws",
                Act.Pat or Act.Dizzy => "Petting",
                Act.Groom or Act.Sniff or Act.Purr or Act.Speak or Act.Shake or Act.Busy => "Expressions",
                _ => "Play"
            };
            if (menu.Items[groupName] is not ToolStripMenuItem group)
            {
                group = new ToolStripMenuItem(groupName) { Name = groupName };
                menu.Items.Add(group);
            }
            var item = new ToolStripMenuItem(action switch
            {
                Act.Left => "Left paw",
                Act.Right => "Right paw",
                Act.Both => "Both paws",
                Act.Lie => "Lie down",
                Act.Wake => "Wake up",
                _ => action.ToString()
            });
            item.Click += (_, _) => SelectAction(action);
            group.DropDownItems.Add(item);
            actions.Add(action, item);
        }
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(work);
        work.Click += (_, _) => SelectAction(null);
        MarkSelected(Act.Idle);
    }

    public void SelectAction(Act? action)
    {
        MarkSelected(action);
        choose(action);
    }

    private ToolStripMenuItem Selected => current is Act action ? actions[action] : work;

    private void MarkSelected(Act? action)
    {
        Selected.Checked = false;
        if (Selected.OwnerItem is ToolStripMenuItem previous) previous.Checked = false;
        current = action;
        Selected.Checked = true;
        if (Selected.OwnerItem is ToolStripMenuItem group) group.Checked = true;
        Text = Selected.Text;
        AccessibleName = action.HasValue ? $"Preview action, {Text}" : "Work along, preview only";
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        menu.Show(this, new Point(0, Height));
        (Selected.OwnerItem ?? Selected).Select();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData is Keys.Down or Keys.Up)
        {
            int step = keyData == Keys.Down ? 1 : -1;
            int count = actions.Count + 1;
            int index = current is Act action ? (int)action : actions.Count;
            int next = (index + step + count) % count;
            SelectAction(next == actions.Count ? null : (Act)next);
            return true;
        }
        if (keyData != Keys.F4 && keyData != (Keys.Alt | Keys.Down))
            return base.ProcessCmdKey(ref msg, keyData);
        PerformClick();
        return true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) menu.Dispose();
        base.Dispose(disposing);
    }
}
