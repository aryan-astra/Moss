namespace Moss.Linux;

internal sealed partial class StudioWindow
{
    private nint Privacy(PrivacySettings privacy)
    {
        var page = Box(vertical: true, spacing: 12);
        Pack(page, Label("Optional reports", "section"));
        Pack(page, Note(!privacy.Available
            ? "No reporting service is configured. Moss collects and sends no reports."
            : (MossService.IsPreview ? "Local preview" : "Reports go to") +
              $" {MossService.Destination}. Each report includes Linux and the Moss version."));

        var usage = Choice("Usage", "Time open, launches, Studio visits and pet choices. A random ID links usage reports for one calendar month.");
        var diagnostics = Choice("Diagnostics", "Error and crash counts by feature, code and signature. Error messages stay private.");
        var performance = Choice("Performance", "Startup, Studio and frame timings, CPU and memory use, grouped into ranges.");
        Pack(page, Note("Reports exclude messages, files, screenshots, clipboard contents and keyboard or pointer input. Contact works with all reports off."));

        var actions = Pack(page, Box(vertical: false, spacing: 10));
        var feedback = Pack(actions, Note("", "value"), expand: true);
        nint off = 0;
        off = Pack(actions, Button("Turn off all", () => ApplyChoices(default)));
        foreach (var toggle in new[] { usage, diagnostics, performance })
            Signal(toggle, "toggled", () => ApplyChoices(new(Checked(usage), Checked(diagnostics), Checked(performance))));
        Refresh();
        return page;

        nint Choice(string label, string detail)
        {
            var row = Pack(page, Box(vertical: true, spacing: 2, style: "report"));
            var check = Pack(row, N.gtk_check_button_new_with_label(label));
            N.gtk_widget_set_sensitive(check, privacy.Available ? 1 : 0);
            Pack(row, Note(detail));
            return check;
        }

        void ApplyChoices(PrivacyChoices choices)
        {
            privacy.Apply(choices);
            Refresh();
        }

        void Refresh()
        {
            var current = privacy.Current;
            Sync(() =>
            {
                N.gtk_toggle_button_set_active(usage, current.Usage ? 1 : 0);
                N.gtk_toggle_button_set_active(diagnostics, current.Diagnostics ? 1 : 0);
                N.gtk_toggle_button_set_active(performance, current.Performance ? 1 : 0);
            });
            N.gtk_widget_set_sensitive(off, current != default || privacy.SaveFailed ? 1 : 0);
            N.gtk_label_set_text(feedback, privacy.SaveFailed
                ? "Couldn’t save. Withdrawn reports stopped, but old choices may return on restart. Try again."
                : current == default ? "All reports are off." : "Changes apply immediately.");
        }
    }
}
