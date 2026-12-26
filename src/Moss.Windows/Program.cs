using System.Runtime.CompilerServices;
using Moss.Core;

[assembly: InternalsVisibleTo("Moss.Tests")]

namespace Moss.Windows;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        if (args.Contains("--smoke-test"))
        {
            try
            {
                using var icon = LoadIcon();
                using var renderer = new PetRenderer();
                foreach (var pet in Enum.GetValues<Species>())
                {
                    var frame = renderer.Render(new() { Pet = pet }, Choreography.Preview(Act.Speak, .3f, .45f), .68f);
                    if (frame.GetPixel(0, 0).A != 0 || frame.GetPixel(frame.Width / 2, frame.Height / 2).A == 0)
                        return 2;
                }
                return 0;
            }
            catch { return 1; }
        }

        using var signal = new EventWaitHandle(false, EventResetMode.AutoReset,
            @"Local\Moss.Companion.Studio.v2", out bool first);
        if (!first)
        {
            signal.Set();
            return 0;
        }
        using var app = new CompanionApp(signal);
        if (args.Contains("--studio")) app.OpenStudio();
        Application.Run(app);
        return 0;
    }

    internal static Icon LoadIcon()
    {
        using var data = typeof(Program).Assembly.GetManifestResourceStream("Moss.ico")!;
        using var icon = new Icon(data, SystemInformation.SmallIconSize);
        return (Icon)icon.Clone();
    }
}
