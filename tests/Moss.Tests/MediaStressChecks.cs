using System.Diagnostics;
using System.Runtime.InteropServices;
using Moss.Core;
using Moss.Windows;

internal static class MediaStressChecks
{
    [DllImport("user32.dll", SetLastError = true)]
    static extern int GetGuiResources(nint process, uint flags);

    readonly record struct Usage(long ManagedBytes, int Gdi, int User, int Handles);

    static Usage Measure(Process process, int cycles)
    {
        Application.DoEvents();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        process.Refresh();
        var usage = new Usage(GC.GetTotalMemory(false), GetGuiResources(process.Handle, 0),
            GetGuiResources(process.Handle, 1), process.HandleCount);
        if (usage.Gdi <= 0 || usage.User <= 0)
            throw new Exception("Unable to measure Windows GUI resources");
        Console.WriteLine($"Media stress after {cycles} cycles: {usage}, private bytes {process.PrivateMemorySize64}");
        return usage;
    }

    public static void Run()
    {
        if (!Environment.UserInteractive)
            throw new InvalidOperationException("Media stress requires an interactive Windows desktop");
        var desktop = SystemInformation.VirtualScreen;
        var area = new Rectangle(desktop.Left - 2000, desktop.Top - 1400, 1800, 1200);
        var pet = new Rectangle(area.Left + 780, area.Top + 500, 220, 220);
        using var process = Process.GetCurrentProcess();
        using var popup = new MediaPopup(_ => throw new Exception("Unexpected media action"));
        using var renderer = new PetRenderer();
        using var overlay = new Overlay();
        using var target = new PlayTarget((_, _) => throw new Exception("Unexpected headset click"));
        using var painted = new Bitmap(568, 224);
        var mask = new HeadsetMask();
        var options = new Preferences { Pet = Species.BlackCat, Effects = false, Sculpted = false };
        float[] scales = [1, 1.25f, 2];
        Form? form = null;

        void Cycle(int i)
        {
            var pose = new Pose(Heading: i % 8 * MathF.PI / 4, Listening: true, Beat: i % 9 / 8f);
            overlay.Show(renderer.Render(options, pose, 1), pet.Location, 255);
            if (renderer.Headset == null || renderer.Headphones.IsEmpty)
                throw new Exception("Missing headphones during playback");
            mask.CopyFrom(renderer.Headset);
            var ears = Rectangle.Round(renderer.Headphones);
            ears.Offset(pet.Location);
            target.Show(Rectangle.Empty, new HeadsetTarget(ears, mask, i + 1));

            bool buttons = i % 2 == 0;
            float dpi = scales[i % scales.Length];
            var song = new MediaSnapshot(true, $"Stress {i}", "Local", "Fixture", buttons, buttons, buttons);
            popup.Present(song, pet, area, dpi);
            form ??= Application.OpenForms.Cast<Form>().Single(f => f.AccessibleName?.StartsWith("Stress ") == true);
            if (!popup.Visible || !area.Contains(popup.Bounds))
                throw new Exception("Media card was not shown offscreen");
            // Force a full paint even if Windows culls the offscreen window.
            form.DrawToBitmap(painted, form.ClientRectangle);
            popup.Present(song with { Level = 1 }, pet, area, dpi);
            form.Update();
            popup.Present(song, pet, area, dpi);
            form.Update();
            popup.Hide();
            target.Hide();
            mask.CopyFrom(null);
            overlay.Show(renderer.Render(options, pose with { Listening = false, Beat = 0 }, 1), pet.Location, 255);
            if (form.Visible || !string.IsNullOrEmpty(form.AccessibleName) ||
                renderer.Headset != null || !renderer.Headphones.IsEmpty)
                throw new Exception("Media UI remained active after playback stopped");
            if (i % 12 == 11) Application.DoEvents();
        }

        // Repeat identical combinations of heading, scale, controls and beat.
        const int warmup = 72, batch = 288;
        for (int i = 0; i < warmup; i++) Cycle(i);
        var baseline = Measure(process, warmup);
        for (int start = warmup; start < warmup + 2 * batch; start += batch)
        {
            for (int i = start; i < start + batch; i++) Cycle(i);
            var current = Measure(process, start + batch);
            if (current.ManagedBytes - baseline.ManagedBytes > 2 * 1024 * 1024 ||
                current.Gdi - baseline.Gdi > 12 || current.User - baseline.User > 12 ||
                current.Handles - baseline.Handles > 32)
                throw new Exception($"Media resources grew beyond tolerance from {baseline} to {current}");
        }
    }
}
