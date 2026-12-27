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

internal sealed class GestureButton : Button
{
    private readonly Act action;

    public GestureButton(Act action, string instruction)
    {
        this.action = action;
        Text = instruction;
        AccessibleName = $"Preview {action}";
        AccessibleDescription = instruction;
        BackColor = Pine;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Pine);
        Prepare(g, ClientSize, 276, 32);
        Label(g, Text, new(0, 0, 181, 32), Paper, 14.5f);
        bool hot = Hover(this) || Focused && ShowFocusCues;
        Round(g, new(184, 2, 91, 28), 14, hot ? Lime : Color.FromArgb(25, Mint), hot ? Lime : Mint);
        Label(g, action.ToString(), new(219, 1, 52, 29), hot ? Pine : Paper, 14.5f, Face.Strong);
        if (action == Act.Pat)
        {
            using var heart = new System.Drawing.Drawing2D.GraphicsPath();
            heart.AddBezier(205, 23, 189, 12, 202, 5, 205, 12);
            heart.AddBezier(205, 12, 208, 5, 221, 12, 205, 23);
            using var blush = new SolidBrush(hot ? Color.IndianRed : Color.LightSalmon);
            g.FillPath(blush, heart);
        }
        else
        {
            using var star = new SolidBrush(hot ? Pine : Color.Wheat);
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
        MarkSelected(Act.Idle);
    }

    public void SelectAction(Act action)
    {
        MarkSelected(action);
        choose(action);
    }

    private void MarkSelected(Act action)
    {
        actions[current].Checked = false;
        ((ToolStripMenuItem)actions[current].OwnerItem!).Checked = false;
        current = action;
        var item = actions[action];
        item.Checked = true;
        ((ToolStripMenuItem)item.OwnerItem!).Checked = true;
        Text = item.Text;
        AccessibleName = $"Preview action, {Text}";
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
