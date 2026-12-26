using Moss.Windows;

internal static class MediaPopupChecks
{
    public static void Run()
    {
        var screen = SystemInformation.VirtualScreen;
        var area = new Rectangle(screen.Left - 1700, screen.Top - 1200, 1500, 1000);
        var pet = new Rectangle(area.Left + 720, area.Top + 480, 90, 90);
        using var popup = new MediaPopup(_ => throw new Exception("Unexpected media action"));
        var song = new MediaSnapshot(true, "Meter fixture", "Local", CanToggle: true);
        popup.Present(song, pet, area, 1);
        var form = Application.OpenForms.Cast<Form>().Single(f => f.AccessibleName == "Meter fixture · Local");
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
                for (int i = 0; i < 32; ++i)
                {
                    dirty = Rectangle.Empty;
                    popup.Present(state with { Level = (i + 1) % 2 }, pet, area, dpi);
                    if (dirty.IsEmpty || dirty.Right >= form.ClientSize.Width / 4 ||
                        !dirty.Contains((int)(56 * dpi), (int)(40 * dpi)))
                        throw new Exception("Meter update missed the bars or repainted the title");
                }
                popup.Hide();
                if (form.Visible || !string.IsNullOrEmpty(form.AccessibleName) ||
                    form.Controls.Cast<Control>().Any(c => !string.IsNullOrEmpty(c.AccessibleDescription)))
                    throw new Exception("Hidden media popup retained the last track description");
            }
        }
    }
}
