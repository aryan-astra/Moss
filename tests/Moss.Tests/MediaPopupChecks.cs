using Moss.Windows;

internal static class MediaPopupChecks
{
    public static void Run()
    {
        var screen = SystemInformation.VirtualScreen;
        var area = new Rectangle(screen.Left - 1700, screen.Top - 1200, 1500, 1000);
        var pet = new Rectangle(area.Left + 720, area.Top + 480, 90, 90);
        using var popup = new MediaPopup(_ => throw new Exception("Unexpected media action"));
        var anonymous = new MediaSnapshot(true, "A site is playing media", "Chrome", "Chrome");
        popup.Present(anonymous, pet, area, 1);
        if (popup.Visible) throw new Exception("Audio without a title or commands displayed a player");
        var song = new MediaSnapshot(true, "Meter fixture", "Local", "Chrome", CanToggle: true);
        popup.Present(song, pet, area, 1);
        var form = Application.OpenForms.Cast<Form>().Single(f => f.AccessibleName == "Meter fixture · Local");
        var buttons = form.Controls.Cast<Control>().ToArray();
        foreach (int x in new[] { area.Left, area.Right - pet.Width })
        {
            var edge = pet with { X = x };
            popup.Present(song, edge, area, 1.5f);
            if (!area.Contains(popup.Bounds) || popup.Bounds.Bottom != pet.Bottom ||
                popup.Bounds.Left < edge.Right && popup.Bounds.Right > edge.Left)
                throw new Exception("Player did not sit beside the pet on a negative-coordinate monitor");
        }
        popup.Present(anonymous with { CanToggle = true, Playing = false }, pet, area, 1);
        if (!popup.Visible || form.AccessibleName != "Playback controls" ||
            buttons.Single(b => b.Visible).AccessibleName != "Play" || buttons.Any(b => b.Enabled != b.Visible))
            throw new Exception("Missing tags should leave only genuine controls");
        int compactWidth = popup.Bounds.Width;
        popup.Present(song with { CanNext = true, CanPrevious = true }, pet, area, 1);
        if (buttons.Count(b => b.Enabled && b.Visible) != 3 || buttons.Any(b => !form.ClientRectangle.Contains(b.Bounds)) ||
            !buttons.Any(b => b.AccessibleName == "Pause") || popup.Bounds.Width <= compactWidth)
            throw new Exception("Full track controls were not reachable");
        Rectangle dirty = Rectangle.Empty;
        form.Invalidated += (_, e) => dirty = e.InvalidRect;
        foreach (float dpi in new[] { 1f, 1.25f, 2f })
        {
            foreach (bool controls in new[] { true, false })
            {
                var state = song with { CanToggle = controls };
                popup.Present(state, pet, area, dpi);
                if (form.AccessibleName != "Meter fixture · Local")
                    throw new Exception("Media popup did not restore the title on reopen");
                if (buttons.Count(b => b.Visible) != (controls ? 1 : 0))
                    throw new Exception("Player exposed a command the app does not support");
                for (int i = 0; i < 32; ++i)
                {
                    dirty = Rectangle.Empty;
                    popup.Present(state with { Level = (i + 1) % 2 }, pet, area, dpi);
                    if (dirty.IsEmpty || dirty.Right > Math.Ceiling(61 * dpi) ||
                        !dirty.Contains((int)(56 * dpi), (int)(40 * dpi)))
                        throw new Exception("Meter update missed the bars or repainted the title");
                }
                dirty = Rectangle.Empty;
                popup.Present(state with { Level = 1 }, pet, area, dpi, reducedMotion: true);
                if (!dirty.IsEmpty) throw new Exception("The record animated with reduced motion enabled");
                popup.Hide();
                if (form.Visible || !string.IsNullOrEmpty(form.AccessibleName) ||
                    form.Controls.Cast<Control>().Any(c => !string.IsNullOrEmpty(c.AccessibleDescription)))
                    throw new Exception("Hidden media popup retained the last track description");
            }
        }
        popup.Present(song, pet, area, 1);
        popup.Present(anonymous, pet, area, 1);
        if (popup.Visible || !string.IsNullOrEmpty(form.AccessibleName))
            throw new Exception("The previous song persisted after losing transport and metadata");
    }
}
