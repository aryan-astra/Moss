using System.Runtime.InteropServices;
using Moss.Core;
using Moss.Windows;

internal static class StudioTouchChecks
{
    private const int Move = 0x200, Down = 0x201, Up = 0x202;

    public static void Run()
    {
        var sounds = new List<Act>();
        int rubs = 0;
        using var studio = new StudioForm(new(), _ => throw new Exception("Preview changed preferences"),
            _ => throw new Exception("Preview sent to desktop"), _ => throw new Exception(), sounds.Add, () => rubs++);
        var scene = studio.Controls.OfType<PetScene>().Single();
        var picker = studio.Controls.OfType<ActionPicker>().Single();
        Check(sounds.Count == 0, "Opening the studio played a sound");
        picker.SelectAction(Act.Wave);
        Check(sounds.SequenceEqual([Act.Wave]), "Missing or duplicate preview sound");
        sounds.Clear();

        // Send directly to a hidden control. Never move or click the desktop pointer.
        void Mouse(int message, int x, int y, bool held = false) =>
            SendMessageW(scene.Handle, message, message == Down || held ? 1 : 0, x | (y << 16));

        foreach (bool sculpted in new[] { false, true })
        foreach (var (size, width) in new[] { (36, 270), (160, 405) })
        foreach (var pet in Roster.Companions)
        {
            studio.Sync(pet.Select(new() { Size = size, Sculpted = sculpted }));
            scene.Size = new Size(width, width * 363 / 324);
            using var bitmap = new Bitmap(scene.Width, scene.Height);
            scene.DrawToBitmap(bitmap, scene.ClientRectangle);
            var head = scene.FaceBounds;
            int x = (int)(head.Left + head.Width / 2), y = (int)(head.Top + head.Height / 2);
            int stroke = (int)(head.Width * .24f);
            Check(stroke > 0 && scene.ClientRectangle.Contains(x, y), $"{pet} head offscreen");
            float before = scene.Heading;
            Mouse(Down, x, y);
            for (int i = 0; i < 7; i++)
                Mouse(Move, x + (i % 2 == 0 ? stroke : -stroke), y, true);
            Mouse(Up, x, y);
            Check(sounds.SequenceEqual([Act.Pat, Act.Dizzy]) && scene.Heading == before &&
                scene.Action == Act.Wave && !scene.Capture, $"{pet} at {width}px missed a gesture");
            sounds.Clear();

            Mouse(Down, 4, 4);
            Mouse(Move, x, y, true);
            Mouse(Up, x, y);
            Check(scene.Heading != before && sounds.Count == 0 && !scene.Capture,
                $"{pet} meadow drag was interpreted as petting");
        }

        scene.Action = Act.Idle;
        // Repaint after the last rotation. FaceBounds belongs to the last
        // painted pose and will move with the selected action and heading.
        using var idle = new Bitmap(scene.Width, scene.Height);
        scene.DrawToBitmap(idle, scene.ClientRectangle);
        // WinForms can derive the held buttons for WM_MOUSEMOVE from the
        // real desktop. Give this button-free stroke explicit event arguments.
        T Handler<T>(string method) where T : Delegate => typeof(PetScene).GetMethod(method,
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.CreateDelegate<T>(scene);
        var hover = Handler<Action<MouseEventArgs>>("OnMouseMove");
        var leave = Handler<Action<EventArgs>>("OnMouseLeave");
        var tick = Handler<Action>("NextFrame");
        var pose = Handler<Func<Pose>>("CurrentPose");
        // Hold above the crown, then drag across it. The same drag without
        // the pause is covered by the camera rotation checks above.
        studio.Sync(new() { Pet = Species.Bean, Tempo = 100 });
        scene.Action = Act.Idle;
        scene.DrawToBitmap(idle, scene.ClientRectangle);
        float angle = scene.Heading;
        Mouse(Down, scene.Width / 2, 24);
        Thread.Sleep(245);
        tick();
        var lead = pose();
        Check(lead.Action == Act.Both && lead.SupportPaw < -.8f && lead.AimY < -15 &&
            sounds.SequenceEqual([Act.Left]), "A high hold did not lift the lead paw");
        Thread.Sleep(490);
        tick();
        var grip = pose();
        Check(grip.Action == Act.Both && grip.SupportPaw == 0 && grip.Progress is >= .45f and <= .55f,
            "A sustained hold restarted instead of staying closed");
        Mouse(Move, scene.Width - 6, 150, true);
        Thread.Sleep(70);
        tick();
        Check(pose().AimX > 3 && scene.Heading == angle, "A held paw rotated the meadow");
        Mouse(Up, scene.Width - 6, 150);
        Check(pose().Action == Act.Both && pose().Progress >= .5f && sounds.Count == 1,
            "Letting go restarted the paw strike");
        Thread.Sleep(255);
        tick();
        Check(pose().Action == Act.Idle && !scene.Capture, "A release left the meadow in a grip");
        sounds.Clear();
        scene.DrawToBitmap(idle, scene.ClientRectangle);
        var face = scene.FaceBounds;
        int cx = (int)(face.Left + face.Width / 2), cy = (int)(face.Top + face.Height / 2);
        foreach (var button in new[] { MouseButtons.None, MouseButtons.Left, MouseButtons.Right })
        {
            scene.Action = Act.Idle;
            hover(new(MouseButtons.None, 0, cx - 12, cy, 0));
            hover(new(MouseButtons.None, 0, cx - 10, cy, 0));
            if (button == MouseButtons.None) leave(EventArgs.Empty);
            Thread.Sleep(80);
            hover(new(button, 0, cx + 10, cy, 0));
            tick();
            Check(sounds.Count == 0, $"Interrupted hover became a pat with {button}");
        }
        rubs = 0;
        scene.Action = Act.Idle;
        hover(new(MouseButtons.None, 0, cx - 12, cy, 0));
        hover(new(MouseButtons.None, 0, cx - 10, cy, 0));
        Thread.Sleep(80); // The recognizer waits for 45 ms of deliberate contact.
        hover(new(MouseButtons.None, 0, cx + 10, cy, 0));
        Check(sounds.SequenceEqual([Act.Pat]), $"Head rub on {face} emitted [{string.Join(", ", sounds)}]");
        Thread.Sleep(380);
        tick();
        Check(rubs == 0, "A stationary hand played a rub");
        hover(new(MouseButtons.None, 0, cx, cy, 0));
        Check(rubs == 1, "Continuing to stroke the head did not play a rub");

        foreach (bool reduced in new[] { false, true })
        {
            studio.Sync(new() { Pet = Species.Duck, ReducedMotion = reduced });
            scene.Action = Act.Idle;
            scene.DrawToBitmap(idle, scene.ClientRectangle);
            var duck = scene.FaceBounds;
            int x = (int)(duck.Left + duck.Width / 2), y = (int)(duck.Top + duck.Height / 2);
            sounds.Clear();
            Mouse(Down, x, y);
            Mouse(Up, x, y);
            hover(new(MouseButtons.None, 0, 4, 4, 0));
            Check(pose().Action == Act.Pat, "A quick tap ended before the first paint");
            picker.SelectAction(Act.Groom);
            tick();
            Check(pose().Action == Act.Groom && sounds.SequenceEqual([Act.Pat, Act.Groom]),
                "Selecting a preview did not replace a live pat cleanly");

            studio.Sync(new() { ReducedMotion = reduced, Tempo = 150 });
            scene.Action = Act.Wave;
            scene.DrawToBitmap(idle, scene.ClientRectangle);
            float before = scene.Heading;
            foreach (var (down, up, expected) in new[]
                { (Down, Up, Act.Left), (0x204, 0x205, Act.Right), (0x207, 0x208, Act.Both) })
            {
                sounds.Clear();
                Mouse(down, 30, 170);
                Mouse(Move, 32, 171, true);
                Mouse(up, 32, 171);
                var strike = pose();
                Check(strike.Action == expected && strike.AimX < 0 && strike.AimY < 0
                    && scene.Action == Act.Wave && scene.Heading == before
                    && !scene.Capture && sounds.SequenceEqual([expected]), $"Meadow click did not preview {expected}");
            }
            // The transient strike must finish even if the preview isn't animating.
            Thread.Sleep(330);
            tick();
            Check(pose().Action == Act.Wave, "Meadow click replaced the selected action");
        }
        sounds.Clear();
        studio.Sync(new() { Sound = false });
        StudioKey.Press(scene, Keys.Space);
        Check(pose().Action == Act.Left && scene.Action == Act.Wave,
            "Space did not preview a paw without changing the selected action");
        picker.SelectAction(Act.Pat);
        Check(pose().Action == Act.Pat && sounds.Count == 0, "Muted studio did not switch silently");
        CheckWorkDemo();
        CheckCadence();
    }

    private static void CheckCadence()
    {
        using var host = new Form { TopLevel = false, Visible = true };
        var scene = new PetScene();
        host.Controls.Add(scene);
        var timer = (FrameClock)typeof(PetScene).GetField("timer",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(scene)!;
        Check(timer.Enabled && timer.ActiveRate == 0 && timer.Interval >= 30, "Idle meadow used the full interaction rate");
        var display = new PointerDisplay();
        display.Update(scene.PointToScreen(new Point(scene.Width / 2, scene.Height / 2)), Environment.TickCount64, false);
        bool Moving() => timer.Enabled && timer.ActiveRate == display.RefreshRate;
        scene.Action = Act.Sleep;
        Check(timer.ActiveRate == 0 && timer.Interval >= 45, "Sleep did not reduce preview work");
        scene.Headphones = true;
        Check(Moving(), "Headphone pulses inherited the sleep cadence");
        scene.Headphones = false;
        scene.Action = Act.Sit;
        Check(timer.ActiveRate == 0 && timer.Interval >= 30, "A resting companion kept the gesture cadence");
        scene.PreviewWork();
        Check(Moving(), "Key taps inherited the sitting cadence");
        scene.Action = Act.Idle;
        SendMessageW(scene.Handle, Down, 1, 2 | (2 << 16));
        Check(Moving(), "Rotation did not wake up the preview");
        SendMessageW(scene.Handle, Move, 1, 42 | (2 << 16));
        SendMessageW(scene.Handle, Up, 0, 42 | (2 << 16));
        Check(timer.ActiveRate == 0 && timer.Interval >= 30, "Rotation left the preview running at full speed");
        StudioKey.Press(scene, Keys.Space);
        Check(Moving(), "Keyboard gesture did not wake up the preview");
        scene.Options = new() { ReducedMotion = true };
        Check(!timer.Enabled, "A stationary reduced-motion scene kept rendering");
    }

    private static void CheckWorkDemo()
    {
        var played = new List<Act>();
        var sounds = new List<Act>();
        using var studio = new StudioForm(new() { WorkAlong = false, ReducedMotion = true },
            _ => throw new Exception("Demo changed preferences"), played.Add, _ => throw new Exception(), sounds.Add)
            { TopLevel = false, Visible = true };
        var scene = studio.Controls.OfType<PetScene>().Single();
        var picker = studio.Controls.OfType<ActionPicker>().Single();
        var send = studio.Controls.OfType<StudioButton>().Single(b => b.Primary);
        var keyboard = studio.Controls.OfType<StudioMore>().Single().Keyboard;
        var commands = keyboard.Owner!.Items.OfType<ToolStripMenuItem>().ToArray();
        Check(commands.Select(item => item.Text).SequenceEqual(["Try keyboard", "Gestures"]) &&
            commands[1].ShortcutKeys == Keys.F1 && commands[1].ShortcutKeyDisplayString == "F1",
            "More options lost the keyboard or gestures command");

        StudioKey.Press(picker, Keys.Up);
        send.PerformClick();
        Check(scene.WorkPreview && scene.Action == Act.Sit && picker.Text == "Work along" &&
            keyboard.Text == "Done typing" && keyboard.AccessibleName == keyboard.Text &&
            string.IsNullOrEmpty(keyboard.ShortcutKeyDisplayString) && scene.AccessibleDescription!.Contains("Escape") &&
            scene.AccessibleDescription.Contains("Reduce motion") &&
            !send.Enabled && send.Text == "Preview only" && played.Count == 0 && sounds.Count == 0,
            "Work demo played a regular action or lost its preview-only state");
        int desk = Pixels();
        StudioKey.Press(picker, Keys.Down);
        Check(!scene.WorkPreview && scene.Action == Act.Idle && send.Enabled && send.Text == "Play on desktop",
            "Could not return to the desktop actions after Work along");
        picker.SelectAction(Act.Sit);
        send.PerformClick();
        Check(played.SequenceEqual([Act.Sit]) && Pixels() != desk, "Work preview replaced the ordinary Sit action");
        picker.SelectAction(Act.Dizzy);
        StudioKey.Press(picker, Keys.Down);
        Check(scene.WorkPreview && Pixels() == desk, "Cycling back to Work along lost the still keyboard");
        int cueCount = sounds.Count;
        keyboard.PerformClick();
        Check(!scene.WorkPreview && scene.Action == Act.Dizzy && keyboard.Text == "Try keyboard" &&
            send.Enabled && scene.AccessibleDescription!.Contains("Space"), "Done typing lost the previous action");
        studio.Sync(new() { WorkAlong = false });
        keyboard.PerformClick();
        Check(scene.WorkPreview && !send.Enabled && picker.Text == "Work along" &&
            scene.AccessibleDescription!.Contains("focused preview") && !scene.AccessibleDescription.Contains("Drag"),
            "The keyboard shortcut missed the interactive preview or announced the wrong gestures");
        StudioKey.Press(studio, Keys.Escape);
        Check(!scene.WorkPreview && scene.Action == Act.Dizzy && picker.Text == "Dizzy" &&
            keyboard.Text == "Try keyboard" && keyboard.AccessibleName == keyboard.Text &&
            string.IsNullOrEmpty(keyboard.ShortcutKeyDisplayString) && send.Enabled && studio.Visible &&
            sounds.Count == cueCount && played.SequenceEqual([Act.Sit]),
            "Escape did not return silently to the previous action");

        var frames = Enumerable.Range(0, 721).Select(i => PetScene.WorkDemo(i / 100d, false)).ToArray();
        Check(frames.First() == default && frames.Last() == default &&
            frames.Any(f => f.Open == 1 && f.LeftTap > .95f) && frames.Any(f => f.RightTap > .95f) &&
            frames.Any(f => f.Mouse == 1 && f.Click > .95f) && frames.Any(f => f.Slide < -.9f) &&
            frames.Any(f => f.Slide > .9f), "Work demo missed a tap, mouse sweep, click or fold");
        Check(Enumerable.Range(0, 73).All(i => PetScene.WorkDemo(i / 10d, true) == new WorkFrame(1)),
            "Reduced motion did not keep the demo still");

        int Pixels()
        {
            using var image = new Bitmap(scene.Width, scene.Height);
            scene.DrawToBitmap(image, scene.ClientRectangle);
            var hash = new HashCode();
            for (int y = scene.Height * 2 / 3; y < scene.Height * 5 / 6; y += 3)
            for (int x = scene.Width / 4; x < scene.Width * 3 / 4; x += 3)
                hash.Add(image.GetPixel(x, y).ToArgb());
            return hash.ToHashCode();
        }
    }

    private static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }

    [DllImport("user32.dll")]
    private static extern nint SendMessageW(nint hwnd, int message, nint wParam, nint lParam);
}
