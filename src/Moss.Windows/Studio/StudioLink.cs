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
        Color accent = HighContrast ? Pine : donate ? Color.FromArgb(185, 77, 56) : Color.FromArgb(163, 102, 18);
        if (hot) Round(g, new(1, 1, width - 2, 28), 6, Capture ? Mint : Linen);
        if (Focused && ShowFocusCues) FocusRing(g, new(1, 1, width - 2, 28), 6, Pine);
        using var ink = new SolidBrush(accent);
        var state = g.Save();
        g.TranslateTransform(6, 3);
        g.ScaleTransform(.8f, .8f);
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
        g.Restore(state);
        Label(g, Text, new(34, 0, width - 38, 30), hot ? Pine : Muted, 14, Face.Strong);
    }
}
