using System.Diagnostics;

namespace Moss.Windows.Updates;

/// <summary>The tray owns update decisions. No work runs on the pet's paint timer.</summary>
internal sealed class UpdateMenu : IDisposable
{
    private readonly MossUpdater? updater = MossUpdater.Open();
    private readonly Action exit;
    private readonly Action<Exception>? report;
    private readonly ToolStripMenuItem status = new("Updates");
    private readonly ToolStripMenuItem check = new("Check and download updates…");
    private readonly ToolStripMenuItem automatic = new("Automatic updates");
    private readonly System.Windows.Forms.Timer timer = new();
    private readonly UpdateSchedule schedule = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Moss"));
    private CancellationTokenSource? attempt;
    private MossUpdater.Pending? pending;
    private bool disposed;

    public UpdateMenu(ContextMenuStrip menu, Action exit, Action<Exception>? report = null)
    {
        this.exit = exit;
        this.report = report;
        menu.Items.Add(status);
        if (updater == null)
        {
            status.Text = "Get updates on GitHub…";
            status.Click += (_, _) => ShowReleases();
            return;
        }

        status.DropDownItems.Add($"Moss {MossUpdater.Version}").Enabled = false;
        status.DropDownItems.Add(check);
        status.DropDownItems.Add(automatic);
        status.DropDownItems.Add("View releases on GitHub…", null, (_, _) => ShowReleases());
        check.Click += async (_, _) => await CheckAsync(manual: true);
        automatic.Checked = schedule.Enabled;
        automatic.Click += (_, _) => ToggleAutomatic();
        timer.Tick += async (_, _) => await CheckAsync(manual: false);
        Schedule();
    }

    private void Schedule()
    {
        timer.Stop();
        if (automatic.Checked && pending == null && attempt == null)
        {
            timer.Interval = (int)schedule.Delay(DateTime.UtcNow).TotalMilliseconds;
            timer.Start();
        }
    }

    private void ToggleAutomatic()
    {
        if (!schedule.SetEnabled(!automatic.Checked))
        {
            Notice("Windows couldn’t save your update preference.");
            return;
        }
        automatic.Checked = schedule.Enabled;
        if (!automatic.Checked)
        {
            attempt?.Cancel();
            pending = null;
            RefreshLabels();
        }
        Schedule();
    }

    private async Task CheckAsync(bool manual)
    {
        if (attempt != null || disposed || updater == null) return;
        if (pending != null)
        {
            if (manual) OfferRestart();
            return;
        }

        timer.Stop();
        using var current = new CancellationTokenSource();
        // A timed-out download counts as today's attempt. Turning off automatic
        // checks or exiting the app cancels it without recording a check.
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(current.Token);
        deadline.CancelAfter(TimeSpan.FromMinutes(10));
        attempt = current;
        RefreshLabels();
        try
        {
            var ready = await Task.Run(() => updater.PrepareAsync(deadline.Token));
            if (!current.IsCancellationRequested && !disposed) pending = ready;
        }
        catch (Exception error)
        {
            // Offline, busy, or unverified. Background checks stay quiet.
            if (!disposed && !current.IsCancellationRequested) report?.Invoke(error);
            if (manual && !disposed && !current.IsCancellationRequested)
                Notice("Moss couldn’t download a verified update. Try again later or view releases on GitHub.");
            return;
        }
        finally
        {
            attempt = null;
            if (!disposed)
            {
                if (pending == null && !current.IsCancellationRequested) schedule.MarkChecked(DateTime.UtcNow);
                RefreshLabels();
                Schedule();
            }
        }

        if (!manual || disposed || current.IsCancellationRequested) return;
        if (pending == null) Notice($"Moss {MossUpdater.Version} is up to date.");
        else OfferRestart();
    }

    private void RefreshLabels()
    {
        status.Text = pending != null ? $"Moss {pending.Version} ready on exit" : "Updates";
        check.Enabled = attempt == null;
        check.Text = attempt != null ? "Checking for updates…" :
            pending != null ? "Install and restart…" : "Check and download updates…";
    }

    private void OfferRestart()
    {
        if (MessageBox.Show($"Moss {pending!.Version} is ready. Restart Moss now?\n\n" +
            "Choose No to install when you exit Moss.", "Moss updates", MessageBoxButtons.YesNo,
            MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
            Exit(restart: true);
    }

    public void Exit(bool restart = false)
    {
        // Only an explicit tray exit or confirmed restart may apply an update.
        // Session shutdown and a failed check simply dispose the menu.
        try { pending?.ApplyOnExit(restart); }
        catch (Exception)
        {
            if (restart)
            {
                pending = null;
                RefreshLabels();
                Schedule();
                Notice("Moss couldn’t apply this update. Please check again.");
                return;
            }
        }
        exit();
    }

    private static void ShowReleases()
    {
        try { Process.Start(new ProcessStartInfo(MossUpdater.Releases) { UseShellExecute = true })?.Dispose(); }
        catch (Exception) { Notice($"Open {MossUpdater.Releases} in your browser."); }
    }

    private static void Notice(string message) =>
        MessageBox.Show(message, "Moss updates", MessageBoxButtons.OK, MessageBoxIcon.Information);

    public void Dispose()
    {
        disposed = true;
        timer.Dispose();
        attempt?.Cancel();
    }
}
