using System.Diagnostics;
using System.Runtime.InteropServices;
using Moss.Core;
using Moss.Support.Insights;

namespace Moss.Linux;

// Never unwind a managed exception through a GObject signal or GLib timer.
internal static class Guard
{
    internal static Action? Quit;
    internal static Action<Exception>? RecordCrash;
    internal static bool Failed { get; private set; }

    internal static void Run(Action action)
    {
        if (Failed) return;
        try { action(); }
        catch (Exception error)
        {
            Failed = true;
            RecordCrash?.Invoke(error);
            Console.Error.WriteLine($"Moss could not continue. {error}");
            Quit?.Invoke();
        }
    }
}

internal static class Program
{
    internal static string Version => typeof(Program).Assembly.GetName().Version!.ToString(3);

    static int Main(string[] args)
    {
        if (args is ["--version"]) { Console.WriteLine($"Moss {Version}"); return 0; }
        if (args is ["--help"] or ["-h"]) { Console.WriteLine("Usage: Moss [--version | --smoke-test]"); return 0; }
        bool smoke = args is ["--smoke-test"];
        if (args.Length != 0 && !smoke)
        {
            Console.Error.WriteLine("Unknown option. Use Moss --help.");
            return 2;
        }
        if (!OperatingSystem.IsLinux())
        {
            Console.Error.WriteLine("This build needs a Linux desktop.");
            return 1;
        }
        try
        {
            return Run(smoke);
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
            Console.Error.WriteLine("Moss needs GTK 3, Cairo and JavaScriptCoreGTK 4.1. See linux/README.md.");
            Console.Error.WriteLine(e.Message);
            return 1;
        }
    }

    static int Run(bool smoke)
    {
        long started = Stopwatch.GetTimestamp();
        Native.g_set_prgname("moss");
        if (Native.gtk_init_check(0, 0) == 0)
        {
            Console.Error.WriteLine("Moss needs a graphical session. Check DISPLAY or WAYLAND_DISPLAY.");
            return 1;
        }

        // The session bus routes subsequent launches to this instance. Smoke
        // tests get their own application and never touch a running desktop pet.
        var app = Native.gtk_application_new(smoke ? null : "dev.aryanastra.Moss", smoke ? 32 : 0);
        if (app == 0) return 1;
        Session? session = null;
        void Quit() => Native.g_application_quit(app);
        Guard.Quit = Quit;
        Native.Activate activate = (_, _) => Guard.Run(() =>
        {
            session ??= new Session(app, Quit, smoke, started);
            session.Show();
        });
        try
        {
            Native.g_signal_connect_data(app, "activate", activate, 0, 0, 0);
            int result = Native.g_application_run(app, 0, 0);
            return Guard.Failed ? 1 : result;
        }
        finally
        {
            session?.Dispose();
            Guard.RecordCrash = null;
            Guard.Quit = null;
            Native.g_object_unref(app);
            GC.KeepAlive(activate);
        }
    }
}

internal sealed class Session : IDisposable
{
    readonly PetRenderer renderer = new();
    readonly PetSounds sounds;
    readonly DesktopPet pet;
    readonly StudioWindow studio;
    readonly SettingsStore? store;
    readonly InsightsClient? insights;
    readonly Native.Tick tick;
    uint timer, interval = ActiveInterval;
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly bool desktopAvailable;
    readonly Action quit;
    Settings current;
    double last, saveAt = double.PositiveInfinity;
    bool desktop;
    int testPage;

