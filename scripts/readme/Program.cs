using System.Drawing.Imaging;
using Moss.Core;
using Moss.Windows;

// Run from the repository root with FFmpeg on PATH.
// dotnet run --project scripts/readme -c Release -- assets/readme
internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length != 1) throw new ArgumentException("Supply an output directory.");
        string output = Directory.CreateDirectory(args[0]).FullName;
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        CaptureStudio(output);
        Animations.Export(output);
        if (LiveArt.Failure != null) throw new InvalidOperationException(LiveArt.Failure);
    }

    internal static Preferences Pet(string id) =>
        Roster.Companions.Single(p => p.Id == id).Select(new Preferences());

    static void CaptureStudio(string output)
    {
        // An unparented child draws only its own controls. No desktop capture,
        // tray app, playback, update checks or saved preferences are involved.
        var initial = Pet("midnight") with { ReducedMotion = true };
        using var studio = new StudioForm(initial, _ => { }, _ => { }, _ => { })
        {
            TopLevel = false, FormBorderStyle = FormBorderStyle.None, Visible = true
        };
        studio.Location = new Point(-20000, -20000);
        var tabs = studio.Controls.OfType<Panel>().Single(p => p.AccessibleName == "Studio sections")
            .Controls.OfType<StudioTab>().ToArray();
        var actions = studio.Controls.OfType<ActionPicker>().Single();

        Shot("Companions", initial, Act.Idle);
        Shot("Play", Pet("skipper") with { ReducedMotion = true }, Act.Pat);
        Shot("Looks", initial with
        {
            CoatColor = "#9d8fcd", EyeColor = "#209e8e", EarColor = "#f4ada8",
            EyeSize = 1.2f, EarSize = .85f, Anime = true
        }, Act.Sit);

        studio.Controls.OfType<HeadphonePreview>().Single().Checked = true;
        Shot("Settings", Pet("maple") with { ReducedMotion = true }, Act.Sit);

        void Shot(string tab, Preferences options, Act act)
        {
            studio.Sync(options);
            tabs.Single(t => t.Text == tab).PerformClick();
            actions.SelectAction(act);
            using var frame = new Bitmap(studio.Width, studio.Height, PixelFormat.Format24bppRgb);
            studio.DrawToBitmap(frame, studio.ClientRectangle);
            frame.Save(Path.Combine(output, tab.ToLowerInvariant() + ".png"), ImageFormat.Png);
        }
    }
}
