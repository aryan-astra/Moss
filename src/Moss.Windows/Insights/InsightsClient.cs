using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Moss.Core;
using Activity = Moss.Core.Activity;

namespace Moss.Windows.Insights;

internal enum UsageEvent
{
    Launch, StudioOpen, CompanionChange, ToyStart, PocketOpen, LampToggle, HomeStart, Illustrated, Sculpted
}

internal enum PerformanceMetric { Startup, Frame, StudioOpen }

internal sealed class InsightsClient : IDisposable
{
    internal static readonly string Version = typeof(InsightsClient).Assembly.GetName().Version!.ToString(3);
    private static readonly TimeSpan Period = TimeSpan.FromMinutes(15);
    private static readonly JsonSerializerOptions Json = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };
    private static readonly string[][] TimingKeys = Enum.GetValues<PerformanceMetric>().Select(metric =>
        new[] { "_le_16ms", "_le_33ms", "_le_100ms", "_le_500ms", "_le_2000ms", "_gt_2000ms" }
            .Select(bucket => JsonNamingPolicy.SnakeCaseLower.ConvertName(metric.ToString()) + bucket).ToArray()).ToArray();

    private readonly object gate = new();
    private readonly InsightsFiles files;
    private readonly Func<byte[], CancellationToken, Task<bool>>? send;
    private readonly TimeProvider clock;
    private readonly Func<(double CpuSeconds, long Bytes)> resources;
    private readonly Dictionary<string, int> usage = [], performance = [];
    private readonly Dictionary<ErrorSignature, Dictionary<string, int>> errors = [];
    private readonly List<byte[]> retry = [];
    private DateOnly retryDay, activeDay;
    private long activeAt, sampledAt;
    private double? cpuSeconds;
    private ITimer? timer;
    private CancellationTokenSource? sending;
    private bool usageOn, errorsOn, disposed;
    private volatile bool performanceOn;
    private (bool, bool, bool, bool)? configured;

    public InsightsClient() : this(Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData), "Moss", "insights"),
        MossService.Available ? MossService.ReportAsync : null, TimeProvider.System, ReadResources) { }

    internal InsightsClient(string directory, Func<byte[], CancellationToken, Task<bool>>? send,
        TimeProvider clock, Func<(double CpuSeconds, long Bytes)> resources)
    {
        files = new(directory);
        this.send = send;
        this.clock = clock;
        this.resources = resources;
    }

    public bool PerformanceEnabled => performanceOn;
    private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    public void Update(bool usage, bool diagnostics, bool performance, bool paused)
    {
        lock (gate)
        {
            var next = (usage, diagnostics, performance, paused);
            if (disposed || configured == next) return;
            configured = next;
            Cancel();
            if (!usage)
            {
                activeDay = default;
                files.ForgetUsage();
            }
            if (!diagnostics) files.ForgetCrash();

            bool enabled = send != null && !paused;
            if (!usageOn && enabled && usage) activeAt = clock.GetTimestamp();
            usageOn = enabled && usage;
            performanceOn = enabled && performance;
            if (!usageOn) this.usage.Clear();
            if (!performanceOn)
            {
                this.performance.Clear();
                cpuSeconds = null;
            }
            if (errorsOn != (enabled && diagnostics))
            {
                errorsOn = enabled && diagnostics;
                if (errorsOn)
                {
                    AppDomain.CurrentDomain.UnhandledException += Unhandled;
                    if (files.TakeCrash(Today) is { } crash) errors[crash] = new() { ["crash"] = 1 };
                }
                else
                {
                    AppDomain.CurrentDomain.UnhandledException -= Unhandled;
                    errors.Clear();
                }
            }
            if (usageOn || errorsOn || performanceOn)
                timer ??= clock.CreateTimer(Tick, null, TimeSpan.FromMinutes(1), Period);
            else StopTimer();
        }
    }

    public void Count(UsageEvent action)
    {
        lock (gate)
            if (usageOn && Enum.IsDefined(action))
                Add(usage, JsonNamingPolicy.SnakeCaseLower.ConvertName(action.ToString()));
    }

    public void CountPet(Companion pet)
    {
        lock (gate)
            if (usageOn && Roster.Companions.Contains(pet))
                Add(usage, "pet_" + pet.Id);
    }

    public void CountToy(Activity activity)
    {
        lock (gate)
        {
            if (!usageOn || activity is not (Activity.Yarn or Activity.Football or Activity.Bubble or Activity.Butterfly)) return;
            Add(usage, "toy_start");
            Add(usage, "toy_" + activity.ToString().ToLowerInvariant());
        }
    }

    public void Error(Exception error, ErrorFeature feature = ErrorFeature.App)
    {
        lock (gate)
        {
            if (!errorsOn || !Enum.IsDefined(feature) || error is OperationCanceledException) return;
            ErrorSignature signature;
            try { signature = ErrorSignature.From(error, feature); }
            catch (Exception) { return; }
            if (!errors.TryGetValue(signature, out var counts))
            {
                if (errors.Count >= 4) return;
                errors.Add(signature, counts = []);
            }
            Add(counts, "handled");
        }
    }

    private void Unhandled(object sender, UnhandledExceptionEventArgs args)
    {
        if (args.IsTerminating && args.ExceptionObject is Exception error) RecordCrash(error);
    }

    internal void RecordCrash(Exception error)
    {
        // Never wait on the sender or interfere with normal crash handling.
        if (!Monitor.TryEnter(gate)) return;
        try { if (errorsOn) files.SaveCrash(Today, ErrorSignature.From(error, ErrorFeature.App)); }
        catch (Exception) { }
        finally { Monitor.Exit(gate); }
    }

    public void Frame(double elapsedMs, double budgetMs)
    {
        if (!performanceOn || !double.IsFinite(budgetMs) || budgetMs <= 0) return;
        lock (gate)
        {
            if (!performanceOn || !double.IsFinite(elapsedMs) || elapsedMs < 0) return;
            AddTiming(PerformanceMetric.Frame, elapsedMs);
            Add(performance, elapsedMs > budgetMs * 1.5 ? "frame_late" : "frame_ontime");
        }
    }

    public void Measure(PerformanceMetric metric, double milliseconds)
    {
        if (!performanceOn || !Enum.IsDefined(metric) || !double.IsFinite(milliseconds) || milliseconds < 0) return;
        lock (gate)
            if (performanceOn) AddTiming(metric, milliseconds);
    }

    private void AddTiming(PerformanceMetric metric, double ms)
    {
        int bucket = ms switch { <= 16 => 0, <= 33 => 1, <= 100 => 2, <= 500 => 3, <= 2000 => 4, _ => 5 };
        Add(performance, TimingKeys[(int)metric][bucket]);
    }

    private static void Add(Dictionary<string, int> counts, string key, int amount = 1) =>
        counts[key] = Math.Min(1_000_000, counts.GetValueOrDefault(key) + amount);

    private static (double, long) ReadResources()
    {
        using var process = Process.GetCurrentProcess();
        return (process.TotalProcessorTime.TotalSeconds / Environment.ProcessorCount, process.WorkingSet64);
    }

    private void SampleResources()
    {
        try
        {
            var (cpu, bytes) = resources();
            long now = clock.GetTimestamp();
            if (bytes > 0) Add(performance, bytes switch
            {
                <= 128L << 20 => "ram_le_128mb", <= 256L << 20 => "ram_le_256mb",
                <= 512L << 20 => "ram_le_512mb", _ => "ram_gt_512mb"
            });
            if (cpuSeconds is { } previous && cpu >= previous && now > sampledAt)
            {
                double percent = 100 * (cpu - previous) / clock.GetElapsedTime(sampledAt, now).TotalSeconds;
                Add(performance, percent switch
                {
                    <= 1 => "cpu_le_1pct", <= 5 => "cpu_le_5pct", <= 15 => "cpu_le_15pct", _ => "cpu_gt_15pct"
                });
            }
            sampledAt = now;
            cpuSeconds = cpu;
        }
        catch (Exception) { /* Process counters may be inaccessible. */ }
    }

    private sealed record Batch(string Category, Dictionary<string, int> Counts,
        string? Installation = null, ErrorSignature? Error = null)
    {
        public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(new
        {
            schema = 1, id = Guid.NewGuid().ToString("N"), platform = "windows", version = Version,
            category = Category, counts = Counts, installation = Installation,
            feature = Error?.Feature.ToString().ToLowerInvariant(), code = Error?.Code.ToString().ToLowerInvariant(),
            fingerprint = Error?.Fingerprint
        }, Json);
    }

    private List<Batch> Collect(DateOnly day)
    {
        List<Batch> batches = [];
        if (usageOn)
        {
            long now = clock.GetTimestamp();
            int seconds = (int)Math.Clamp(clock.GetElapsedTime(activeAt, now).TotalSeconds, 0, Period.TotalSeconds);
            if (seconds > 0) Add(usage, "active_seconds", seconds);
            activeAt = now;
            if (activeDay != day) Add(usage, "active");
            if (usage.Count > 0) batches.Add(new("usage", new(usage), files.Installation(day)));
            usage.Clear();
        }
        if (errorsOn)
        {
            foreach (var (signature, counts) in errors) batches.Add(new("errors", counts, Error: signature));
            errors.Clear();
        }
        if (performanceOn)
        {
            SampleResources();
            if (performance.Count > 0) batches.Add(new("performance", new(performance)));
            performance.Clear();
        }
        return batches;
    }

    private void Tick(object? state) => _ = FlushAsync();

    internal async Task FlushAsync()
    {
        using var attempt = new CancellationTokenSource();
        try
        {
            List<Batch> batches;
            byte[][] previous;
            lock (gate)
            {
                if (send == null || timer == null || sending != null) return;
                sending = attempt;
                var day = Today;
                previous = retryDay == day ? retry.ToArray() : [];
                retry.Clear();
                retryDay = day;
                batches = Collect(day);
            }
            // One retry on the next scheduled tick, same UTC day and batch ID.
            // Never hold the gate while serializing or waiting for the network.
            foreach (var payload in previous)
            {
                if (attempt.IsCancellationRequested) return;
                await TrySend(payload).ConfigureAwait(false);
            }
            foreach (var batch in batches)
            {
                if (attempt.IsCancellationRequested) return;
                byte[] payload = batch.Encode();
                bool accepted = await TrySend(payload).ConfigureAwait(false);
                lock (gate)
                {
                    if (attempt.IsCancellationRequested) return;
                    if (!accepted) retry.Add(payload);
                    else if (batch.Installation != null) activeDay = retryDay;
                }
            }

            async Task<bool> TrySend(byte[] payload)
            {
                if (attempt.IsCancellationRequested) return false;
                try { return await send(payload, attempt.Token).ConfigureAwait(false); }
                catch (Exception) { return false; }
            }
        }
        catch (Exception) { /* Reporting must not interrupt the companion. */ }
        finally
        {
            lock (gate)
                if (sending == attempt) sending = null;
        }
    }

    public void Clear()
    {
        lock (gate)
        {
            Cancel();
            usage.Clear();
            performance.Clear();
            errors.Clear();
            activeAt = clock.GetTimestamp();
            activeDay = default;
            cpuSeconds = null;
            files.ForgetUsage();
            files.ForgetCrash();
        }
    }

    private void Cancel()
    {
        if (sending != null) _ = sending.CancelAsync();
        retry.Clear();
    }

    private void StopTimer()
    {
        timer?.Dispose();
        timer = null;
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            StopTimer();
            Cancel();
            if (errorsOn) AppDomain.CurrentDomain.UnhandledException -= Unhandled;
            errorsOn = usageOn = performanceOn = false;
            usage.Clear();
            performance.Clear();
            errors.Clear();
        }
    }
}
