using System.ComponentModel;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Numerics;
using Moss.Core;
using static Moss.Windows.StudioArt;

namespace Moss.Windows;

internal sealed class PetScene : Control
{
    private const int SceneWidth = 324, SceneHeight = 363;
    internal const float InitialHeading = .64f;
    private PetRenderer front = new(), back = new();
    private Task<Bitmap>? pending;
    private Bitmap? frame;
    private RectangleF restBounds;
    private Pose displayed, queued;
    private bool stale;
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private double elapsed;
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 15 };
    private Bitmap? backdrop;
    private Preferences options = new();
    private float heading = InitialHeading;
    private Act action;
    private Act? paw;
    private double pawStart;
    private Vector2 torso, pawAim;
    private float aimScale;
    private MouseButtons meadowButton;
    private Point dragOrigin;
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
            "Click the meadow with the left, right or middle button for one or both paws. Space lifts a paw. " +
            "Drag the meadow or use left and right arrows to rotate. Home faces forward.";
        timer.Tick += (_, _) => NextFrame();
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Preferences Options
    {
        set
        {
            bool petChanged = !Roster.Current(options).Matches(value);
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
            bool newLook = petChanged || options.Sculpted != value.Sculpted || options.Anime != value.Anime ||
                options.EyeSize != value.EyeSize || options.EarSize != value.EarSize;
            if (newLook) restBounds = RectangleF.Empty;
            bool redraw = newLook || options.Coat != value.Coat ||
                options.CoatColor != value.CoatColor || options.EyeColor != value.EyeColor ||
                options.EarColor != value.EarColor ||
                options.ReducedMotion != value.ReducedMotion || options.Outline != value.Outline ||
                options.Effects != value.Effects;
            options = value;
            if (redraw) RefreshScene();
            else Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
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

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Headphones
    {
        get => headphones;
        set
        {
            headphones = value;
            restBounds = RectangleF.Empty;
            RefreshScene();
        }
    }

    private void RefreshScene()
    {
        var pet = Roster.Current(options);
        string look = options.Sculpted && !options.Guest ? "Sculpted 3D" : "Live 2D";
        AccessibleName = $"{pet.Name}, {pet.Kind}, {pet.Trait}, {look}, " +
            $"{(options.Anime ? "Anime" : "Original")} style, {action} preview";
        timer.Enabled = Visible && (!options.ReducedMotion || affection.Active || paw.HasValue);
        frame = null;
        stale = true;
        Invalidate();
    }

    private double PreviewTime => elapsed + clock.Elapsed.TotalSeconds * options.Tempo / 100;

    private Pose CurrentPose()
    {
        var preview = paw ?? action;
        float time = options.ReducedMotion ? Choreography.Duration(preview) * .38f
            : (float)(PreviewTime - (paw.HasValue ? pawStart : 0));
        var pose = reaction is Pose live
            ? live with { Heading = heading, Progress = options.ReducedMotion ? .38f : live.Progress }
            : Choreography.Preview(preview, time, heading);
        if (paw.HasValue) pose = pose with { AimX = pawAim.X, AimY = pawAim.Y };
        if (!headphones) return pose;
        float beat = options.ReducedMotion ? 0 : MathF.Pow(.5f + .5f * MathF.Cos(time * MathF.Tau * 1.8f), 4);
        return pose with { Listening = true, Beat = beat };
    }

    // Draw touch effects separately so the camera can stay fixed while the
    // stars and hearts clear the name above the meadow.
    private static bool TouchEffects(Preferences settings, Pose pose) =>
        settings.Effects && pose.Action is Act.Pat or Act.Dizzy;

    private static Bitmap Render(PetRenderer renderer, Preferences settings, Pose pose, float resolution) =>
        renderer.Render(TouchEffects(settings, pose) ? settings with { Effects = false } : settings, pose, resolution);

    // Only one frame may be in flight. Each renderer owns its bitmap, so
    // the UI can keep painting the front frame without copying or locking it.
    private void NextFrame()
    {
        if (FindForm()?.WindowState == FormWindowState.Minimized) return;
        if (paw is Act strike && PreviewTime - pawStart >= Choreography.Duration(strike))
        {
            paw = null;
            RefreshScene();
        }
        if (affection.Active) UpdateTouch();
        if (options.ReducedMotion || frame == null) return;
        if (pending != null)
        {
            if (!pending.IsCompleted) return;
            var next = pending.GetAwaiter().GetResult();
            pending = null;
            if (!stale)
            {
                (front, back) = (back, front);
                frame = next;
                displayed = queued;
                Invalidate();
            }
        }

        var snapshot = options;
        var pose = CurrentPose();
        float resolution = Resolution;
        queued = pose;
        stale = false;
        pending = Task.Run(() => Render(back, snapshot, pose, resolution));
    }

    private float Resolution => options.Sculpted && !options.Guest
        ? 1.6f : Math.Clamp(2.1f * Width / SceneWidth, 1.8f, 3f);

    // Keep a constant camera distance throughout the action. Reserve space for
    // Clover's ears, the tallest particle effects and the speech bubble.
    private float Magnification()
    {
        if (front.LiveFrame && !restBounds.IsEmpty)
        {
            // Fit the resting silhouette once. A swaying tail or reaching paw
            // should never shift the ground or make the camera zoom in and out.
            float extra = action switch
            {
                Act.Jump => Choreography.JumpHeight + 6,
                Act.Speak when options.Effects => 42,
                Act.Busy or Act.Purr or Act.Wake or Act.Sleep when options.Effects => 25,
                Act.Roll or Act.Tumble or Act.Pounce or Act.Dance or Act.Wave => 14,
                _ => 0
            };
            float reach = Math.Max(110 - restBounds.Left, restBounds.Right - 110);
            float fit = Math.Min(124 / reach, 172 / (restBounds.Height + extra));
            return Math.Min(2f, fit) * (.92f + .08f * (options.Size - 36) / 124);
        }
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
        paw = null;
        meadowButton = MouseButtons.None;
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
        if (meadowButton == MouseButtons.None && !pressing && !affection.Touching && !paw.HasValue) ResetTouch();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        CancelHover();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button is not (MouseButtons.Left or MouseButtons.Right or MouseButtons.Middle) ||
            pressing || meadowButton != MouseButtons.None) return;
        Focus();
        Capture = true;
        bool wasTouching = reaction.HasValue || paw.HasValue;
        ResetTouch();
        hand = new(e.X, e.Y);
        pressing = e.Button == MouseButtons.Left && Affection.Contains(FaceBounds, hand);
        if (pressing) UpdateTouch(true);
        else
        {
            meadowButton = e.Button;
            dragOrigin = e.Location;
            if (wasTouching) RefreshScene();
        }
    }

    private bool Dragged(Point point) =>
        Math.Max(Math.Abs(point.X - dragOrigin.X), Math.Abs(point.Y - dragOrigin.Y)) > 4f * Width / SceneWidth;

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (meadowButton != MouseButtons.None)
        {
            if (!rotating && !Dragged(e.Location)) return;
            rotating = true;
            if (meadowButton != MouseButtons.Left) return;
            heading = MathF.IEEERemainder(heading + (e.X - dragOrigin.X) * MathF.Tau / Width, MathF.Tau);
            dragOrigin = e.Location;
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
        if (paw.HasValue) return;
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
        if (e.Button == meadowButton && meadowButton != MouseButtons.None)
        {
            // Wait for release so a rotation never also plays a click.
            meadowButton = MouseButtons.None;
            if (!rotating && !Dragged(e.Location) && ClientRectangle.Contains(e.Location))
                Paw(e.Button switch { MouseButtons.Left => Act.Left, MouseButtons.Right => Act.Right, _ => Act.Both },
                    e.Location);
            rotating = false;
            return;
        }
        if (e.Button != MouseButtons.Left) return;
        pressing = false;
        if (affection.Active) UpdateTouch();
    }

    private void Paw(Act strike, Point? target = null)
    {
        ResetTouch();
        paw = strike;
        pawAim = target is Point p && aimScale > 0 ? (new Vector2(p.X, p.Y) - torso) / aimScale : default;
        pawStart = PreviewTime - .04;
        RefreshScene();
        Gesture?.Invoke(strike);
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture)
        {
            pressing = rotating = false;
            meadowButton = MouseButtons.None;
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Space: Paw(Act.Left); return true;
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

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        // Repaint at the new monitor's pixel density even with reduced motion.
        frame = null;
        stale = true;
    }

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
            float titleSize = pet.Name.Length > 12 ? 27 : pet.Name.Length > 10 ? 32 : 36;
            Label(art, pet.Name, new(0, 4, SceneWidth, 52), Pine, titleSize, Face.Title, StringAlignment.Center);
            string description = $"{pet.Kind}  ·  {pet.Trait}";
            Label(art, description, new(0, 52, SceneWidth, 22), Ink, 14.5f, Face.Strong, StringAlignment.Center);
        }
        g.DrawImageUnscaled(backdrop, 0, 0);
        float scale = Width / (float)SceneWidth;
        if (frame == null)
        {
            if (restBounds.IsEmpty && (!options.Sculpted || options.Guest))
            {
                var rest = Choreography.Preview(Act.Idle, .38f, InitialHeading) with { Listening = headphones };
                front.Render(options, rest, Resolution);
                restBounds = front.Bounds;
            }
            displayed = CurrentPose();
            frame = Render(front, options, displayed, Resolution);
        }
        int size = (int)MathF.Round(220 * scale * Magnification());
        // Apply the same world-space height as the desktop. Its shadow is
        // painted into the frame, so the lift has to scale with the drawing.
        float rise = displayed.Action == Act.Jump ? Choreography.JumpHeight * size / 220f : 28 * scale;
        if (options.ReducedMotion) rise = 0;
        int ground = (int)MathF.Round((front.LiveFrame ? 268 : 262) * scale - rise * displayed.Lift - size * (145f / 220f));
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        int left = (Width - size) / 2;
        g.DrawImage(frame, left, ground, size, size);
        var face = front.HeadBounds;
        float zoom = size / 220f;
        // Match the follower's torso 40 units above the ground. Aim in
        // artwork coordinates using the projection that received the click.
        torso = new(left + 110 * zoom, ground + 105 * zoom);
        aimScale = 2.36f * zoom;
        FaceBounds = new RectangleF(left + face.X * zoom, ground + face.Y * zoom,
            face.Width * zoom, face.Height * zoom);

        if (TouchEffects(options, displayed))
        {
            var state = g.Save();
            g.TranslateTransform(left, ground);
            g.ScaleTransform(zoom, zoom);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float top = (76 * scale - ground) / zoom;
            var head = front.Head;
            var bounds = front.Bounds;
            head.Y = Math.Max(head.Y, top + 71);
            bounds.Y = Math.Max(bounds.Y, top + 37);
            Accents.Draw(g, options, displayed, head, front.Contact, bounds);
            g.Restore(state);
        }

        Prepare(g, ClientSize, SceneWidth, SceneHeight);
        bool keyboard = Focused && ShowFocusCues;
        if (keyboard) Round(g, new(36, 316, 252, 30), 10, Color.Transparent, Lime);
        Label(g, keyboard ? "Space to paw  ·  Arrows to rotate" : "Click to paw  ·  Drag to rotate",
            new(0, 318, SceneWidth, 26), Paper, 14, Face.Strong, StringAlignment.Center);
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
