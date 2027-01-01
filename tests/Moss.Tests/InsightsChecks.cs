using System.Text.Json;
using Moss.Core;
using Moss.Support.Insights;

internal static class InsightsChecks
{
    private const string Sensitive = @"C:\Users\Sensitive-Name\secret-document.pdf";

    public static void Run()
    {
        Task.Run(CheckReports).GetAwaiter().GetResult();
        Console.WriteLine("Independent report consent, redaction, monthly IDs and cancellation passed");
    }

    private static async Task CheckReports()
    {
        var temp = Directory.CreateTempSubdirectory("Moss-insights-");
        try
        {
            var directory = Path.Combine(temp.FullName, "insights");
            var clock = new TestClock();
            List<JsonElement> reports = [];
            Task<bool> Send(byte[] payload, CancellationToken token)
            {
                reports.Add(JsonSerializer.Deserialize<JsonElement>(payload));
                return Task.FromResult(true);
            }
            int samples = 0;
            (double, long) Resources() => ++samples == 1 ? (10, 128L << 20) : (15, 800L << 20);
            InsightsClient Open() => new(directory, Send, clock, Resources);
            JsonElement Take(string category)
            {
                var report = reports.Single(item => item.GetProperty("category").GetString() == category);
                reports.Remove(report);
                var fields = new HashSet<string> { "schema", "id", "version", "platform", "category", "counts" };
                if (category == "usage") fields.Add("installation");
                if (category == "errors") fields.UnionWith(["feature", "code", "fingerprint"]);
                Check(fields.SetEquals(report.EnumerateObject().Select(p => p.Name)) &&
                    report.GetProperty("platform").GetString() == "windows" &&
                    report.GetProperty("version").GetString() == InsightsClient.Version &&
                    report.GetProperty("schema").GetInt32() == 1 &&
                    Guid.TryParseExact(report.GetProperty("id").GetString(), "N", out _) &&
                    !report.GetRawText().Contains("Sensitive-Name"), "Unexpected report fields or private data");
                return report;
            }

            using (var offline = new InsightsClient(directory, null, clock, Resources))
            {
                offline.Update(true, true, true, false);
                Exercise(offline);
                await offline.FlushAsync();
                Check(!offline.PerformanceEnabled && !clock.Running, "Offline preview started collecting");
            }
            string? token;
            using (var client = Open())
            {
                Exercise(client);
                client.Update(false, false, false, false);
                Exercise(client);
                await client.FlushAsync();
                Check(!clock.Running && samples == 0 && reports.Count == 0 && !Directory.Exists(directory),
                    "Reports collected before opt-in");
                client.Update(true, false, false, false);
                Exercise(client);
                client.Count((UsageEvent)999);
                client.CountPet(Roster.Companions[0] with { Breed = Sensitive });
                client.CountPet(Roster.Companions[0]);
                client.CountToy(Activity.Football);
                client.CountToy(Activity.Follow);
                clock.Advance(60);
                clock.Fire();
                var usage = Take("usage");
                token = usage.GetProperty("installation").GetString();
                var counts = usage.GetProperty("counts");
                Check(Guid.TryParseExact(token, "N", out _) && counts.EnumerateObject().Count() == 6 &&
                    counts.GetProperty("pet_snorlax").GetInt32() == 1 && counts.GetProperty("launch").GetInt32() == 1 &&
                    counts.GetProperty("toy_football").GetInt32() == 1 && counts.GetProperty("toy_start").GetInt32() == 1 &&
                    counts.GetProperty("active").GetInt32() == 1 && counts.GetProperty("active_seconds").GetInt32() == 60 &&
                    samples == 0 && reports.Count == 0, "Usage allowlist, duration or isolation");
            }
            Check(!clock.Running && Directory.GetFiles(directory).Length == 1, "Usage disk state or timer leak");
            using (var client = Open())
            {
                client.Update(true, false, false, false);
                await client.FlushAsync();
                Check(Take("usage").GetProperty("installation").GetString() == token, "ID changed across restart");
                clock.Advance(24 * 3600);
                await client.FlushAsync();
                var rotated = Take("usage").GetProperty("installation").GetString();
                Check(rotated != token, "ID persisted across UTC months");
                token = rotated;
                client.Update(true, true, true, false);
                Exercise(client);
                client.Update(false, true, true, false);
                Check(Directory.GetFiles(directory).Length == 1, "Revoking usage retained ID or removed opted-in crash");
                client.Update(false, true, false, false);
                client.Error(new IOException("different private message"), ErrorFeature.Renderer);
                client.Error(new OperationCanceledException());
                client.Error(new TimeoutException(), (ErrorFeature)999);
                await client.FlushAsync();
                var error = Take("errors");
                Check(error.GetProperty("code").GetString() == "io" && error.GetProperty("feature").GetString() == "renderer" &&
                    error.GetProperty("fingerprint").GetString() is { Length: 16 } signature && signature.All(char.IsAsciiHexDigitLower) &&
                    error.GetProperty("counts").GetProperty("handled").GetInt32() == 2 && reports.Count == 0 &&
                    samples == 0, "Error grouping or independent opt-out");
                string crash = File.ReadAllText(Directory.GetFiles(directory).Single());
                Check(!crash.Contains("Sensitive-Name") && crash.Length < 96, "Crash file retained private data");
            }
            using (var client = Open())
            {
                client.Update(false, true, false, false);
                await client.FlushAsync();
                var error = Take("errors");
                Check(error.GetProperty("counts").GetProperty("crash").GetInt32() == 1 &&
                    error.GetProperty("feature").GetString() == "app" && !Directory.EnumerateFiles(directory).Any(),
                    "Crash was not consumed exactly once");
                client.RecordCrash(new IOException(Sensitive));
                client.Update(false, false, true, false);
                Check(!Directory.EnumerateFiles(directory).Any(), "Diagnostic opt-out kept the crash");
                Exercise(client);
                client.Frame(17, 16);
                client.Frame(40, 16);
                client.Frame(500, double.NaN);
                client.Measure(PerformanceMetric.StudioOpen, -10);
                client.Measure(PerformanceMetric.Frame, double.PositiveInfinity);
                client.Measure((PerformanceMetric)999, 217);
                await client.FlushAsync();
                var counts = Take("performance").GetProperty("counts");
                string[] expected = ["startup_le_500ms", "frame_le_33ms", "frame_le_100ms",
                    "frame_ontime", "frame_late", "ram_le_128mb"];
                Check(counts.EnumerateObject().Count() == expected.Length &&
                    expected.All(key => counts.GetProperty(key).GetInt32() == 1), "Timing buckets");
                clock.Advance(100);
                await client.FlushAsync();
                counts = Take("performance").GetProperty("counts");
                Check(counts.GetProperty("cpu_le_5pct").GetInt32() == 1 &&
                    counts.GetProperty("ram_gt_512mb").GetInt32() == 1 && reports.Count == 0 &&
                    !Directory.EnumerateFiles(directory).Any(), "Process resource ranges or performance isolation");
                client.Update(true, true, true, true);
                Exercise(client);
                await client.FlushAsync();
                Check(reports.Count == 0 && !clock.Running && samples == 2 && !Directory.EnumerateFiles(directory).Any(),
                    "Pause kept collecting");
                client.Update(true, false, false, false);
                await client.FlushAsync();
                var fresh = Take("usage");
                Check(fresh.GetProperty("installation").GetString() != token &&
                    !fresh.GetProperty("counts").TryGetProperty("launch", out _), "Replayed paused events or ID");
                client.Clear();
                Check(!Directory.EnumerateFiles(directory).Any(), "Clear kept ID");
            }
            File.WriteAllText(Path.Combine(directory, "crash"), Sensitive);
            using (var client = Open())
            {
                client.Update(false, true, false, false);
                await client.FlushAsync();
                Check(reports.Count == 0 && !Directory.EnumerateFiles(directory).Any(), "Corrupt crash was forwarded");
                client.RecordCrash(new IOException(Sensitive));
            }
            clock.Advance(8 * 24 * 3600);
            using (var client = Open())
            {
                client.Update(false, true, false, false);
                await client.FlushAsync();
                Check(reports.Count == 0 && !Directory.EnumerateFiles(directory).Any(), "Stale crash was forwarded");
            }
            CheckFingerprints();
            CheckDestination(directory);
            await CheckFrameDuringSample(directory, clock);
            await CheckFailures(directory, clock);
        }
        finally { temp.Delete(recursive: true); }
    }

