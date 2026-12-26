using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Numerics;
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
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 15 };
    private Bitmap? backdrop;
    private Preferences options = new();
    private float heading = InitialHeading;
    private int dragX;
    private Act action;
    private bool headphones;
    private readonly Affection affection = new();
    private readonly Stopwatch touchClock = Stopwatch.StartNew();
    private double sampledAt, nextRub;
    private Pose? reaction;
    private Vector2 hand;
    private bool rotating, pressing;

    internal event Action<Act>? Gesture;
    internal event Action? Rub;
    internal RectangleF FaceBounds { get; private set; }
    internal float Heading => heading;

    public PetScene()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        Cursor = Cursors.SizeWE;
        AccessibleRole = AccessibleRole.Graphic;
        AccessibleDescription = "Click or rub the head to pat. Wiggle quickly for Dizzy. " +
            "Drag the meadow or use left and right arrows to rotate. Home faces forward.";
        timer.Tick += (_, _) => NextFrame();
    }

    public Preferences Options
    {
        set
        {
            bool petChanged = options.Pet != value.Pet || options.Guest != value.Guest;
            if (petChanged)
            {
                heading = InitialHeading;
                ForgetBackdrop();
            }
            if (petChanged || options.ReducedMotion != value.ReducedMotion) ResetTouch();
            if (options.Tempo != value.Tempo)
            {
                // Accumulate at the old rate so scrubbing the tempo slider never jumps the pose.
                elapsed += clock.Elapsed.TotalSeconds * options.Tempo / 100;
                clock.Restart();
            }
            bool redraw = petChanged || options.Sculpted != value.Sculpted ||
                options.Coat != value.Coat || options.Anime != value.Anime ||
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
            ResetTouch();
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
        var pet = Roster.Current(options);
        string look = options.Sculpted && !options.Guest ? "Sculpted 3D" : "Live 2D";
        AccessibleName = $"{pet.Name}, {pet.Kind}, {pet.Trait}, {look}, " +
            $"{(options.Anime ? "Anime" : "Original")} style, {action} preview";
        timer.Enabled = Visible && (!options.ReducedMotion || affection.Active);
        frame = null;
        stale = true;
        Invalidate();
    }

    private Pose CurrentPose()
    {
        float time = options.ReducedMotion ? Choreography.Duration(action) * .38f
            : (float)(elapsed + clock.Elapsed.TotalSeconds * options.Tempo / 100);
        var pose = reaction is Pose live
            ? live with { Heading = heading, Progress = options.ReducedMotion ? .38f : live.Progress }
            : Choreography.Preview(action, time, heading);
        if (!headphones) return pose;
        float beat = options.ReducedMotion ? 0 : MathF.Pow(.5f + .5f * MathF.Cos(time * MathF.Tau * 1.8f), 4);
        return pose with { Listening = true, Beat = beat };
    }

    // Only one frame may be in flight. Each renderer owns its bitmap, so
    // the UI can keep painting the front frame without copying or locking it.
    private void NextFrame()
    {
        if (FindForm()?.WindowState == FormWindowState.Minimized) return;
        if (affection.Active) UpdateTouch();
        if (options.ReducedMotion) return;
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
                Act.Speak or Act.Purr or Act.Busy or Act.Wake or Act.Tumble => 145,
                Act.Dance or Act.Sleep or Act.Shake => 130,
                // Even Idle can sprout hearts or stars when the head is touched.
                _ => Math.Max(height, 120)
            };
        }
        return (165f / height) * (.84f + .16f * (options.Size - 36) / 124);
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        // Detaching from a hidden parent during disposal can raise VisibleChanged.
        if (Disposing || IsDisposed) return;
        if (!Visible) ResetTouch();
        RefreshScene();
    }

    private void ResetTouch()
    {
        affection.Reset();
        reaction = null;
        pressing = rotating = false;
        sampledAt = nextRub = 0;
        touchClock.Restart();
        if (options.ReducedMotion) timer.Stop();
    }

    // Process every mouse movement, even when two reversals fall between
    // animation ticks. Touch overlays the chosen action without moving its camera.
    private void UpdateTouch(bool down = false, bool moved = false)
    {
        double now = touchClock.Elapsed.TotalSeconds;
        float dt = (float)(now - sampledAt);
        sampledAt = now;
        var sample = new PointerSample(hand, pressing ? Buttons.Left : Buttons.None,
            down ? Buttons.Left : Buttons.None);
        var rest = new FollowerFrame(default, new Pose(Heading: heading), 0);
        var previous = reaction?.Action;
        reaction = affection.TryStep(sample, FaceBounds, rest, options, Width / (float)SceneWidth, dt,
            out var next) && affection.Touching ? next.Pose : null;
        timer.Enabled = Visible && (!options.ReducedMotion || affection.Active);
        if (reaction?.Action != previous) RefreshScene();
        if (affection.Started && reaction is Pose pose)
        {
            nextRub = now + .36;
            Gesture?.Invoke(pose.Action);
        }
        else if (moved && affection.Rubbing && now >= nextRub)
        {
            nextRub = now + .36;
            Rub?.Invoke();
        }
    }

    private void CancelHover()
    {
        // A stationary timer sample must not complete a brush that left the scene.
        if (!pressing && !rotating && !affection.Touching) ResetTouch();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        CancelHover();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left)
        {
            CancelHover();
            return;
        }
        Focus();
        Capture = true;
        bool wasTouching = reaction.HasValue;
        ResetTouch();
        hand = new(e.X, e.Y);
        pressing = Affection.Contains(FaceBounds, hand);
        rotating = !pressing;
        dragX = e.X;
        if (pressing) UpdateTouch(true);
        else if (wasTouching) RefreshScene();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (rotating)
        {
            heading += (e.X - dragX) * MathF.Tau / Width;
            dragX = e.X;
            if (options.ReducedMotion) RefreshScene();
            return;
        }
        if (!pressing && e.Button != MouseButtons.None)
        {
            CancelHover();
            return;
        }
        var point = new Vector2(e.X, e.Y);
        Cursor = Affection.Contains(FaceBounds, point) ? Cursors.Hand : Cursors.SizeWE;
        // Let a quick tap finish even if the pointer leaves before the next
        // paint. Still pass strokes that overshoot the cheeks to Affection.
        float margin = Math.Min(FaceBounds.Width, FaceBounds.Height);
        if (affection.Touching && !Affection.Contains(RectangleF.Inflate(FaceBounds, margin, margin), point))
            return;
        bool moved = point != hand;
        hand = point;
        UpdateTouch(moved: moved);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left) return;
        rotating = pressing = false;
        if (affection.Active) UpdateTouch();
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture) pressing = rotating = false;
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
        ResetTouch();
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
            var pet = Roster.Current(options);
            Label(art, pet.Name, new(0, 4, SceneWidth, 52), Pine, 36, Face.Title, StringAlignment.Center);
            string description = $"{pet.Kind}  ·  {pet.Trait}";
            Label(art, description, new(0, 52, SceneWidth, 22), Ink, 14.5f, Face.Strong, StringAlignment.Center);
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
        int ground = (int)MathF.Round((262 - rise) * scale - size * (145f / 220f));
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        int left = (Width - size) / 2;
        g.DrawImage(frame, left, ground, size, size);
        var face = front.HeadBounds;
        float zoom = size / 220f;
        FaceBounds = new RectangleF(left + face.X * zoom, ground + face.Y * zoom,
            face.Width * zoom, face.Height * zoom);

        Prepare(g, ClientSize, SceneWidth, SceneHeight);
        bool keyboard = Focused && ShowFocusCues;
        if (keyboard) Round(g, new(63, 316, 198, 30), 10, Color.Transparent, Lime);
        using var arrow = new Pen(Mint, 1.6f) { StartCap = LineCap.ArrowAnchor, EndCap = LineCap.ArrowAnchor };
        g.DrawLine(arrow, 74, 331, 94, 331);
        Label(g, keyboard ? "Use arrows to rotate" : "Drag meadow to rotate", new(101, 318, 163, 26), Paper, 13.5f, Face.Strong);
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
