using System.ComponentModel;
using System.Drawing.Drawing2D;
using Moss.Core;
using static Moss.Windows.StudioArt;

namespace Moss.Windows;

internal class StudioButton : Button
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Primary { get; init; }
    protected virtual bool Expanded => false;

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
        bool hot = Enabled && (Expanded || Hover(this));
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
            Label(g, "Action", new(14, 0, 49, h), Muted, 14);
            using var divider = new Pen(Line);
            g.DrawLine(divider, 66, 11, 66, 31);
            Label(g, Text, new(78, 0, 101, h), ink, 15, Face.Strong);
            Round(g, new(181, 10, 23, 22), 7, Expanded ? Pine : hot ? Mint : Sage);
            using var pen = new Pen(Expanded ? OnPine : Pine, 1.8f)
                { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            int dy = Expanded ? -2 : 2;
            g.DrawLines(pen, new Point[] { new(188, 21 - dy), new(192, 21 + dy), new(196, 21 - dy) });
        }
        if (Focused && ShowFocusCues) FocusRing(g, new(5, 5, w - 10, h - 10), 8, ink);
    }
}

internal sealed class ActionPicker : StudioButton
{
    internal StudioPopup Menu { get; } = new()
    {
        AccessibleName = "Preview actions",
        ShowImageMargin = false,
        ShowCheckMargin = true
    };
    protected override bool Expanded => Menu.Visible;
    private readonly Dictionary<Act, ToolStripMenuItem> actions = [];
    private readonly List<Act?> order = [];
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
        AccessibleDescription = "Press Enter to browse actions. Use Up or Down to preview the previous or next action.";
        // Keep arrow navigation in the same order as the menu, independent of enum ordinals.
        foreach (var category in Enum.GetValues<Act>().GroupBy(Category))
        {
            var group = new ToolStripMenuItem(category.Key) { Name = category.Key };
            Menu.Items.Add(group);
            foreach (var action in category)
            {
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
                order.Add(action);
            }
        }
        Menu.Items.Add(new ToolStripSeparator());
        Menu.Items.Add(work);
        order.Add(null);
        work.Click += (_, _) => SelectAction(null);
        MarkSelected(Act.Idle);
        Menu.Attach(this);
    }

    private static string Category(Act action) => action switch
    {
        Act.Idle or Act.Sit or Act.Lie or Act.Sleep or Act.Wake or Act.Yawn or Act.Stretch => "Rest",
        Act.Walk or Act.Run or Act.Bound or Act.Jump or Act.Land or Act.Pounce => "Move",
        Act.Left or Act.Right or Act.Both or Act.Drag or Act.Kick or Act.Wave => "Paws",
        Act.Pat or Act.Dizzy => "Petting",
        Act.Groom or Act.Sniff or Act.Purr or Act.Speak or Act.Shake or Act.Busy => "Expressions",
        _ => "Play"
    };

    public void SelectAction(Act? action)
    {
        MarkSelected(action);
        choose(action);
    }

    private ToolStripMenuItem Selected => current is Act action ? actions[action] : work;

    private void MarkSelected(Act? action)
    {
        if (current == action) return;
        var next = action is Act act ? actions[act] : work;
        Selected.Checked = false;
        if (Selected.OwnerItem is ToolStripMenuItem previous && previous != next.OwnerItem)
        {
            previous.Checked = false;
            previous.ShortcutKeyDisplayString = "";
            previous.AccessibleName = previous.Text;
        }
        current = action;
        next.Checked = true;
        if (next.OwnerItem is ToolStripMenuItem group)
        {
            group.Checked = true;
            group.ShortcutKeyDisplayString = next.Text;
            group.AccessibleName = $"{group.Text}, current action {next.Text}";
        }
        Text = next.Text;
        AccessibleName = action.HasValue ? $"Preview action, {Text}" : "Work along, preview only";
        if (IsHandleCreated) AccessibilityNotifyClients(AccessibleEvents.NameChange, -1);
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        if (!Menu.ShouldOpen(e)) return;
        var area = Screen.FromControl(this).WorkingArea;
        var bounds = RectangleToScreen(ClientRectangle);
        int gap = Math.Max(2, Height / 10);
        int below = area.Bottom - bounds.Bottom;
        bool above = below < Menu.PreferredSize.Height + gap && bounds.Top - area.Top > below;
        Menu.Show(this, new Point(0, above ? -gap : Height + gap),
            above ? ToolStripDropDownDirection.AboveRight : ToolStripDropDownDirection.BelowRight);
        (Selected.OwnerItem ?? Selected).Select();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData is Keys.Down or Keys.Up)
        {
            int step = keyData == Keys.Down ? 1 : -1;
            int next = (order.IndexOf(current) + step + order.Count) % order.Count;
            SelectAction(order[next]);
            return true;
        }
        if (keyData != Keys.F4 && keyData != (Keys.Alt | Keys.Down))
            return base.ProcessCmdKey(ref msg, keyData);
        PerformClick();
        return true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Menu.Dispose();
        base.Dispose(disposing);
    }
}
