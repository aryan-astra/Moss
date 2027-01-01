#if WINDOWS
using System.Drawing.Imaging;
#else
using Moss.Support;
#endif
using Moss.Support.Insights;

// Manual cross-runtime check. Invoked only by the ephemeral Worker test runner.
internal static class SupportIntegrationChecks
{
    internal static async Task Run()
    {
        if (!MossService.IsPreview || Environment.GetEnvironmentVariable("MOSS_EPHEMERAL_CHECK") != "1")
            throw new InvalidOperationException("Use the local Worker test runner.");

        var folder = Directory.CreateTempSubdirectory("Moss-support-");
        try
        {
#if WINDOWS
            const string subject = "Synthetic Windows test";
            var path = Path.Combine(folder.FullName, "synthetic-private-name.png");
            using (var bitmap = new Bitmap(32, 32))
            {
                using var canvas = Graphics.FromImage(bitmap);
                canvas.Clear(Color.SeaGreen);
                bitmap.Save(path, ImageFormat.Png);
            }
            var image = ContactScreenshot.FromFile(path);
#else
            const string subject = "Synthetic Linux test";
            ContactScreenshot? image = null;
#endif
            var client = new ContactClient();
            var receipt = await client.SendAsync(new ContactDraft("bug", subject,
                "One message.\r\nSecond line.", "Test", "noreply@example.invalid",
                ContactTechnical.Current(false), image), default);
            if (!receipt.Saved || receipt.Duplicate)
                throw new InvalidOperationException("Local contact was not saved.");
            int accepted = 0;
            using var insights = new InsightsClient(folder.FullName, async (payload, token) =>
            {
                bool sent = await MossService.ReportAsync(payload, token);
                if (sent) accepted++;
                return sent;
            }, TimeProvider.System, () => (0, 32L << 20));
            insights.Update(false, false, false, false);
            insights.Count(UsageEvent.Launch);
            await insights.FlushAsync();
            if (accepted != 0) throw new InvalidOperationException("Unexpected report with reporting off.");
            insights.Update(true, true, true, false);
            insights.Count(UsageEvent.StudioOpen);
            insights.Error(new IOException("synthetic-private-data"), ErrorFeature.Storage);
            insights.Measure(PerformanceMetric.Startup, 203);
            insights.Frame(17, 1000d / 60);
            await insights.FlushAsync();
            if (accepted != 3) throw new InvalidOperationException("Expected three independent report receipts.");
            insights.Update(false, false, false, false);
            Console.WriteLine(receipt.Id);
        }
        finally { folder.Delete(true); }
    }
}
