namespace Moss.Windows.Updates;

internal sealed class UpdateSchedule(string directory)
{
    private readonly string disabled = Path.Combine(directory, "disable-updates");
    private readonly string checkedAt = Path.Combine(directory, "last-update-check");
    private DateTime lastCheck;

    public bool Enabled => !File.Exists(disabled);

    public bool SetEnabled(bool enabled)
    {
        try
        {
            Directory.CreateDirectory(directory);
            if (enabled) File.Delete(disabled);
            else File.WriteAllText(disabled, "");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    public void MarkChecked(DateTime now)
    {
        lastCheck = now;
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(checkedAt, "");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    public TimeSpan Delay(DateTime now)
    {
        if (lastCheck == default)
        {
            try { lastCheck = File.GetLastWriteTimeUtc(checkedAt); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        // Leave startup alone and tolerate the clock moving backwards.
        var age = now - lastCheck;
        var remaining = TimeSpan.FromDays(1) - age;
        return age < TimeSpan.Zero || remaining < TimeSpan.FromSeconds(30)
            ? TimeSpan.FromSeconds(30) : remaining;
    }
}
