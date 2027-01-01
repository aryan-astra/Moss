using System.Net;
using System.Text;
using System.Text.Json;
using System.Windows.Forms.Automation;
using Moss.Windows;

internal static class StudioContactChecks
{
    public static void Run()
    {
        Destinations();
        // Unparented controls and a memory-only transport. Never launch a mail
        // app, touch the clipboard, open a picker or contact the real service.
        using (var offline = Studio(new ContactClient(offline: true)))
        {
            StudioKey.Press(offline, Keys.Control | Keys.D5);
            var fallback = Contact(offline);
            Check(fallback.Visible && fallback.AccessibleDescription!.Contains(ContactClient.Address) &&
                fallback.Controls.OfType<ContactSubmit>().Single().Text == "Open email draft" &&
                fallback.Controls.OfType<LookButton>().Single(b => b.Text == "Copy message").Visible &&
                !fallback.Controls.OfType<LookButton>().Single(b => b.Text.Contains("screenshot")).Enabled,
                "Offline builds must offer an email handoff without implying an upload");
        }

        var requests = new List<JsonElement>();
        var retry = new TaskCompletionSource<HttpResponseMessage>();
        using var studio = Studio(new ContactClient((route, payload, _) =>
        {
            Check(route == "/v1/contact", "Contact used the wrong endpoint");
            requests.Add(JsonSerializer.Deserialize<JsonElement>(payload));
            return requests.Count == 2 ? retry.Task :
                Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        }));
        var tabs = studio.Controls.OfType<Panel>().Single(p => p.AccessibleRole == AccessibleRole.PageTabList);
        var contactTab = tabs.Controls.OfType<StudioTab>().Single(t => t.Text == "Contact");
        var page = Contact(studio);
        Check(!page.Visible && page.Controls.Count == 0 && !contactTab.TabStop && contactTab.AccessibleDescription == "Ctrl+5",
            "Contact replaced the initial page or lost its shortcut");
        StudioKey.Press(studio, Keys.Control | Keys.D5);
        Check(page.Visible && contactTab.TabStop && contactTab.Checked &&
            tabs.Controls.OfType<StudioTab>().Count(t => t.TabStop) == 1 &&
            !studio.Controls.OfType<LookPage>().Single().Visible, "Contact overlaps Looks or has no tab stop");
        Bounds(tabs);
        Bounds(page);
        var kinds = page.Controls.OfType<Panel>().Single(p => p.AccessibleName == "Message type")
            .Controls.OfType<GroupChoice>().ToArray();
        Check(kinds.Select(k => k.Text).SequenceEqual(["Bug", "Idea", "Question", "Praise", "Other"]) &&
            kinds[2].Checked, "Missing message types");
        StudioKey.Press(kinds[2], Keys.Left);
        Check(kinds[1].Checked && kinds[1].TabStop && kinds.Count(k => k.TabStop) == 1,
            "Message types lost keyboard navigation");
        var fields = page.Controls.OfType<ContactField>().Select(p => p.Controls.OfType<TextBox>().Single()).ToArray();
        Check(fields.All(f => f.TabStop && !string.IsNullOrWhiteSpace(f.AccessibleName)) &&
            fields.Select(f => f.MaxLength).SequenceEqual([120, 4000, 80, 254]) &&
            fields[1].Multiline && fields[1].AcceptsReturn && !fields[1].AcceptsTab && studio.AcceptButton == null,
            "Contact inputs lost field limits, labels or multiline keyboard handling");
        var include = page.Controls.OfType<StudioSwitch>().Single();
        var submit = page.Controls.OfType<ContactSubmit>().Single();
        var status = page.Controls.OfType<Label>().Single(l => l.Name == "ContactStatus");
        Check(!include.Checked && status.LiveSetting == AutomationLiveSetting.Polite &&
            submit.AccessibleName == "Save on this PC" && status.Text.Contains("Email delivery is off") &&
            submit.AccessibleDescription == status.Text, "Missing preview destination or privacy defaults");
        submit.PerformClick();
        Check(status.Text.Contains("subject"), "Missing subject was not explained");
        fields[0].Text = "Sketchbook";
        fields[1].Text = "Can Moss draw a tree?";
        fields[3].Text = "invalid";
        submit.PerformClick();
        Check(status.Text.Contains("email") && requests.Count == 0, "Invalid reply address reached the service");
        fields[3].Clear();
        StudioKey.Press(fields[1], Keys.Control | Keys.Tab);
        Check(!page.Visible && tabs.Controls.OfType<StudioTab>().First().Checked, "Contact did not wrap to Companions");
        StudioKey.Press(studio, Keys.Control | Keys.Shift | Keys.Tab);
        Check(page.Visible && requests.Count == 0, "Navigation sent the draft");

        submit.PerformClick();
        var first = requests.Single();
        var id = first.GetProperty("id").GetString()!;
        Check(first.GetProperty("kind").GetString() == "idea" &&
            first.GetProperty("message").GetString() == fields[1].Text &&
            !first.TryGetProperty("technical", out _) && !first.TryGetProperty("screenshot", out _) &&
            !first.TryGetProperty("name", out _) && !first.TryGetProperty("email", out _) &&
            submit.Enabled && submit.AccessibleName == "Retry save" && status.Text.Contains("retry") &&
            fields[0].Text == "Sketchbook",
            "Failed submission lost the draft or disclosed optional information");
        submit.PerformClick();
        submit.PerformClick();
        Check(requests.Count == 2 && requests[1].GetProperty("id").GetString() == id &&
            !submit.Enabled && !fields[1].Enabled && status.Text == "Saving on this PC…",
            "Retry lost its ID, misstated its destination or allowed overlapping saves");
        retry.SetResult(new HttpResponseMessage(HttpStatusCode.Created)
        {
            Content = new StringContent(JsonSerializer.Serialize(new { id, saved = true, duplicate = true }),
                Encoding.UTF8, "application/json")
        });
        long deadline = Environment.TickCount64 + 3000;
        while (!submit.Enabled && Environment.TickCount64 < deadline)
        {
            Application.DoEvents();
            Thread.Sleep(1);
        }
        Check(submit.Enabled && submit.AccessibleName == "Save on this PC" &&
            status.Text.Contains(id) && status.Text.Contains("Email delivery is off") &&
            fields.All(f => f.TextLength == 0) && kinds[2].Checked,
            "Confirmed receipt did not reset the draft and show its reference");

        var receipt = page.Controls.OfType<LookButton>().Single(b => b.Text == "Copy receipt");
        Check(receipt.Enabled && receipt.AccessibleName == "Copy receipt", "Receipt is not available to copy");
        fields[0].Text = "Rendering";
        Check(!receipt.Enabled && receipt.Text == "Copy message", "New draft retained a previous receipt");
        fields[1].Text = "Which style is this?";
        fields[2].Text = "Alex";
        fields[3].Text = "alex@example.org";
        include.Checked = true;
        var preview = ContactTechnical.Current(false);
        studio.Sync(new() { Sculpted = true, ReducedMotion = true });
        Check(include.AccessibleDescription!.Contains(preview.Version) &&
            include.AccessibleDescription.Contains(preview.WindowsBuild.ToString()) &&
            include.AccessibleDescription.Contains("2D") && requests.Count == 2, "Summary changed or sent on opt-in");
        submit.PerformClick();
        var last = requests.Last();
        Check(last.GetProperty("technical").GetProperty("mode").GetString() == preview.Mode &&
            last.GetProperty("email").GetString() == fields[3].Text && last.GetProperty("name").GetString() == "Alex" &&
            !last.TryGetProperty("screenshot", out _), "Explicit details did not match the preview");
        fields[1].AppendText(" More details.");
        Check(submit.AccessibleName == "Save on this PC" && status.Text == submit.AccessibleDescription,
            "Edits retained the previous retry prompt");
        submit.PerformClick();
        Check(requests.Last().GetProperty("id").GetString() != last.GetProperty("id").GetString(),
            "Edited submission reused a failed request's receipt");
    }

