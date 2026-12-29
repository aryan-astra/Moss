using System.Numerics;
using System.Runtime.InteropServices;
using Moss.Core;
using Moss.Windows;

internal static class ExplorerHintChecks
{
    public static void Run()
    {
        Rectangle work = new(-1500, -800, 1500, 800);
        Rectangle pet = new(-735, -425, 80, 92);
        Rectangle tip = new(-700, -356, 255, 60);
        var cursor = new Point(tip.Left, tip.Top - 10);
        int source = 0, probes = 0;
        var guard = new ExplorerHint(_ => { source++; return 7; }, (t, p, _) =>
        {
            probes++;
            if (p != cursor || t != 7) throw new Exception("Probed the wrong window");
            return tip;
        });
        var step = new FollowerFrame(new(-695, -350), new Pose(Act.Idle), 0);
        FollowerFrame visible = step;
        Vector2 Update(double now, double still, bool reduced = false)
        {
            visible = guard.Update(step, cursor, pet, work, 1, now, still, .016f, reduced);
            return visible.Origin - step.Origin;
        }
        for (int i = 0; i < 200; ++i)
            if (Update(.001 * i, 0) != default) throw new Exception("Moving cursor displaced the pet");
        if (source != 0 || probes != 0) throw new Exception("Polled windows during pointer motion");
        var first = Update(.6, .4);
        Check(first.Y is < 0 and > -33, "No smooth exit from the tooltip");
        for (int i = 1; i <= 60; ++i) Update(.6 + i / 60d, .4 + i / 60d);
        Check(source == 1 && probes is >= 8 and <= 11, "File hover was scanned at animation speed");
        var settled = Update(1.62, 1.42);
        Check(settled == new Vector2(0, -33), "Ignored the nearest clear edge");
        Check(Update(1.79, 0) == settled, "Moved back over a fading tooltip");
        Check(Update(2.12, 0, true) == default, "Held on to an old tooltip");
        Check(Update(2.45, .33, true) == settled, "Reduced motion animated an exit");
        var expected = step with { Origin = step.Origin + settled };
        Check(visible == expected, "The held frame lost its visible position");
        guard.Reset();
        CheckHandoff(visible, expected.Origin);
        Check(!guard.Shifted && Update(2.46, 0) == default, "An interaction kept its old offset");
        int lookups = 0;
        var other = new ExplorerHint(_ => { lookups++; return 0; },
            (_, _, _) => throw new Exception("Enumerated unrelated windows"));
        for (int i = 0; i < 100; i++) other.Update(step, cursor, pet, work, 1, i, i, .016f, false);
        Check(lookups == 1, "Ordinary non-shell hover should only check once");

        foreach (var pos in new[] { work.Location, new Point(-80, -92), new Point(-780, -95), pet.Location })
        {
            var rect = new Rectangle(pos, pet.Size);
            var buffer = Rectangle.Inflate(rect, 5, 5);
            var escape = ExplorerHint.Clearance(rect, buffer, work, 9);
            rect.Offset((int)escape.X, (int)escape.Y);
            Check(work.Contains(rect) && !rect.IntersectsWith(buffer), "Escaped a display edge");
        }
        Check(ExplorerHint.Clearance(pet, work, work, 10) == default, "Pushed a pet offscreen");
        CheckNativeTip();
    }

    static void CheckHandoff(FollowerFrame visible, Vector2 expected)
    {
        var touch = new Affection();
        var center = expected - new Vector2(0, 40);
        var head = new RectangleF(center.X - 15, center.Y - 15, 30, 30);
        var options = new Preferences();
        touch.TryStep(new(center + Vector2.UnitX * 60), head, visible, options, 1, .016f, out _);
        Check(touch.TryStep(new(center + Vector2.UnitX * 20), head, visible, options, 1, .016f, out var hover)
            && hover.Origin == expected && !touch.Touching, "Approaching the shifted pet moved its head");
        Check(touch.TryStep(new(center, Pressed: Buttons.Left), head, hover, options, 1, .016f, out var pat)
            && pat.Origin == expected && pat.Pose.Action == Act.Pat, "A pat moved the shifted pet");
    }

    static void CheckNativeTip()
    {
        // A real, empty common control on this thread, away from every
        // display. No Explorer instance, file data, input or settings.
        var screen = SystemInformation.VirtualScreen;
        var pt = new Point(screen.Left - 1800, screen.Top - 1200);
        var hint = new ExplorerHint();
        // NativeWindow.CreateHandle would register a WinForms-prefixed
        // class instead of the shell's native common-control class.
        nint tip = CreateWindowExW(0x08000080, "tooltips_class32", null, 0x80000010,
            pt.X, pt.Y, 264, 62, 0, 0, 0, 0);
        Check(tip != 0, "Failed to create an offscreen common control");
        try
        {
            uint thread = GetCurrentThreadId();
            Check(hint.Find(thread, pt, 72).IsEmpty, "Found a hidden tooltip");
            Check(SetWindowPos(tip, 0, pt.X, pt.Y, 264, 62, 0x54), "Offscreen window setup failed");
            Check(hint.Find(thread, pt, 72).Contains(pt), "Failed to locate a native file tip");
            Check(hint.Find(thread, screen.Location, 72).IsEmpty, "A distant tooltip caused interference");
        }
        finally { DestroyWindow(tip); }
    }

    static void Check(bool ok, string why)
    {
        if (!ok) throw new Exception(why);
    }

    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern nint CreateWindowExW(uint ex, string name, string? text, uint style,
        int x, int y, int w, int h, nint owner, nint menu, nint module, nint data);
    [DllImport("user32.dll")] static extern bool DestroyWindow(nint window);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint window, nint after, int x, int y, int w, int h, uint flags);
}
