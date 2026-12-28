using Moss.Core;
using Moss.Windows;

internal static class StyleControlChecks
{
    public static void Run()
    {
        var initial = new Preferences { Anime = true, Coat = Coat.Cocoa, ReducedMotion = true, Sound = false };
        var changes = new List<Preferences>();
        using var studio = new StudioForm(initial, changes.Add, _ => throw new Exception(), _ => throw new Exception());
        var scene = studio.Controls.OfType<PetScene>().Single();
        studio.Controls.OfType<HeadphonePreview>().Single().Checked = true;
        scene.Action = Act.Wave;

        // A hidden form blocks radio selection. Detach just the page to exercise
        // WinForms keyboard and click handling without showing a desktop window.
        using var page = studio.Controls.OfType<StudioPage>().First();
        studio.Controls.Remove(page);
        var panels = page.Controls.OfType<Panel>();
        var styles = panels.SelectMany(p => p.Controls.OfType<StyleChoice>()).ToArray();
        var groups = panels.SelectMany(p => p.Controls.OfType<GroupChoice>()).ToArray();
        var grids = panels.Where(p => p.AccessibleName!.EndsWith(" companions")).ToArray();
        var cards = grids.SelectMany(p => p.Controls.OfType<ChoiceTile>()).ToArray();
        var roster = Roster.Groups.SelectMany(group => group).ToArray();
        using var presets = studio.Controls.OfType<LookPage>().Single().Controls.OfType<Panel>()
            .Single(p => p.AccessibleName == "Coat presets");
        presets.Parent!.Controls.Remove(presets);
        var coats = presets.Controls.OfType<Panel>().Single();
        var canary = presets.Controls.OfType<CanaryCoat>().Single();
        var original = styles.Single(s => s.Text == "Original");
        var anime = styles.Single(s => s.Text == "Anime");
        Check(anime.Checked && anime.TabStop && !original.TabStop && changes.Count == 0, "Saved style lost");
        Check(cards.Select(c => c.Text).SequenceEqual(roster.Select(p => p.Name)) &&
            cards.Select(c => c.Text).Distinct().Count() == Roster.Companions.Count,
            "Missing or duplicate companion portrait");
        foreach (var group in groups)
        {
            group.PerformClick();
            var grid = grids.Single(g => g.Visible);
            Check(grid.AccessibleName == group.Text + " companions" &&
                grid.Controls.OfType<ChoiceTile>().Count(c => c.TabStop) == 1 &&
                grid.Controls.OfType<ChoiceTile>().All(c => grid.ClientRectangle.Contains(c.Bounds)) &&
                changes.Count == 0, "Browsing should expose every card without changing the active companion");
        }
        groups.Single(group => group.Text == "Cats").PerformClick();
        Check(!cards.Any(StudioArt.Hover), "Offscreen portraits responded to the desktop pointer");
        int meadow = Pixels(scene);
        var portraits = cards.Select(Pixels).ToArray();

        StudioKey.Press(anime, Keys.Left);
        Check(original.Checked && original.TabStop && !anime.TabStop,
            "Style arrow key or tab order failed");
        Check(changes.Single() == initial with { Anime = false }, "Style selection modified other preferences");
        Check(Pixels(scene) != meadow, "Reduced motion kept the old style");
        for (int i = 0; i < cards.Length; i++)
            Check(Pixels(cards[i]) != portraits[i], $"Stale portrait for {cards[i].Text}");

        anime.PerformClick();
        Check(changes.Count == 2 && changes.Last() == initial && scene.Action == Act.Wave && scene.Headphones
            && Pixels(scene) == meadow, "Style switch did not restore the preview");
        for (int i = 0; i < cards.Length; i++)
            Check(Pixels(cards[i]) == portraits[i], $"Cached portrait did not switch back for {cards[i].Text}");

        var renderers = panels.SelectMany(p => p.Controls.OfType<RenderChoice>()).ToArray();
        var live = renderers.Single(c => c.Text == "Live 2D");
        var sculpted = renderers.Single(c => c.Text == "Sculpted 3D");
        Check(live.Checked && live.TabStop && !sculpted.Checked && !sculpted.TabStop && sculpted.Enabled,
            "Saved Live 2D preference was lost");
        StudioKey.Press(live, Keys.Right);
        var model = initial with { Sculpted = true };
        Check(changes.Last() == model && sculpted.Checked && sculpted.TabStop && !live.Checked && !live.TabStop &&
            Pixels(scene) != meadow && scene.Action == Act.Wave && scene.Headphones,
            "Changing renderer lost preferences or left a stale preview");
        for (int i = 0; i < cards.Length; i++)
            Check(Pixels(cards[i]) != portraits[i],
                $"Unexpected renderer for {cards[i].Text}");
        StudioKey.Press(sculpted, Keys.Left);
        Check(changes.Last() == initial && Pixels(scene) == meadow && live.Checked && anime.Checked,
            "Comparing renderers interrupted the action or changed the Anime style");
        sculpted.AccessibilityObject.DoDefaultAction();
        Check(changes.Last() == model && sculpted.Checked, "Accessible renderer choice was ignored");

        var midnight = cards.Single(c => c.Text == "Midnight");
        midnight.PerformClick();
        var guest = model with { Pet = Species.BlackCat, Guest = true };
        Check(changes.Last() == guest && sculpted.Enabled && sculpted.Checked && coats.Enabled
            && scene.AccessibleName!.StartsWith("Midnight,") && cards.Single(c => c.Checked) == midnight,
            "Midnight lost its 3D preference");
        StudioKey.Press(midnight, Keys.Left);
        Check(changes.Last() == model with { Pet = Species.BlackCat }
            && sculpted.Enabled && sculpted.Checked && scene.AccessibleName!.StartsWith("Soot,"),
            "Moving left from Midnight did not restore sculpted Soot");
        groups.Single(group => group.Text == "Birds").PerformClick();
        cards.Single(c => c.Text == "Ducky").PerformClick();
        Check(changes.Last() == guest with { Pet = Species.Aviator } && scene.AccessibleName!.StartsWith("Ducky,"),
            "Ducky did not select the guest");
        cards.Single(c => c.Text == "Skipper").PerformClick();
        Check(changes.Last() == model with { Pet = Species.Aviator } && scene.AccessibleName!.StartsWith("Skipper,"),
            "Skipper did not restore the resident duck");
        studio.Sync(initial);
        Check(cards.Select(Pixels).SequenceEqual(portraits) && Pixels(scene) == meadow,
            "Returning from 3D left stale live portraits");

        studio.Sync(initial with { Pet = Species.Finch, Anime = false });
        Check(original.Checked && !coats.Enabled && canary.Visible, "Finch coat or style out of sync");
        anime.PerformClick();
        Check(changes.Last() == initial with { Pet = Species.Finch } && !coats.Enabled && canary.Visible,
            "Style change unlocked the canary coat");
    }

    private static int Pixels(Control control)
    {
        using var frame = new Bitmap(control.Width, control.Height);
        control.DrawToBitmap(frame, control.ClientRectangle);
        var hash = new HashCode();
        // Capture both eyes and any accessories, avoiding the checkmark and label.
        for (int y = frame.Height / 5; y < frame.Height * 2 / 3; y++)
        for (int x = frame.Width / 4; x < frame.Width * 3 / 4; x++)
            hash.Add(frame.GetPixel(x, y).ToArgb());
        return hash.ToHashCode();
    }

    private static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }
}