    private static void Destinations()
    {
        const string endpoint = "https://support.example.invalid";
        var (action, guidance) = StudioForm.ContactInstructions(true, false, endpoint);
        var reports = PrivacyDialog.DestinationNotice(true, false, endpoint);
        Check(action == "Send message" && guidance.Contains(endpoint) && reports.Contains(endpoint) &&
            !guidance.Contains("this PC") && !reports.Contains("this PC"),
            "Configured remote reporting or Contact was disclosed as local");
        Check(PrivacyDialog.DestinationNotice(true, true, endpoint).Contains("this PC") &&
            PrivacyDialog.DestinationNotice(false, false, endpoint).Contains("collects and sends no reports") &&
            StudioForm.ContactInstructions(false, false, endpoint).Action == "Open email draft",
            "Preview, remote and unavailable services must have distinct disclosures");
    }

    private static StudioForm Studio(ContactClient client) => new(new() { ReducedMotion = true },
        _ => throw new Exception("Contact changed preferences"), _ => throw new Exception(), _ => throw new Exception(),
        contactClient: client) { TopLevel = false, Visible = true };

    private static StudioPage Contact(StudioForm studio) =>
        studio.Controls.OfType<StudioPage>().Single(p => p.AccessibleName == "Contact");

    private static void Bounds(Control parent)
    {
        foreach (Control item in parent.Controls)
        {
            Check(parent.ClientRectangle.Contains(item.Bounds) &&
                !parent.Controls.Cast<Control>().Any(c => c != item && c.Bounds.IntersectsWith(item.Bounds)),
                $"Contact overlaps or clips {item.AccessibleName}");
            if (item is Panel) Bounds(item);
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
