using System.Windows.Forms.Automation;
using static Moss.Windows.StudioArt;

namespace Moss.Windows;

internal sealed partial class StudioForm
{
    private PrivacySettings? privacy;

    internal void ConfigurePrivacy(PrivacySettings settings) => privacy = settings;

    private void ShowPrivacy()
    {
        using var dialog = new PrivacyDialog(privacy ??= new(new PrivacyStore(), default, false, _ => { }));
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        SelectPage(4);
        tabs[4].Focus();
    }
}

internal sealed class PrivacyDialog : Form
{
    private readonly Font heading = new("Georgia", 16, FontStyle.Bold);
    private readonly Label status;
    private readonly StudioSwitch usage, diagnostics, performance;
    private readonly LookButton off;
    private readonly PrivacySettings privacy;

    internal PrivacyDialog(PrivacySettings privacy)
    {
        this.privacy = privacy;
        SuspendLayout();
        Text = "Moss  ·  Privacy and reports";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = MaximizeBox = MinimizeBox = false;
        AutoScaleDimensions = new(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScroll = true;
        ClientSize = new(600, 462);
        BackColor = Paper;
        ForeColor = Ink;

        Note("Optional reports", 24, 14, 552, 34).Font = heading;
        status = Note("", 24, 50, 552, 48);
        status.LiveSetting = AutomationLiveSetting.Polite;
        usage = Choice("Usage", 104, "Active time, launches and counts by pet, style, toy and feature. " +
            "A random ID links usage reports within each UTC month.");
        diagnostics = Choice("Diagnostics", 178, "Error and crash counts grouped by feature, code and signature. " +
            "Error messages are excluded.");
        performance = Choice("Performance", 252, "App and Studio load times, frame timing, CPU and memory use, grouped into ranges.");
        Note("Reports exclude files, paths, screenshots, clipboard contents, input, audio and message text. " +
            "Pausing Moss suspends reports. You can use Contact with every report off.", 24, 332, 552, 58);

        var contact = new LookButton("Contact", 112)
        {
            Bounds = new(24, 406, 112, 34), DialogResult = DialogResult.OK,
            AccessibleDescription = "Open Contact without changing your choices or sending a message."
        };
        off = new LookButton("Turn off all", 136)
        {
            Bounds = new(318, 406, 136, 34),
            AccessibleDescription = "Stop reports and clear pending data. Previously sent reports and messages stay in place."
        };
        off.Click += (_, _) => Apply(default);
        var done = new LookButton("Done", 110)
        {
            Bounds = new(466, 406, 110, 34), DialogResult = DialogResult.Cancel
        };
        Controls.AddRange([contact, off, done]);
        CancelButton = done;
        Sync();
        ResumeLayout();
    }

    private Label Note(string text, int x, int y, int width, int height)
    {
        var note = new Label
        {
            Text = text, UseMnemonic = false, Bounds = new(x, y, width, height),
            TextAlign = ContentAlignment.MiddleLeft, ForeColor = Ink
        };
        Controls.Add(note);
        return note;
    }

    private StudioSwitch Choice(string name, int y, string description)
    {
        var toggle = new StudioSwitch(name)
        {
            Bounds = new(24, y + 14, 229, 40), AccessibleDescription = description
        };
        toggle.Click += (_, _) => Apply(new(usage.Checked, diagnostics.Checked, performance.Checked));
        Controls.Add(toggle);
        Note(description, 270, y, 306, 68).ForeColor = Muted;
        return toggle;
    }

    private void Apply(PrivacyChoices choices)
    {
        privacy.Apply(choices);
        Sync();
    }

    internal static string DestinationNotice(bool available, bool preview, string destination)
    {
        if (!available)
            return "No reporting service is configured. Moss collects and sends no reports. You can still turn off saved choices.";
        string where = preview ? "a local preview on this PC" : destination;
        return $"Moss sends selected reports to {where}.\nEach includes the platform and Moss version. Changes apply immediately.";
    }

    private void Sync()
    {
        var current = privacy.Current;
        usage.Checked = current.Usage;
        diagnostics.Checked = current.Diagnostics;
        performance.Checked = current.Performance;
        foreach (var toggle in new[] { usage, diagnostics, performance })
            toggle.Enabled = privacy.Available || toggle.Checked;
        off.Enabled = current != default || privacy.SaveFailed;
        status.Text = privacy.SaveFailed
            ? "Windows couldn't save your choices. Reports you turned off stop now, but previous choices may return after restart. Try again."
            : DestinationNotice(privacy.Available, MossService.IsPreview || !MossService.Available, MossService.Destination);
    }

    protected override void OnLoad(EventArgs e)
    {
        var area = Screen.FromControl(this).WorkingArea;
        Size = new(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
        base.OnLoad(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) heading.Dispose();
        base.Dispose(disposing);
    }
}
