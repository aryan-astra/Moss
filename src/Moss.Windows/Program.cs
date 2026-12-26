using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Moss.Tests")]

namespace Moss.Windows;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args) =>
        args.Contains("--smoke-test") ? SmokeCheck.Run() : RunDesktop(args);

    private static int RunDesktop(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        using var signal = new EventWaitHandle(false, EventResetMode.AutoReset,
            @"Local\Moss.Companion.Studio.v2", out bool first);
        if (!first)
        {
            signal.Set();
            return 0;
        }
        using var app = new CompanionApp(signal, args.Contains("--anime"));
        if (args.Contains("--studio")) app.OpenStudio();
        Application.Run(app);
        return 0;
    }

    internal static Icon LoadIcon(Size? size = null)
    {
        using var data = typeof(Program).Assembly.GetManifestResourceStream("Moss.ico")!;
        using var icon = new Icon(data, size ?? SystemInformation.SmallIconSize);
        return (Icon)icon.Clone();
    }
}
