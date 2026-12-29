using Moss.Core;
using Moss.Windows;

internal static class StudioAccessibilityChecks
{
    public static void Run()
    {
        // Exercise real WinForms controls without showing a window or sending
        // keyboard input to the desktop.
        GridNavigation();
        SliderValues();
        LocalReactions();
        PortraitCache();
        Check(StudioArt.OnSwatch(Color.Gold) == Color.Black &&
            StudioArt.OnSwatch(Color.DarkBlue) == Color.White, "Swatch tick lost contrast");
    }

    private static void LocalReactions()
    {
        var current = new Preferences();
        using var studio = new StudioForm(current, next => current = next, _ => { }, _ => { });
        var page = studio.Controls.OfType<StudioPage>().Single(p => p.AccessibleName == "Settings");
        var switches = page.Controls.OfType<StudioSwitch>().ToDictionary(s => s.Text);
        var mic = switches["Mic reactions"];
        var shots = switches["Pocket screenshots"];
        Check(mic.Checked && shots.Checked && !string.IsNullOrEmpty(mic.AccessibleDescription) &&
            !string.IsNullOrEmpty(shots.AccessibleDescription), "Missing local reaction controls or help");
        foreach (Control item in page.Controls)
        {
            Check(page.ClientRectangle.Contains(item.Bounds), $"Settings clipped {item.Text}");
            Check(!page.Controls.Cast<Control>().Any(other => other != item && other.Bounds.IntersectsWith(item.Bounds)),
                $"Settings overlap at {item.Text}");
        }

        var click = typeof(CheckBox).GetMethod("OnClick", System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Instance)!;
        click.Invoke(mic, [EventArgs.Empty]);
        Check(!current.MicReactions && current.PocketScreenshots && current.WorkAlong, "Mic toggle affected other options");
        click.Invoke(shots, [EventArgs.Empty]);
        Check(!current.MicReactions && !current.PocketScreenshots, "Could not turn off screenshot collection");
        studio.Sync(current with { MicReactions = true });
        Check(mic.Checked && !shots.Checked, "Resync linked two independent features");
    }

    private static void GridNavigation()
    {
        using var grid = new Panel();
        var tiles = Roster.Companions.Take(11).Select((pet, i) =>
            new ChoiceTile(pet, () => new Bitmap(4, 4), 4, 119, 99) { TabIndex = i }).ToArray();
        grid.Controls.AddRange(tiles);
        tiles[7].Checked = true;
        int clicks = 0;
        foreach (var tile in tiles) tile.Click += (_, _) => clicks++;

        Go(7, Keys.Down, 3);
        Go(3, Keys.Up, 7);
        Go(7, Keys.End, 10);
        Go(10, Keys.Down, 2);
        Go(2, Keys.Home, 0);
        tiles[4].Enabled = false;
        Go(0, Keys.Down, 8);
        Go(8, Keys.Up, 0);
        Go(0, Keys.Left, 10);
        Go(10, Keys.Right, 0);

        void Go(int from, Keys key, int to)
        {
            int before = clicks;
            StudioKey.Press(tiles[from], key);
            Check(clicks == before + 1 && tiles.Single(t => t.Checked) == tiles[to],
                $"From tile {from}, {key} should select tile {to} exactly once");
        }
    }

    private static void SliderValues()
    {
        foreach (var unit in new[] { "%", " px" })
        {
            int changes = 0;
            using var panel = new Panel();
            var slider = new StudioSlider("Size", 36, 160, unit, n =>
            {
                panel.Controls.OfType<StudioSlider>().Single().Value = n;
                changes++;
            }) { Value = 56 };
            panel.Controls.Add(slider);
            StudioKey.Press(slider, Keys.PageUp);
            var reader = slider.AccessibilityObject;
            Check(slider.TabStop && reader.Role == AccessibleRole.Slider && reader.Name == "Size" &&
                reader.Value == $"66{unit}", "Slider did not expose its current value with units");
            reader.Value = $"123{unit}";
            Check(slider.Value == 123, "Slider could not read its own accessible value format");
            StudioKey.Press(slider, Keys.Home);
            StudioKey.Press(slider, Keys.Left);
            Check(slider.Value == 36 && changes == 3, "Slider repeated an update at its lower limit");
            StudioKey.Press(slider, Keys.End);
            reader.Value = "165";
            reader.Value = "invalid";
            slider.Enabled = false;
            reader.Value = "54";
            Check(slider.Value == 160 && changes == 4, "Invalid, duplicate or disabled slider update");
        }
    }

    private static void PortraitCache()
    {
        foreach (var pet in new[] { Roster.Companions.First(), Roster.Companions.First(p => p.Guest) })
        {
            int renders = 0;
            using var tile = new ChoiceTile(pet, () =>
            {
                renders++;
                return new Bitmap(12, 16);
            }, 4, 119, 99);
            tile.SetStyle(new() { Anime = true });
            Check(renders == 0, "Hidden portrait rendered before its first paint");
            foreach (float scale in new[] { 1f, 1.25f, 1.5f, 2f })
            {
                tile.Size = Size.Round(new SizeF(119 * scale, 99 * scale));
                using var bitmap = new Bitmap(tile.Width, tile.Height);
                tile.DrawToBitmap(bitmap, tile.ClientRectangle);
                Check(bitmap.GetPixel(0, 0).ToArgb() == StudioArt.Paper.ToArgb(),
                    "Tile paint did not clear its background");
            }
            Check(renders == 1, "A resize discarded a reusable gallery crop");
            using var frame = new Bitmap(tile.Width, tile.Height);
            tile.SetStyle(new() { Anime = true, Sculpted = true, Outfit = Outfit.Sweater, Mittens = true });
            tile.DrawToBitmap(frame, tile.ClientRectangle);
            tile.SetStyle(new() { Anime = true });
            tile.DrawToBitmap(frame, tile.ClientRectangle);
            Check(renders == 2, "Gallery cache ignored the effective renderer");
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
