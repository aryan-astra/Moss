using System.Diagnostics;
using System.Drawing.Drawing2D;
using Moss.Core;
using static Moss.Windows.StudioArt;

namespace Moss.Windows;

internal sealed class PetScene : Control
{
    private const int SceneWidth = 324, SceneHeight = 363;
    private const float InitialHeading = .5f;
    private const float Resolution = 1.6f;
    private PetRenderer front = new(), back = new();
    private Task<Bitmap>? pending;
    private Bitmap? frame;
    private float lift, nextLift;
    private bool stale;
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private double elapsed;
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 33 };
    private Bitmap? backdrop;
    private Preferences options = new();
    private float heading = InitialHeading;
    private int dragX;
    private Act action;
    private bool headphones;

    public PetScene()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        Cursor = Cursors.SizeWE;
        AccessibleRole = AccessibleRole.Graphic;
        AccessibleDescription = "Drag or use left and right arrows to rotate. Home faces forward.";
        timer.Tick += (_, _) => NextFrame();
    }

    public Preferences Options
    {
        set
        {
            if (options.Pet != value.Pet)
            {
                heading = InitialHeading;
                ForgetBackdrop();
            }
            if (options.Tempo != value.Tempo)
            {
                // Accumulate at the old rate so scrubbing the tempo slider never jumps the pose.
                elapsed += clock.Elapsed.TotalSeconds * options.Tempo / 100;
                clock.Restart();
            }
            bool redraw = options.Pet != value.Pet || options.Coat != value.Coat ||
                options.ReducedMotion != value.ReducedMotion || options.Outline != value.Outline ||
                options.Effects != value.Effects;
            options = value;
            if (redraw) RefreshScene();
            else Invalidate();
        }
    }

    public Act Action
    {
        get => action;
        set
        {
            action = value;
            elapsed = 0;
            clock.Restart();
            RefreshScene();
        }
    }

    public bool Headphones
    {
        get => headphones;
        set
        {
            headphones = value;
            RefreshScene();
        }
    }

    private void RefreshScene()
    {
        AccessibleName = $"{Roster.Name(options.Pet)}, {Roster.Kind(options.Pet)}, " +
            $"{Roster.Trait(options.Pet)}, {action} preview";
        timer.Enabled = Visible && !options.ReducedMotion;
        frame = null;
        stale = true;
        Invalidate();
    }

    private Pose CurrentPose()
    {
        float time = options.ReducedMotion ? Choreography.Duration(action) * .38f
            : (float)(elapsed + clock.Elapsed.TotalSeconds * options.Tempo / 100);
        var pose = Choreography.Preview(action, time, heading);
        if (!headphones) return pose;
        float beat = options.ReducedMotion ? 0 : MathF.Pow(.5f + .5f * MathF.Cos(time * MathF.Tau * 1.8f), 4);
        return pose with { Listening = true, Beat = beat };
    }

    // Only one frame may be in flight. Each renderer owns its bitmap, so
    // the UI can keep painting the front frame without copying or locking it.
    private void NextFrame()
    {
        if (FindForm()?.WindowState == FormWindowState.Minimized) return;
        if (pending != null)
        {
            if (!pending.IsCompleted) return;
            var next = pending.GetAwaiter().GetResult();
            pending = null;
            if (!stale)
            {
                (front, back) = (back, front);
                frame = next;
                lift = nextLift;
                Invalidate();
            }
        }

        var snapshot = options;
        var pose = CurrentPose();
        nextLift = pose.Lift;
        stale = false;
        pending = Task.Run(() => back.Render(snapshot, pose, Resolution));
    }

    // Keep a constant camera distance throughout the action. Reserve space for
    // Clover's ears, the tallest particle effects and the speech bubble.
    private float Magnification()
    {
        float height = options.Pet switch
        {
            Species.Rabbit => 126,
            Species.Cat or Species.Bean or Species.Fox or Species.BlackCat or Species.Aviator or Species.Mouse => 116,
            _ => 102
        };
        if (action == Act.Jump) height = 155;
        if (action == Act.Pounce) height = 145;
        if (action == Act.Bound && options.Pet == Species.Bean) height = 128;
        if (headphones && action is Act.Roll or Act.Tumble) height = Math.Max(height, 118);
        if (options.Effects)
        {
            height = action switch
            {
                Act.Speak or Act.Purr or Act.Busy or Act.Wake or Act.Tumble or Act.Pat or Act.Dizzy => 145,
                Act.Dance or Act.Sleep or Act.Shake => 130,
                _ => height
            };
        }
        return (165f / height) * (.84f + .16f * (options.Size - 36) / 124);
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        RefreshScene();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        Focus();
        Capture = true;
        dragX = e.X;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!Capture || e.Button != MouseButtons.Left) return;
        heading += (e.X - dragX) * MathF.Tau / Width;
        dragX = e.X;
        if (options.ReducedMotion) RefreshScene();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Left: heading -= MathF.PI / 12; break;
            case Keys.Right: heading += MathF.PI / 12; break;
            case Keys.Home: heading = 0; break;
            default: return base.ProcessCmdKey(ref msg, keyData);
        }
        RefreshScene();
        return true;
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        if (backdrop?.Size != ClientSize)
        {
            ForgetBackdrop();
            backdrop = new Bitmap(Width, Height);
            using var art = Graphics.FromImage(backdrop);
            Prepare(art, ClientSize, SceneWidth, SceneHeight);
            Meadow.Draw(art);
            Label(art, Roster.Name(options.Pet), new(0, 11, SceneWidth, 52), Pine, 36, Face.Title, StringAlignment.Center);
            string description = $"{Roster.Kind(options.Pet)}  ·  {Roster.Trait(options.Pet)}";
            Label(art, description, new(0, 59, SceneWidth, 22), Ink, 14.5f, Face.Strong, StringAlignment.Center);
        }
        g.DrawImageUnscaled(backdrop, 0, 0);
        float scale = Width / (float)SceneWidth;
        if (frame == null)
        {
            var pose = CurrentPose();
            frame = front.Render(options, pose, Resolution);
            lift = pose.Lift;
        }
        int size = (int)MathF.Round(220 * scale * Magnification());
        float rise = options.ReducedMotion ? 0 : 28 * lift;
        int ground = (int)MathF.Round((250 - rise) * scale - size * (145f / 220f));
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        g.DrawImage(frame, (Width - size) / 2, ground, size, size);

        Prepare(g, ClientSize, SceneWidth, SceneHeight);
        bool keyboard = Focused && ShowFocusCues;
        if (keyboard) Round(g, new(63, 316, 198, 30), 10, Color.Transparent, Lime);
        using var arrow = new Pen(Mint, 1.6f) { StartCap = LineCap.ArrowAnchor, EndCap = LineCap.ArrowAnchor };
        g.DrawLine(arrow, 97, 331, 117, 331);
        Label(g, keyboard ? "Arrows to rotate" : "Drag to rotate", new(124, 318, 132, 26), Paper, 13.5f, Face.Strong);
    }

    private void ForgetBackdrop()
    {
        backdrop?.Dispose();
        backdrop = null;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            pending?.GetAwaiter().GetResult();
            front.Dispose();
            back.Dispose();
            ForgetBackdrop();
        }
        base.Dispose(disposing);
    }
}
