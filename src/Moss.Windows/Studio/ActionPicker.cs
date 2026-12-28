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
        int w = Primary ? 268 : 216, h = Primary ? 46 : 42;
        Prepare(g, ClientSize, w, h);
        bool hot = Enabled && Hover(this);
        Color ink = !Enabled ? Muted : Primary ? OnPine : Ink;
        Color fill = !Enabled ? Sage : Primary ? hot && !Capture ? Leaf : Pine : hot ? Capture ? Mint : Sage : Paper;
        Round(g, new(1, 1, w - 2, h - 2), 12, fill, Primary && Enabled ? fill : hot ? Pine : Line);
        if (Primary)
        {
            if (Enabled)
            {
                using var triangle = new SolidBrush(ink);
                g.FillPolygon(triangle, new Point[] { new(65, 17), new(75, 23), new(65, 29) });
            }
            Label(g, Text, new(Enabled ? 16 : 0, 0, w, h), ink, 16, Face.Strong, StringAlignment.Center);
        }
        else
        {
            Label(g, "Action", new(14, 0, 52, h), Muted, 14);
            Label(g, Text, new(68, 0, 113, h), ink, 15, Face.Strong, StringAlignment.Far);
            using var pen = new Pen(ink, 1.7f);
            g.DrawLines(pen, new Point[] { new(191, 19), new(196, 24), new(201, 19) });
        }
        if (Focused && ShowFocusCues) FocusRing(g, new(5, 5, w - 10, h - 10), 8, ink);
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
        AccessibleDescription = "Watch your companion type and use a mouse in the preview."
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
