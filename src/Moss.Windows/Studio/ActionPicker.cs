using Moss.Core;
using static Moss.Windows.StudioArt;

namespace Moss.Windows;

internal class StudioButton : Button
{
    public bool Primary { get; init; }

    public StudioButton(string title)
    {
        Text = AccessibleName = title;
        BackColor = Pine;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Pine);
        int w = Primary ? 149 : 118;
        Prepare(g, ClientSize, w, 41);
        bool hot = Hover(this);
        bool down = Capture && hot;
        Color ink = Primary ? Pine : Paper;
        Color fill = Primary ? down ? Mint : hot ? Paper : Lime
            : Color.FromArgb(down ? 47 : hot ? 33 : 13, Paper);
        Round(g, new(1, 1, w - 2, 39), 10, fill, Primary ? fill : Color.FromArgb(145, Mint));
        if (Primary)
        {
            using var triangle = new SolidBrush(ink);
            g.FillPolygon(triangle, new Point[] { new(16, 15), new(25, 21), new(16, 27) });
            Label(g, Text, new(32, 0, 113, 41), ink, 13.5f, Face.Strong);
        }
        else
        {
            Label(g, Text, new(12, 0, 82, 41), ink, 14, Face.Strong);
            using var pen = new Pen(ink, 1.7f);
            g.DrawLines(pen, new Point[] { new(95, 19), new(100, 24), new(105, 19) });
        }
        if (Focused && ShowFocusCues) Round(g, new(4, 4, w - 8, 33), 7, Color.Transparent, ink, 1.5f);
    }
}

internal sealed class ActionPicker : StudioButton
{
    private readonly ContextMenuStrip menu = new() { ShowImageMargin = false, ShowCheckMargin = true };
    private readonly Dictionary<Act, ToolStripMenuItem> actions = [];
    private readonly Action<Act> choose;
    private Act current;

    public ActionPicker(Action<Act> choose) : base("Idle")
    {
        this.choose = choose;
        AccessibleRole = AccessibleRole.ButtonDropDown;
        AccessibleDescription = "Open to choose a preview action. Use the up and down arrows to browse.";
        // Short submenus also fit a compact desktop at high scaling.
        foreach (var action in Enum.GetValues<Act>())
        {
            string groupName = action switch
            {
                Act.Idle or Act.Sit or Act.Lie or Act.Sleep or Act.Wake or Act.Yawn or Act.Stretch => "Rest",
                Act.Walk or Act.Run or Act.Bound or Act.Jump or Act.Land or Act.Pounce => "Move",
                Act.Left or Act.Right or Act.Both or Act.Drag or Act.Kick or Act.Wave => "Paws",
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
        SelectAction(Act.Idle);
    }

    private void SelectAction(Act action)
    {
        actions[current].Checked = false;
        ((ToolStripMenuItem)actions[current].OwnerItem!).Checked = false;
        current = action;
        var item = actions[action];
        item.Checked = true;
        ((ToolStripMenuItem)item.OwnerItem!).Checked = true;
        Text = item.Text;
        AccessibleName = $"Preview action, {Text}";
        choose(action);
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        menu.Show(this, new Point(0, Height));
        actions[current].OwnerItem!.Select();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData is Keys.Down or Keys.Up)
        {
            int step = keyData == Keys.Down ? 1 : -1;
            SelectAction((Act)(((int)current + step + actions.Count) % actions.Count));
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
