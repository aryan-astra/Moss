using System.Diagnostics;
using Moss.Core;
using Moss.Windows;

// Opt-in. Compare two revisions on the same machine. Timing thresholds
// would reflect the load on a CI worker as much as the cost of the artwork.
internal static class RenderBench
{
    public static void Run()
    {
        using var renderer = new PetRenderer();
        using var process = Process.GetCurrentProcess();
        var moss = new Preferences { Pet = Species.Bean };
        var midnight = new Preferences { Pet = Species.BlackCat, Guest = true };
        Console.WriteLine("scenario,frames,scale,median_ms,p95_ms,cpu_ms_per_frame,managed_bytes_per_frame");
        Sample("moss-rest", moss, Act.Idle, .56f);
        Sample("moss-run", moss, Act.Run, .56f);
        Sample("midnight-drag", midnight, Act.Drag, .56f);
        Sample("headphones", midnight, Act.Idle, .84f, true);
        Sample("studio", moss, Act.Run, 1.62f);
        Sample("sculpted", moss with { Sculpted = true }, Act.Run, .56f);

        void Sample(string scenario, Preferences options, Act action, float scale, bool music = false)
        {
            const int count = 360;
            double[] times = new double[count];
            void Render(int i)
            {
                float t = i / 60f;
                var pose = Choreography.Preview(action, t, action == Act.Idle ? 0 : t * 1.6f) with
                {
                    Listening = music, Beat = music ? .5f + .5f * MathF.Sin(9 * t) : 0,
                    AimX = 24 * MathF.Sin(3 * t), AimY = -18 * MathF.Cos(3 * t)
                };
                renderer.Render(options, pose, scale);
                if (renderer.LiveFrame == options.Sculpted || renderer.Bounds.IsEmpty)
                    throw new InvalidOperationException($"Missing {scenario} rendering. {LiveArt.Failure}");
            }
            for (int i = 0; i < 90; ++i) Render(i);
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            var started = process.TotalProcessorTime;
            for (int i = 0; i < count; ++i)
            {
                long time = Stopwatch.GetTimestamp();
                Render(i);
                times[i] = Stopwatch.GetElapsedTime(time).TotalMilliseconds;
            }
            var cpu = (process.TotalProcessorTime - started).TotalMilliseconds;
            long allocated = GC.GetAllocatedBytesForCurrentThread() - bytes;
            Array.Sort(times);
            Console.WriteLine(FormattableString.Invariant(
                $"{scenario},{count},{scale},{times[count / 2]:F3},{times[count * 95 / 100]:F3},{cpu / count:F3},{allocated / count}"));
        }
    }
}