    private static void CheckDestination(string directory)
    {
        var day = new DateOnly(2027, 1, 1);
        var signature = ErrorSignature.From(new IOException(Sensitive), ErrorFeature.App);
        const string preview = "http://127.0.0.1:8787";
        var first = new InsightsFiles(directory, preview);
        string installation = first.Installation(day);
        first.SaveCrash(day, signature);
        var same = new InsightsFiles(directory, preview);
        Check(same.Installation(day) == installation && same.TakeCrash(day) == signature, "Same destination lost data");
        foreach (string destination in new[] { "http://127.0.0.1:8788", "https://reports.example", "https://other.example" })
        {
            first.SaveCrash(day, signature);
            var next = new InsightsFiles(directory, destination);
            Check(next.TakeCrash(day) == null && next.Installation(day) != installation,
                "A new reporting destination inherited a pending crash or usage ID");
            first = next;
            installation = next.Installation(day);
        }
        Check(Directory.GetFiles(directory).Length == 1 && Directory.GetDirectories(directory).Length == 0,
            "Destination changes left stale reporting files");
        first.ForgetUsage();
    }

    private static async Task CheckFrameDuringSample(string directory, TestClock clock)
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        using var client = new InsightsClient(directory, (_, _) => Task.FromResult(true), clock, () =>
        {
            entered.TrySetResult();
            if (!release.Wait(TimeSpan.FromSeconds(15))) release.Set();
            return default;
        });
        client.Update(false, false, true, false);
        Task flush = Task.Run(client.FlushAsync);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            client.Frame(16, 16);
            Check(!flush.IsCompleted && !release.IsSet, "Frame waited for the resource sampler");
        }
        finally
        {
            release.Set();
            await flush;
        }
    }

    private static void CheckFingerprints()
    {
        static ErrorSignature Capture(int value)
        {
            try { Roster.Label((Activity)value); }
            catch (ArgumentOutOfRangeException e) { return ErrorSignature.From(e, ErrorFeature.App); }
            throw new InvalidOperationException("Expected invalid toy");
        }
        var signature = Capture(1001);
        Check(signature == Capture(1002) &&
            signature != ErrorSignature.From(new ArgumentOutOfRangeException(Sensitive), ErrorFeature.App),
            "Fingerprint ignored Moss code locations or depended on exception details");
    }

    private static void Exercise(InsightsClient client)
    {
        client.Count(UsageEvent.Launch);
        client.Measure(PerformanceMetric.Startup, 124.567);
        var error = new IOException(Sensitive) { Data = { ["message"] = Sensitive } };
        client.Error(error, ErrorFeature.Renderer);
        client.RecordCrash(error);
    }

    private static async Task CheckFailures(string directory, TestClock clock)
    {
        List<byte[]> sent = [];
        using (var client = new InsightsClient(directory, (payload, _) =>
        {
            sent.Add(payload);
            throw new IOException("offline");
        }, clock, () => default))
        {
            client.Update(false, true, false, false);
            foreach (var feature in Enum.GetValues<ErrorFeature>()) client.Error(new IOException(), feature);
            await client.FlushAsync();
            await client.FlushAsync();
            await client.FlushAsync();
            Check(sent.Count == 8 && sent.Take(4).Zip(sent.Skip(4)).All(pair => pair.First.SequenceEqual(pair.Second)),
                "Unbounded errors or non-idempotent retries");
            client.Error(new IOException());
            await client.FlushAsync();
            client.Update(false, false, false, false);
            client.Update(false, true, false, false);
            await client.FlushAsync();
            Check(sent.Count == 9, "Retried after opt-out");
        }

        sent.Clear();
        using (var client = new InsightsClient(directory, (payload, _) =>
        {
            sent.Add(payload);
            return Task.FromResult(sent.Count > 2);
        }, clock, () => default))
        {
            client.Update(true, false, false, false);
            await client.FlushAsync();
            clock.Advance(900);
            await client.FlushAsync();
            clock.Advance(900);
            await client.FlushAsync();
            JsonElement Counts(int index) => JsonSerializer.Deserialize<JsonElement>(sent[index]).GetProperty("counts");
            Check(sent.Count == 4 && sent[0].SequenceEqual(sent[1]) &&
                Counts(2).GetProperty("active").GetInt32() == 1 && !Counts(3).TryGetProperty("active", out _),
                "An outage lost or repeated the daily active marker");
            client.Update(false, false, true, false);
            for (int i = 0; i < 1_000_010; ++i) client.Frame(15, 16);
            await client.FlushAsync();
            Check(Counts(4).GetProperty("frame_ontime").GetInt32() == 1_000_000,
                "High-rate sample count exceeded receiver limit");
        }

        foreach (var stop in new Action<InsightsClient>[] {
            c => c.Update(false, true, true, false), c => c.Update(true, true, true, true),
            c => c.Clear(), c => c.Dispose() })
        {
            int attempts = 0;
            using var client = new InsightsClient(directory, async (_, token) =>
            {
                ++attempts;
                await Task.Delay(Timeout.Infinite, token);
                return true;
            }, clock, () => default);
            client.Update(true, true, true, false);
            Exercise(client);
            Task pending = client.FlushAsync();
            await client.FlushAsync();
            stop(client);
            await pending.WaitAsync(TimeSpan.FromSeconds(3));
            Check(attempts == 1, "Overlapping sends or continued after cancellation");
        }
    }

    private sealed class TestClock : TimeProvider
    {
        private DateTimeOffset now = new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => now;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => now.Ticks;
        public void Advance(int seconds) => now = now.AddSeconds(seconds);
        public bool Running => fire != null;
        private Action? fire;
        public void Fire() => fire?.Invoke();

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Check(!Running && dueTime == TimeSpan.FromMinutes(1) && period == TimeSpan.FromMinutes(15),
                "Overlapping or overly frequent reporting timer");
            fire = () => callback(state);
            return new StubTimer(() => fire = null);
        }

        private sealed class StubTimer(Action stop) : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => throw new NotSupportedException();
            public void Dispose() => stop();
            public ValueTask DisposeAsync() { Dispose(); return ValueTask.CompletedTask; }
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
