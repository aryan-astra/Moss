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

        foreach (var (size, width) in new[] { (36, 270), (160, 405) })
        foreach (var pet in Roster.Companions)
        {
            studio.Sync(pet.Select(new() { Size = size }));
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
        var face = scene.FaceBounds;
        int cx = (int)(face.Left + face.Width / 2), cy = (int)(face.Top + face.Height / 2);
        // WinForms can derive the held buttons for WM_MOUSEMOVE from the
        // real desktop. Give this button-free stroke explicit event arguments.
        T Handler<T>(string method) where T : Delegate => typeof(PetScene).GetMethod(method,
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.CreateDelegate<T>(scene);
        var hover = Handler<Action<MouseEventArgs>>("OnMouseMove");
        var leave = Handler<Action<EventArgs>>("OnMouseLeave");
        var tick = Handler<Action>("NextFrame");
        var pose = Handler<Func<Pose>>("CurrentPose");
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
        var space = Message.Create(scene.Handle, 0x100, (nint)Keys.Space, 0);
        Check(scene.PreProcessMessage(ref space) && pose().Action == Act.Left && scene.Action == Act.Wave,
            "Space did not preview a paw without changing the selected action");
        picker.SelectAction(Act.Pat);
        Check(pose().Action == Act.Pat && sounds.Count == 0, "Muted studio did not switch silently");
    }

    private static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }

    [DllImport("user32.dll")]
    private static extern nint SendMessageW(nint hwnd, int message, nint wParam, nint lParam);
}
