using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.InteropServices;
using Moss.Core;
using Moss.Windows;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        // A failing owner draw in a hidden test window must fail the run,
        // never open a modal WinForms error dialog on the user's desktop.
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
        {
            Console.Error.WriteLine(e.Exception);
            Environment.ExitCode = 1;
        };
        if (args is ["--support-local-checks"])
        {
            SupportIntegrationChecks.Run().GetAwaiter().GetResult();
            return;
        }
        if (args is ["--support-checks"])
        {
            SupportChecks();
            return;
        }
        if (args is ["--lamp-qa", var lampFolder])
        {
            LampChecks.Export(lampFolder);
            return;
        }
        if (args is ["--pocket-qa", var pocketFolder])
        {
            PocketBadgeChecks.Export(pocketFolder);
            return;
        }
        if (args is ["--pocket-checks"])
        {
            PocketChecks();
            return;
        }
        if (args is ["--work-checks"])
        {
            WorkChecks();
            return;
        }
        if (args is ["--media-stress"])
        {
            MediaStressChecks.Run();
            return;
        }
        if (args is ["--media-session"])
        {
            Task.Run(MediaLifetimeChecks.SystemSession).GetAwaiter().GetResult();
            return;
        }
        if (args is ["--audio-device"])
        {
            AudioOutputChecks.EndpointMonitors();
            Task.Run(AudioOutputChecks.Device).GetAwaiter().GetResult();
            return;
        }
        if (args is ["--path-qa", var pathFolder, ..] && args.Length <= 3)
        {
            PathQa.Run(pathFolder, args.Length == 3 ? args[2] : null);
            return;
        }
        if (args is ["--motion-qa", var qaFolder])
        {
            MotionQa.Export(qaFolder);
            return;
        }
        if (args is ["--sculpted-motion-qa", var sculptedFolder])
        {
            MotionQa.ExportSculpted(sculptedFolder);
            return;
        }
        if (args is ["--render-bench"])
        {
            RenderBench.Run();
            return;
        }
        if (args is ["--sculpted-gallery", var modelFolder])
        {
            LiveGallery.Export(modelFolder, sculpted: true);
            return;
        }
        if (args is ["--live-gallery", var liveFolder])
        {
            LiveGallery.Export(liveFolder);
            return;
        }
        if (args is ["--anime-gallery", var folder])
        {
            Directory.CreateDirectory(folder);
            using var renderer = new PetRenderer();
            Gallery.Portraits(folder, renderer, anime: true);
            Gallery.Spring(folder, renderer);
            return;
        }
        if (args is ["--gallery", var directory])
        {
            Gallery.Export(directory);
            return;
        }
        LiveChecks.Run();
        Console.WriteLine($"All {Roster.Companions.Count} live companions passed in both styles");
        ButtonChecks.Run();
        FrameClockChecks.Run();
        PullCordChecks.Run();
        LampChecks.Run();
        LampGrabChecks.Run();
        LampLightChecks.Run();
        MovementChecks.Run();
        PursuitChecks.Run();
        WorkChecks();
        ReactionChecks.Run();
        Console.WriteLine("Movement, gestures and timing passed");
        ExcursionChecks.Run();
        LedgeChecks.Run();
        OutingChecks.Run();
        AdventureClockChecks.Run();
        CottageChecks.Run();
        Console.WriteLine("Leaps, ledges and cottage construction passed");
        ToyChecks.Run();
        Console.WriteLine("Toy physics, play and scoring passed");
        AudioChecks.Run();
        AudioOutputChecks.Run();
        MediaChecks.Run();
        MediaEfficiencyChecks.Run();
        MediaLifetimeChecks.Run();
        ListeningChecks.Run();
        Console.WriteLine("Voices, foley and mixing passed");
        RigChecks.Run();
        GroundedCatChecks.Run();
        TailMotionChecks.Run();
        BunnyMotionChecks.Run();
        PoseReliefChecks.Run();
        WoodlandChecks.Run();
        ShadowChecks.Run();
        SculptedPawChecks.Run();
        FlightPreviewChecks.Run();
        StanceChecks.Run();
        WaveChecks.Run();
        AccentChecks.Run();
        SilhouetteChecks.Run();
        JellyChecks.Run();
        // Retain the sculpted renderer’s projection, palette and material checks.
        HeadphoneChecks.Run();
        PortraitChecks.Run();
        AnimeChecks.Run();
        Console.WriteLine("Anatomy, stride and expression checks passed");
        StorageChecks.Run();
        SupportChecks();
        PocketChecks();
        PersonalLookChecks.Run();
        UpdateChecks.Run();
        Console.WriteLine("Storage and recovery checks passed");
        RasterChecks();
        Console.WriteLine("All residents, actions, coats and frame reuse passed");
        ContactChecks();
        Console.WriteLine("Pointer contact and display edge checks passed");
        ControlPaintChecks();
        Console.WriteLine("Studio control repaint checks passed");
        if (Environment.UserInteractive)
        {
            OverlayChecks.Run();
            MediaPopupChecks.Run();
            PlayTargetChecks.Run();
            ExplorerHintChecks.Run();
            NightLampChecks.Run();
            DirectPlayChecks.Run();
            StudioTouchChecks.Run();
            StudioMenuChecks.Run();
            StyleControlChecks.Run();
            StudioLookChecks.Run();
            PersonalLookChecks.Studio();
            StudioAccessibilityChecks.Run();
            Console.WriteLine("Native layered windows, toy overlays and scaling passed");
        }
    }

    static void SupportChecks()
    {
        MossServiceChecks.Run();
        ContactClientChecks.Run();
        PrivacyChecks.Run();
        InsightsChecks.Run();
        if (Environment.UserInteractive) StudioContactChecks.Run();
        Console.WriteLine("Local support, contact and independent reporting checks passed");
    }

    static void ControlPaintChecks()
    {
        // Reproduce the live WinForms case where the backing buffer still
        // contains a different control and no background pass precedes paint.
        using var card = new ChoiceTile(Roster.Name(Species.Cat), new Bitmap(40, 40));
        using var swatch = new ChoiceTile("Natural", Coat.Natural);
        using var toggle = new StudioSwitch("Outline");
        using var picker = new ActionPicker(_ => { });
        using var play = new StudioButton("Play") { Primary = true };
        Check(card, 119, 81, StudioArt.Paper);
        Check(swatch, 75, 63, StudioArt.Paper);
        Check(toggle, 229, 40, StudioArt.Paper);
        Check(picker, 118, 41, StudioArt.Linen);
        Check(play, 149, 41, StudioArt.Linen);

        static void Check(Control control, int width, int height, Color background)
        {
            control.Size = new Size(width, height);
            using var canvas = new Bitmap(width, height);
            using var g = Graphics.FromImage(canvas);
            g.Clear(Color.Magenta);
            using var paint = new PaintEventArgs(g, control.ClientRectangle);
            var method = control.GetType().GetMethod("OnPaint",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            method!.Invoke(control, [paint]);
            if (canvas.GetPixel(0, 0).ToArgb() != background.ToArgb())
                throw new Exception($"Stale studio pixels in {control.GetType().Name}");
        }
    }

    static void WorkChecks()
    {
        EditFocusChecks.Run();
        WorkAlongChecks.Run();
        WorkArtChecks.Run();
        SpeechChecks.Run();
        SpeechArtChecks.Run();
        Console.WriteLine("Desktop editing, typing, speech and combined animation passed");
    }

    static void PocketChecks()
    {
        FilePocketChecks.Run();
        PocketInviteChecks.Run();
        PocketPlayChecks.Run();
        PocketMotionChecks.Run();
        PocketBadgeChecks.Run();
        PocketTransferChecks.Run();
        PocketThumbnailChecks.Run();
        ScreenshotChecks.Run();
        if (Environment.UserInteractive)
        {
            FileDropChecks.Run();
            DesktopPocketChecks.Run();
            PocketPanelChecks.Run();
            PocketShadowChecks.Run();
        }
        Console.WriteLine("File pocket checks passed");
    }

    static void RasterChecks()
    {
        using var art = new PetRenderer();
        var fingerprints = new HashSet<int>();
        var prefs = new Preferences();
        foreach (var pet in Enum.GetValues<Species>())
        {
            var options = prefs with { Pet = pet };
            int id = Inspect(art.Render(options, new Pose(Heading: .3f), .64f));
            if (!fingerprints.Add(id)) throw new Exception($"Identical residents: {pet}");
            foreach (var a in Enum.GetValues<Act>())
            {
                var pose = Choreography.Preview(a, .43f * Choreography.Duration(a), -.75f);
                Inspect(art.Render(options, pose, .64f));
            }
            int replay = Inspect(art.Render(options, new Pose(Heading: .3f), .64f));
            if (replay != id) throw new Exception($"Stale pixels after rendering {pet}");
        }

        fingerprints.Clear();
        foreach (var coat in Enum.GetValues<Coat>())
        {
            int id = Inspect(art.Render(prefs with { Coat = coat }, new Pose(), 1.55f));
            if (!fingerprints.Add(id)) throw new Exception($"Identical coats: {coat}");
        }
        var noOutline = prefs with { Outline = false };
        if (Inspect(art.Render(noOutline, new Pose(), 1)) == Inspect(art.Render(prefs, new Pose(), 1)))
            throw new Exception("Outline setting had no effect");
    }

    static int Inspect(Bitmap bitmap)
    {
        int w = bitmap.Width;
        int[] pixels = new int[w * w];
        var data = bitmap.LockBits(new(0, 0, w, w), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        try { Marshal.Copy(data.Scan0, pixels, 0, pixels.Length); }
        finally { bitmap.UnlockBits(data); }

        int solid = 0, soft = 0;
        var hash = new HashCode();
        for (int i = 0; i < pixels.Length; i++)
        {
            int c = pixels[i];
            if (c == 0) continue;
            if (i < w || i >= pixels.Length - w || i % w == 0 || i % w == w - 1)
                throw new Exception("Clipped frame");
            int a = c >>> 24;
            if ((c & 255) > a || ((c >> 8) & 255) > a || ((c >> 16) & 255) > a)
                throw new Exception("Invalid premultiplied pixel");
            if (a == 255) solid++;
            else soft++;
            hash.Add(c);
        }
        if (solid < w * w * .025f || soft < 15) throw new Exception("Missing body or soft shadow");
        return hash.ToHashCode();
    }

    static void ContactChecks()
    {
        using var art = new PetRenderer();
        var area = new Rectangle(-1920, -110, 1920, 1040);
        foreach (var a in new[] { Act.Drag, Act.Left, Act.Right, Act.Both })
            foreach (float heading in new[] { -MathF.PI, .37f, 1.4f })
            {
                var pose = Choreography.Preview(a, .4f * Choreography.Duration(a), heading);
                art.Render(new(), pose, 1);
                var contact = art.Contact;
                foreach (float scale in new[] { .48f, .96f, 1.5f, 2.4f })
                    foreach (Vector2 point in new Vector2[] { new(-1919, -100), new(-960, 600), new(-1, 929) })
                    {
                        Vector2 origin = point - new Vector2(85, 50);
                        var position = CompanionView.Place(new(origin, pose, 1), point, area, scale, contact, art.Bounds);
                        var projected = new Vector2(position.X + scale * contact.X, position.Y + scale * contact.Y);
                        if (Vector2.Distance(point, projected) > .72f)
                            throw new Exception($"Missed pointer at {point}");
                        var free = CompanionView.Place(new(origin, pose, 0), point, area, scale, contact, art.Bounds);
                        var b = art.Bounds;
                        if (free.X + b.Left * scale < area.Left || free.X + b.Right * scale > area.Right ||
                            free.Y + b.Top * scale < area.Top || free.Y + b.Bottom * scale > area.Bottom)
                            throw new Exception($"Outside work area at {point}");
                    }
            }
    }
}
