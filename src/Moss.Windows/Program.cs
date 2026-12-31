using System.Runtime.CompilerServices;
using Moss.Core;
using Velopack;

[assembly: InternalsVisibleTo("Moss.Tests")]
[assembly: InternalsVisibleTo("Moss.Readme")]
[assembly: InternalsVisibleTo("Moss.DesignLab")]

namespace Moss.Windows;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Contains("--smoke-test")) return SmokeCheck.Run();
        // Isolate the version-dependent Windows settings handler from
        // the desktop process. Never activate Studio for a lamp request.
        if (args is ["--night-light", "status" or "toggle" or "on" or "off"])
            return NightLightBridge.ExitCode(NightLightHandler.Run(args[1]));

        // Installer hooks must finish before single-instance activation or any UI.
        // A second launch should open Studio, never restart a pet already at work.
        if (File.Exists(Path.Combine(AppContext.BaseDirectory, "sq.version")) ||
            args is [var command, ..] && command.StartsWith("--veloapp-", StringComparison.OrdinalIgnoreCase))
            VelopackApp.Build().SetAutoApplyOnStartup(false).Run();
        return RunDesktop(args);
    }

    private static int RunDesktop(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        using var signal = new EventWaitHandle(false, EventResetMode.AutoReset,
            @"Local\Moss.Companion.Studio.v2", out bool first);
        if (!first)
        {
            // An already-running copy cannot inherit a local preview binding.
            // Tell the launcher instead of opening the wrong Studio.
            if (args.Contains("--support-preview")) return 2;
            signal.Set();
            return 0;
        }
        using var app = new CompanionApp(signal, args);
        if (args.Contains("--studio")) app.OpenStudio();
        Application.Run(app);
        return 0;
    }

    internal static Preferences Preview(Preferences saved, string[] args)
    {
        int index = Array.IndexOf(args, "--pet");
        if (index >= 0 && index + 1 < args.Length)
            foreach (var pet in Roster.Companions)
                if (pet.Id.Equals(args[index + 1], StringComparison.OrdinalIgnoreCase))
                {
                    saved = PersonalLooks.Select(saved, pet);
                    break;
                }
        if (args.Contains("--sculpted")) saved = saved with { Sculpted = true };
        return args.Contains("--anime") ? saved with { Anime = true } : saved;
    }

    internal static Icon LoadIcon(Size? size = null)
    {
        using var data = typeof(Program).Assembly.GetManifestResourceStream("Moss.ico")!;
        using var icon = new Icon(data, size ?? SystemInformation.SmallIconSize);
        return (Icon)icon.Clone();
    }
}
