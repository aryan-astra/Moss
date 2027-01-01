using System.Net;
using System.Text;
using System.Text.Json;
using Moss.Support;
using Moss.Support.Insights;

internal static class SupportChecks
{
    internal static Task Integration() => SupportIntegrationChecks.Run();

    internal static async Task Run()
    {
        var folder = Directory.CreateTempSubdirectory("moss-support-");
        try
        {
            await CheckContact();
            await CheckConsent(Path.Combine(folder.FullName, "profile"));
            Console.WriteLine("Linux contact, private settings and independent reports passed.");
        }
        finally { folder.Delete(true); }
    }

    private static async Task CheckContact()
    {
        List<JsonElement> sent = [];
        var client = new ContactClient((route, bytes, _) =>
        {
            Check(route == "/v1/contact", "Unexpected contact route.");
            using var document = JsonDocument.Parse(bytes);
            var root = document.RootElement;
            sent.Add(root.Clone());
            var id = root.GetProperty("id").GetString();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Created)
            {
                Content = new StringContent($"{{\"id\":\"{id}\",\"saved\":true,\"duplicate\":false}}",
                    Encoding.UTF8, "application/json")
            });
        });
        var draft = new ContactDraft("question", "Support", "Hello");
        Check(!new ContactClient(offline: true).CanSend && ContactClient.EmailUri(draft) != null &&
            !ContactClient.EmailText(draft).Contains("Linux"), "Offline draft leaked technical details.");
        Check((await client.SendAsync(draft, default)).Saved && sent.Count == 1 &&
            sent[0].GetProperty("platform").GetString() == "linux" && sent[0].EnumerateObject().Count() == 5,
            "Minimal Linux contact included optional data.");
        var details = ContactTechnical.Current(false);
        Check((await client.SendAsync(draft with { Technical = details }, default)).Saved, "Linux receipt failed.");
        var technical = sent[1].GetProperty("technical");
        Check(technical.EnumerateObject().Count() == 4 && technical.GetProperty("platform").GetString() == "linux" &&
            technical.GetProperty("osMajor").GetInt32() == Environment.OSVersion.Version.Major &&
            technical.GetProperty("version").GetString() == InsightsClient.Version &&
            technical.GetProperty("mode").GetString() == "2d" && !sent[1].TryGetProperty("screenshot", out _),
            "Unexpected Linux contact details.");
        Check(ContactClient.Validate(draft with { Technical = details with { OsMajor = 0 } }) != null &&
            ContactClient.Validate(draft with { Technical = details with { OsMajor = 1000 } }) != null,
            "Invalid Linux OS major accepted.");
    }

    private static async Task CheckConsent(string directory)
    {
        const string preview = "http://127.0.0.1:8787";
        var store = new PrivacyStore(directory, preview);
        List<JsonElement> sent = [];
        var data = Path.Combine(directory, "insights");
        using var client = new InsightsClient(data, (bytes, _) =>
        {
            using var document = JsonDocument.Parse(bytes);
            sent.Add(document.RootElement.Clone());
            return Task.FromResult(true);
        }, TimeProvider.System, () => (0, 32L << 20), preview);
        var settings = new PrivacySettings(store, store.Load(), true,
            value => client.Update(value.Usage, value.Diagnostics, value.Performance, false));
        async Task Exercise()
        {
            sent.Clear();
            client.Count(UsageEvent.Launch);
            client.Error(new IOException("private"));
            client.Measure(PerformanceMetric.StudioOpen, 800);
            await client.FlushAsync();
        }

        await Exercise();
        Check(sent.Count == 0 && !Directory.Exists(directory), "Pre-consent reporting.");
        foreach (string category in new[] { "usage", "errors", "performance" })
        {
            var choices = new PrivacyChoices(category == "usage", category == "errors", category == "performance");
            settings.Apply(choices);
            Check(store.Load() == choices && new PrivacyStore(directory, "https://reports.example").Load() == default,
                "Consent unavailable or transferred to a new destination.");
            await Exercise();
            var report = sent.Single();
            Check(report.GetProperty("platform").GetString() == "linux" &&
                report.GetProperty("category").GetString() == category &&
                report.TryGetProperty("installation", out _) == choices.Usage && !report.GetRawText().Contains("private"),
                "Incorrect Linux report scope.");
            if (choices.Diagnostics) client.RecordCrash(new IOException("private"));
            if (OperatingSystem.IsLinux())
            {
                const UnixFileMode user = UnixFileMode.UserRead | UnixFileMode.UserWrite;
                Check(File.GetUnixFileMode(directory) == (user | UnixFileMode.UserExecute) &&
                    File.GetUnixFileMode(data) == (user | UnixFileMode.UserExecute), "Report directories are not private.");
                foreach (string path in Directory.GetFiles(directory, "*", SearchOption.AllDirectories))
                    Check(File.GetUnixFileMode(path) == user, "Report files are not private.");
            }
        }
        settings.Apply(default);
        await Exercise();
        Check(sent.Count == 0 && !Directory.GetFiles(data).Any(), "Revoked Linux reports persisted.");
    }

    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException(message);
    }
}
