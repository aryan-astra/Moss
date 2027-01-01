using System.Reflection;
using Moss.Windows;

internal static class PrivacyChecks
{
    public static void Run()
    {
        var temp = Directory.CreateTempSubdirectory("Moss-privacy-");
        try
        {
            string directory = Path.Combine(temp.FullName, "Moss");
            string path = Path.Combine(directory, "privacy.json");
            var store = new PrivacyStore(directory);
            Check(store.Load() == default && !Directory.Exists(directory), "First launch created or enabled reports");
            for (int i = 0; i < 8; i++)
            {
                var choices = new PrivacyChoices((i & 1) != 0, (i & 2) != 0, (i & 4) != 0);
                Check(store.Save(choices) && new PrivacyStore(directory).Load() == choices, "Round trip");
            }

            File.Move(path, path + ".bak");
            Check(store.Load() == default, "Restored stale opt-ins from a backup");
            var local = new PrivacyStore(directory, "http://127.0.0.1:8787");
            var otherPort = new PrivacyStore(directory, "http://127.0.0.1:8788");
            var online = new PrivacyStore(directory, "https://reports.example");
            var otherOnline = new PrivacyStore(directory, "https://other.example");
            var enabled = new PrivacyChoices(true, true, true);
            Check(local.Save(enabled) && local.Load() == enabled && online.Load() == default && otherPort.Load() == default,
                "Local opt-ins followed a destination change");
            Check(online.Save(enabled) && online.Load() == enabled && local.Load() == default && otherOnline.Load() == default,
                "Online opt-ins followed a destination change");
            foreach (string invalid in new[]
            {
                "{", """{"Usage":true}""",
                """{"Usage":true,"Diagnostics":true,"Performance":true}""",
                """{"destination":"https://reports.example","choices":{"usage":true,"diagnostics":true}}""",
                """{"destination":"https://reports.example","choices":{"usage":true,"diagnostics":true,"performance":true,"extra":true}}""",
                """{"destination":"https://reports.example","choices":{"usage":false,"usage":true,"diagnostics":true,"performance":true}}""",
                """{"Usage":1,"Diagnostics":true,"Performance":false}""",
                """{"Usage":false,"Usage":true,"Diagnostics":true,"Performance":false}""",
                """{"Usage":true,"Diagnostics":false,"Performance":false,"Extra":true}"""
            })
            {
                File.WriteAllText(path, invalid);
                Check(store.Load() == default && online.Load() == default, "Damaged or unknown settings enabled reports");
            }

            var changes = new List<PrivacyChoices>();
            var settings = new PrivacySettings(store, default, true, changes.Add);
            var usage = new PrivacyChoices(true, false, false);
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                settings.Apply(usage);
                Check(settings.SaveFailed && settings.Current == default && changes.Count == 0,
                    "Enabled sharing before saving consent");
            }
            settings.Apply(usage);
            Check(!settings.SaveFailed && store.Load() == usage && changes.SequenceEqual([usage]), "Immediate opt-in");
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                settings.Apply(default);
                Check(settings.SaveFailed && settings.Current == default && changes.SequenceEqual([usage, default]),
                    "A failed write kept reporting active");
            }
            settings.Apply(default);
            Check(!settings.SaveFailed && store.Load() == default && !Directory.EnumerateFiles(directory, "*.tmp").Any(),
                "Could not retry withdrawal cleanly");
            var offline = new PrivacySettings(store, default, false, changes.Add);
            offline.Apply(usage);
            Check(offline.Current == default && changes.Count == 2 && store.Load() == default, "Offline opt-in");

            if (Environment.UserInteractive) Dialog(store);
        }
        finally { temp.Delete(recursive: true); }
    }

    private static void Dialog(PrivacyStore store)
    {
        var changes = new List<PrivacyChoices>();
        var settings = new PrivacySettings(store, default, true, changes.Add);
        using var dialog = new PrivacyDialog(settings) { TopLevel = false, Visible = true };
        foreach (Control item in dialog.Controls)
        {
            Check(dialog.ClientRectangle.Contains(item.Bounds), $"Privacy clipped {item.Text}");
            Check(!dialog.Controls.Cast<Control>().Any(other => other != item && other.Bounds.IntersectsWith(item.Bounds)),
                $"Privacy controls overlap at {item.Text}");
        }
        var toggles = dialog.Controls.OfType<StudioSwitch>().ToDictionary(s => s.Text);
        Check(toggles.Count == 3 && toggles.Values.All(s => s.Enabled && !s.Checked && s.TabStop &&
            !string.IsNullOrEmpty(s.AccessibleDescription)) && changes.Count == 0, "Default switches or help");
        var click = typeof(CheckBox).GetMethod("OnClick", BindingFlags.NonPublic | BindingFlags.Instance)!;
        click.Invoke(toggles["Diagnostics"], [EventArgs.Empty]);
        click.Invoke(toggles["Usage"], [EventArgs.Empty]);
        click.Invoke(toggles["Performance"], [EventArgs.Empty]);
        click.Invoke(toggles["Usage"], [EventArgs.Empty]);
        Check(changes.SequenceEqual([new(false, true, false), new(true, true, false), new(true, true, true),
            new(false, true, true)]) && store.Load() == changes[^1], "Independent switches");

        var offline = new PrivacySettings(store, store.Load(), false, changes.Add);
        using var preview = new PrivacyDialog(offline) { TopLevel = false, Visible = true };
        var saved = preview.Controls.OfType<StudioSwitch>().ToDictionary(s => s.Text);
        Check(!saved["Usage"].Enabled && saved["Diagnostics"].Enabled && saved["Performance"].Enabled,
            "Preview should allow withdrawals only");
        preview.Controls.OfType<LookButton>().Single(b => b.Text == "Turn off all").PerformClick();
        Check(saved.Values.All(s => !s.Enabled && !s.Checked) && changes.Count == 5 && store.Load() == default,
            "Preview withdrawal failed");
        preview.Controls.OfType<LookButton>().Single(b => b.Text == "Contact").PerformClick();
        Check(preview.DialogResult == DialogResult.OK && changes.Count == 5 && store.Load() == default,
            "Opening Contact changed privacy choices");
    }

    private static void Check(bool valid, string message)
    {
        if (!valid) throw new InvalidOperationException("Privacy: " + message);
    }
}
