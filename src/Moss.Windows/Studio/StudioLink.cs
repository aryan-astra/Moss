using System.ComponentModel;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using static Moss.Windows.StudioArt;

namespace Moss.Windows;

internal sealed class StudioLink : Button
{
    private readonly bool donate;
    internal string Address { get; }

    public StudioLink(string text, string address, bool donate = false)
    {
        this.donate = donate;
        Address = address;
        AccessibleName = Text = text;
        AccessibleRole = AccessibleRole.Link;
        AccessibleDescription = $"Open {address} in your browser";
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        try
        {
            using var browser = Process.Start(new ProcessStartInfo(Address) { UseShellExecute = true });
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException)
        {
            MessageBox.Show(this, $"Moss couldn't open a browser. Visit {Address}", Text,
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Paper);
        int width = donate ? 99 : 145;
        Prepare(g, ClientSize, width, 30);
        bool hot = Hover(this);
        Color baseColor = donate ? Color.FromArgb(255, 230, 214) : Color.FromArgb(255, 240, 196);
        Color accent = donate ? Color.FromArgb(185, 77, 56) : Color.FromArgb(177, 114, 25);
        Round(g, new(1, 1, width - 2, 28), 14, hot ? Pine : baseColor,
            Focused && ShowFocusCues ? Pine : hot ? Pine : Color.FromArgb(70, accent),
            Focused && ShowFocusCues ? 2 : 1);
        using var ink = new SolidBrush(hot ? baseColor : accent);
        if (donate)
        {
            using var heart = new GraphicsPath();
            heart.AddBezier(20, 22, 2, 11, 16, 3, 20, 11);
            heart.AddBezier(20, 11, 24, 3, 38, 11, 20, 22);
            g.FillPath(ink, heart);
        }
        else
        {
            g.FillPolygon(ink, new PointF[] { new(20, 6), new(22.5f, 12), new(29, 12.5f),
                new(24, 17), new(25.5f, 23), new(20, 20), new(14.5f, 23), new(16, 17),
                new(11, 12.5f), new(17.5f, 12) });
        }
        Label(g, Text, new(34, 0, width - 38, 30), hot ? Paper : Ink, 14, Face.Strong);
    }
}