    internal Session(nint app, Action quit, bool smoke, long started)
    {
        this.quit = quit;
        store = smoke ? null : SettingsStore.Open();
        var privacyStore = new PrivacyStore(store?.DirectoryPath);
        var choices = default(PrivacyChoices);
        if (store != null && MossService.Available)
        {
            insights = new InsightsClient(store.DirectoryPath);
            choices = privacyStore.Load();
            Configure(choices);
            Guard.RecordCrash = insights.RecordCrash;
            store.ReportError = error => insights.Error(error, ErrorFeature.Storage);
        }
        var privacy = new PrivacySettings(privacyStore, choices, insights != null, Configure);
        sounds = new PetSounds(_ =>
        {
            try { return new SdlOutput(); }
            catch (Exception error) { insights?.Error(error, ErrorFeature.Audio); throw; }
        });
        current = store?.Load() ?? new Settings(Settings.Default.Pet with { Sound = false }, true);
        if (smoke) renderer.VerifyFrames();
        sounds.Volume = current.Pet.Sound ? current.Pet.Volume : 0;
        desktopAvailable = DesktopPet.Available;
        pet = new DesktopPet(renderer, current.Pet, Sound);
        studio = new StudioWindow(renderer, current.Pet, desktopAvailable, Changed, Play, Sound, SetDesktop, quit,
            privacy, new ContactClient(offline: smoke));
        Native.gtk_application_add_window(app, studio.Handle);
        var logo = Path.Combine(AppContext.BaseDirectory, "moss.png");
        if (File.Exists(logo)) Native.gtk_window_set_icon_from_file(studio.Handle, logo, 0);
        studio.MinimizeOnClose = Native.g_application_get_dbus_connection(app) == 0;
        SetDesktop(current.Desktop);
        tick = _ =>
        {
            uint source = timer;
            Guard.Run(Tick);
            return source == timer ? 1 : 0; // Drop the old timer after a cadence change.
        };
        timer = Native.g_timeout_add(interval, tick, 0);
        clock.Restart();
        insights?.Count(UsageEvent.Launch);
        insights?.Count(UsageEvent.Illustrated);
        insights?.CountPet(Roster.Current(current.Pet));
        insights?.Measure(PerformanceMetric.Startup, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
    }

    void Configure(PrivacyChoices choices) =>
        insights?.Update(choices.Usage, choices.Diagnostics, choices.Performance, paused: false);

    internal void Show()
    {
        long started = Stopwatch.GetTimestamp();
        studio.Show();
        insights?.Count(UsageEvent.StudioOpen);
        insights?.Measure(PerformanceMetric.StudioOpen, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
    }

    void Play(Act action)
    {
        if (desktop) pet.Play(action);
        else Sound(action);
    }

    void Sound(Act action)
    {
        if (current.Pet.Sound) sounds.Play(current.Pet.Pet, action, current.Pet.Breed);
    }

    void Changed(Preferences value)
    {
        if (!Roster.Current(current.Pet).Matches(value))
        {
            sounds.Stop();
            insights?.Count(UsageEvent.CompanionChange);
            insights?.CountPet(Roster.Current(value));
        }
        current = current with { Pet = value };
        pet.SetPreferences(value);
        sounds.Volume = value.Sound ? value.Volume : 0;
        saveAt = clock.Elapsed.TotalSeconds + .35;
    }

    void SetDesktop(bool enabled)
    {
        desktop = enabled && desktopAvailable;
        studio.SetDesktop(desktop);
        pet.SetEnabled(desktop);
        // Opening Studio on Wayland must not reset a saved X11 preference.
        if (!desktopAvailable || enabled == current.Desktop) return;
        if (!enabled) sounds.Stop();
        current = current with { Desktop = enabled };
        saveAt = clock.Elapsed.TotalSeconds + .35;
    }

    // Keep the X11 pointer sampler responsive even when Studio is closed.
    // With neither window active we only need to service saves and resumes.
    private const uint ActiveInterval = 16;
    internal static uint TickInterval(bool desktop, bool visible) => desktop || visible ? ActiveInterval : 250;

    void Tick()
    {
        double now = clock.Elapsed.TotalSeconds;
        bool visible = studio.Tick(now);
        if (desktop) pet.Tick((float)(now - last));
        uint next = TickInterval(desktop, visible);
        if (store != null && next != interval)
        {
            interval = next;
            timer = Native.g_timeout_add(interval, tick, 0);
        }
        else if (interval == ActiveInterval && last > 0 && insights?.PerformanceEnabled == true)
            insights.Frame((now - last) * 1000, ActiveInterval);
        last = now;
        if (now >= saveAt) Save();
        if (store == null && now >= .2 * (testPage + 1))
        {
            if (++testPage < StudioWindow.PageCount) studio.SelectPage(testPage);
            else if (testPage == StudioWindow.PageCount) studio.SetMini(true);
            else if (testPage == StudioWindow.PageCount + 1) studio.SelectPage(0);
            else
            {
                Console.WriteLine($"Moss Studio smoke test passed (desktop overlay: {desktopAvailable}).");
                quit();
            }
        }
    }

    void Save()
    {
        if (store != null && double.IsFinite(saveAt)) store.Save(current);
        saveAt = double.PositiveInfinity;
    }

    public void Dispose()
    {
        Native.g_source_remove(timer);
        Save();
        studio.Dispose();
        pet.Dispose();
        renderer.Dispose();
        sounds.Dispose();
        insights?.Dispose();
    }
}

internal static class Native
{
    const string Gtk = "libgtk-3.so.0", Gio = "libgio-2.0.so.0", GLib = "libglib-2.0.so.0", GObject = "libgobject-2.0.so.0";
    internal delegate void Activate(nint app, nint data);
    internal delegate int Tick(nint data);
    [DllImport(GLib)] internal static extern void g_set_prgname(string name);
    [DllImport(Gtk)] internal static extern int gtk_init_check(nint argc, nint argv);
    [DllImport(Gtk)] internal static extern nint gtk_application_new(string? id, int flags);
    [DllImport(Gtk)] internal static extern void gtk_application_add_window(nint app, nint window);
    [DllImport(Gtk)] internal static extern int gtk_window_set_icon_from_file(nint window, string path, nint error);
    [DllImport(Gtk)] internal static extern void gtk_window_iconify(nint window);
    [DllImport(GObject)] internal static extern nuint g_signal_connect_data(nint app, string signal, Activate callback, nint data, nint destroy, int flags);
    [DllImport(GObject)] internal static extern void g_object_unref(nint obj);
    [DllImport(Gio)] internal static extern int g_application_run(nint app, int argc, nint argv);
    [DllImport(Gio)] internal static extern void g_application_quit(nint app);
    [DllImport(Gio)] internal static extern nint g_application_get_dbus_connection(nint app);
    [DllImport(GLib)] internal static extern uint g_timeout_add(uint interval, Tick callback, nint data);
    [DllImport(GLib)] internal static extern int g_source_remove(uint id);
}
