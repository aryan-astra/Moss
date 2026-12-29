using System.ComponentModel;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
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
    private readonly FrameClock timer = new();
    private readonly PointerDisplay display = new();
    private Form? host;
    private bool minimized;
    private Bitmap? backdrop, sky;
    private Color background = PreviewBackground.Choices[0].Tint;
    internal void SetBackground(Color tint)
    {
        if (background == tint) return;
        background = tint;
        ForgetBackdrop();
        Invalidate();
    }

    private long headerTime;
    private float titleCover, captionCover;
    private int backdropMinute;
    private readonly int stillMinute = (int)DateTime.Now.TimeOfDay.TotalMinutes;
    private readonly long breezeStart = Stopwatch.GetTimestamp();
    private Preferences options = new();
    private float heading = InitialHeading;
    private Act action;
    private Act? paw;
    private double pawStart, aimedAt;
    private Vector2 torso, pawAim;
    private float aimScale, releaseSupport;
    private MouseButtons meadowButton;
    private bool Holding => meadowButton != MouseButtons.None && paw.HasValue;
    private Point dragOrigin;
    private bool headphones;
    private readonly Affection affection = new();
    private readonly Stopwatch touchClock = Stopwatch.StartNew();
    private double sampledAt, nextRub;
    private Pose? reaction;
    private Vector2 hand;
    private bool rotating, pressing, overHead;
    private readonly WorkTaps taps = new();
    private double mouseAt = double.NegativeInfinity;

    internal event Action<Act>? Gesture;
    internal event Action? Rub;
    internal RectangleF FaceBounds { get; private set; }
    internal float Heading => heading;
    internal bool WorkPreview { get; private set; }

    public PetScene()
    {
        // The cached backdrop covers the whole control, including the corners.
        SetStyle(ControlStyles.Opaque, true);
        DoubleBuffered = true;
        ResizeRedraw = true;
        Cursor = Cursors.SizeWE;
        AccessibleRole = AccessibleRole.Graphic;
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
                options.EyeSize != value.EyeSize || options.EarSize != value.EarSize ||
                options.Outfit != value.Outfit || options.Mittens != value.Mittens;
            if (newLook) restBounds = RectangleF.Empty;
            bool redraw = newLook || options.Coat != value.Coat || options.Thread != value.Thread ||
                options.CoatColor != value.CoatColor || options.EyeColor != value.EyeColor ||
                options.EarColor != value.EarColor || options.Softness != value.Softness ||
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
        set => StartPreview(value, false);
    }

    internal void PreviewWork() => StartPreview(Act.Sit, true);

    private void StartPreview(Act next, bool work)
    {
        ResetTouch();
        WorkPreview = work;
        Cursor = work ? Cursors.Hand : Cursors.SizeWE;
        action = next;
        elapsed = 0;
        clock.Restart();
        RefreshScene();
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
        string look = options.Sculpted ? "Sculpted 3D" : "Live 2D";
        AccessibleName = $"{pet.Name}, {pet.Kind}, {pet.Trait}, {look}, " +
            $"{(options.Anime ? "Anime" : "Original")} style, {(WorkPreview ? "Work along" : action.ToString())} preview";
        AccessibleDescription = WorkPreview
            ? (options.ReducedMotion
                ? "Reduce motion keeps the keyboard still. "
                : "Type here to move the paws or click to try the mouse. Only this focused preview responds. ") +
              "Press Escape to return to your action."
            : "Click or rub the head to pat. Click beside the pet for the left paw, right-click for the right paw " +
              "or middle-click for both. " + (options.ReducedMotion ? "" :
                  "Wiggle over the head for Dizzy. Hold still beside the pet, then move to guide the paws. ") +
              "Drag to turn. Use Space for a paw, Left or Right to turn and Home to face forward.";
        UpdateTimer();
        frame = null;
        stale = true;
        Invalidate();
    }

    private double PreviewTime => elapsed + clock.Elapsed.TotalSeconds * options.Tempo / 100;

    // A short phrase, a sweep to the mouse, then a few final keys. Only
    // the Studio playback clock drives the demo, even with Work along off.
    internal static WorkFrame WorkDemo(double seconds, bool reducedMotion)
    {
        if (reducedMotion) return new(1);
        float t = (float)(seconds % 7.2);
        static float Ease(float x)
        {
            x = Math.Clamp(x, 0, 1);
            return x * x * (3 - 2 * x);
        }
        float Tap(float at) => Ease(1 - MathF.Abs(t - at) / .135f);
        float open = Ease(t / .85f) * Ease((6.95f - t) / .8f);
        float left = Tap(1) + Tap(1.43f) + Tap(2.08f) + Tap(2.51f) + Tap(5.15f) + Tap(5.68f);
        float right = Tap(1.21f) + Tap(1.87f) + Tap(2.32f) + Tap(5.42f) + Tap(5.92f);
        float mouse = Ease((t - 2.85f) / .48f) * Ease((4.94f - t) / .48f);
        float slide = mouse * MathF.Sin((t - 3.3f) * 4.6f);
        return new(open, left, right, mouse, Tap(3.65f) + Tap(4.32f), slide,
            left == 0 ? 0 : t < 1.3f ? 8 : t < 2.3f ? 3 : t < 5.3f ? 11 : 7,
            right == 0 ? 0 : t < 1.4f ? 2 : t < 2.1f ? 8 : t < 5.6f ? 13 : 6);
    }

    private WorkFrame PreviewDesk(Pose pose)
    {
        if (!WorkPreview || pose.Action != Act.Sit) return default;
        if (!Focused || options.ReducedMotion) return WorkDemo(pose.Time, options.ReducedMotion);
        double now = touchClock.Elapsed.TotalSeconds;
        float mouse = Math.Clamp(2 - (float)(now - mouseAt) * 5, 0, 1);
        float click = Math.Clamp(1 - (float)(now - mouseAt) * 6, 0, 1);
        return taps.Frame(now, mouse: mouse, click: click);
    }

    private Pose CurrentPose()
    {
        var preview = paw ?? action;
        float time = options.ReducedMotion ? Choreography.Duration(preview) * .38f
            : (float)(PreviewTime - (paw.HasValue ? pawStart : 0));
        var pose = reaction is Pose live
            ? live with { Heading = heading, Progress = options.ReducedMotion ? .38f : live.Progress }
            : Choreography.Preview(options, preview, time, heading);
        if (WorkPreview && pose.Action == Act.Sit) pose = pose with { Seated = 1, Heading = 0 };
        if (paw.HasValue)
        {
            pose = pose with { AimX = pawAim.X, AimY = pawAim.Y, SupportPaw = releaseSupport };
            if (Holding)
                pose = pose with
                {
                    Progress = Math.Min(Choreography.OpenPawsAt, time / Choreography.Duration(Act.Both)),
                    SupportPaw = LeadWeight(time)
                };
        }
        if (!headphones) return pose;
        float beat = options.ReducedMotion ? 0 : MathF.Pow(.5f + .5f * MathF.Cos(time * MathF.Tau * 1.8f), 4);
        return pose with { Listening = true, Beat = beat };
    }

    // Draw touch effects separately so the camera can stay fixed while the
    // stars and hearts clear the name above the preview.
    private static bool TouchEffects(Preferences settings, Pose pose) =>
        settings.Effects && pose.Action is Act.Pat or Act.Dizzy;

    private static Bitmap Render(PetRenderer renderer, Preferences settings, Pose pose, float resolution, WorkFrame work) =>
        renderer.Render(TouchEffects(settings, pose) ? settings with { Effects = false } : settings, pose, resolution,
            workFrame: work);

    // Only one frame may be in flight. Each renderer owns its bitmap, so
    // the UI can keep painting the front frame without copying or locking it.
    private void NextFrame()
    {
        if (minimized) return;
        if (timer.ActiveRate != 0) FollowDisplay();
        if (meadowButton != MouseButtons.None && !rotating) GuidePaws();
        if (!Holding && paw is Act strike && PreviewTime - pawStart >= Choreography.Duration(strike))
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
        var work = PreviewDesk(pose);
        float resolution = Resolution;
        queued = pose;
        stale = false;
        pending = Task.Run(() => Render(back, snapshot, pose, resolution, work));
    }

    private float Resolution
    {
        get
        {
            if (options.Sculpted) return 1.6f;
            // Use the original reference scale for the resting silhouette.
            // Once the camera is fitted, rasterize at display size and avoid
            // filtering every whisker and outline twice on each paint.
            if (!front.LiveFrame || restBounds.IsEmpty)
                return Math.Clamp(2.1f * Width / SceneWidth, 1.8f, 3f);
            return Math.Clamp(Width / (float)SceneWidth * Magnification(), 1.25f, 3f);
        }
    }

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
        return (172f / height) * (.92f + .08f * (options.Size - 36) / 124);
    }

    // WinForms keeps its child controls Visible when the window is minimized.
    // Stop the actual clock ticks and discard the pending pose on restore.
    protected override void OnParentChanged(EventArgs e)
    {
        if (host != null) host.Resize -= HostResized;
        base.OnParentChanged(e);
        if (Disposing || IsDisposed) return;
        host = FindForm();
        if (host != null) host.Resize += HostResized;
        minimized = host?.WindowState == FormWindowState.Minimized;
        UpdateTimer();
    }

    private void HostResized(object? sender, EventArgs e)
    {
        bool next = host?.WindowState == FormWindowState.Minimized;
        if (next == minimized) return;
        minimized = next;
        if (minimized) ResetTouch();
        RefreshScene();
    }

    private void UpdateTimer()
    {
        // The scene is sampled from elapsed time. Giving breathing and
        // sleeping fewer frames never stretches a gesture or delays input.
        if (host == null || minimized || !Visible ||
            options.ReducedMotion && !affection.Active && !paw.HasValue)
        {
            timer.Stop();
            return;
        }
        bool busy = headphones || WorkPreview || paw.HasValue || affection.Active ||
                    pressing || meadowButton != MouseButtons.None;
        if (!busy && action is Act.Sleep or Act.Idle or Act.Lie or Act.Sit)
            timer.Interval = action == Act.Sleep ? 75 : 40;
        else FollowDisplay();
        timer.Start();
    }

    private void FollowDisplay()
    {
        // The Studio may be on a different monitor from the pointer.
        if (IsHandleCreated)
            display.Update(PointToScreen(new Point(Width / 2, Height / 2)), Environment.TickCount64, false);
        timer.SetActive(display.RefreshRate);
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
        taps.Reset();
        mouseAt = double.NegativeInfinity;
        overHead = false;
        affection.Reset();
        reaction = null;
        paw = null;
        releaseSupport = 0;
        meadowButton = MouseButtons.None;
        pressing = rotating = false;
        sampledAt = nextRub = 0;
        touchClock.Restart();
        UpdateTimer();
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
        UpdateTimer();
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
        if (WorkPreview) return;
        if (overHead)
        {
            overHead = false;
            Invalidate();
        }
        CancelHover();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button is not (MouseButtons.Left or MouseButtons.Right or MouseButtons.Middle) ||
            pressing || meadowButton != MouseButtons.None) return;
        Focus();
        if (WorkPreview)
        {
            if (options.ReducedMotion) return;
            ResetTouch();
            mouseAt = touchClock.Elapsed.TotalSeconds;
            return;
        }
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
            UpdateTimer();
            if (wasTouching) RefreshScene();
        }
    }

    private bool Dragged(Point point) =>
        Math.Max(Math.Abs(point.X - dragOrigin.X), Math.Abs(point.Y - dragOrigin.Y)) > 4f * Width / SceneWidth;

    private static Act Strike(MouseButtons button) => button switch
    {
        MouseButtons.Left => Act.Left, MouseButtons.Right => Act.Right, _ => Act.Both
    };

    // A still press gives the paw time to find the spot. A moving press
    // turns the camera instead. Once the catch starts it owns this drag.
    private void GuidePaws()
    {
        double now = touchClock.Elapsed.TotalSeconds;
        if (options.ReducedMotion || aimScale <= 0 || now < Choreography.HoldSeconds) return;
        var target = (hand - torso) / aimScale;
        float span = options is { Pet: Species.Octopus, Guest: false } ? 40 : 23;
        target /= Math.Max(1, target.Length() / span);
        if (!Holding)
        {
            paw = Act.Both;
            pawStart = PreviewTime - .04;
            pawAim = target;
            RefreshScene();
            Gesture?.Invoke(Strike(meadowButton));
        }
        else
        {
            float follow = 1 - MathF.Exp(-22 * (float)(now - aimedAt));
            pawAim = Vector2.Lerp(pawAim, target, follow);
        }
        aimedAt = now;
    }

    private float LeadWeight(float age)
    {
        int lead = meadowButton == MouseButtons.Left ? -1 : meadowButton == MouseButtons.Right ? 1 : 0;
        return lead * Choreography.Ease(1 - (age - .16f) / Choreography.GripSeconds);
    }

    private void ReleaseMeadow()
    {
        if (Holding)
        {
            double now = PreviewTime;
            releaseSupport = LeadWeight((float)(now - pawStart));
            // Finish a short pickup, or open straight from a settled grip.
            pawStart = Math.Max(pawStart, now - Choreography.OpenPawsAt * Choreography.Duration(Act.Both));
        }
        meadowButton = MouseButtons.None;
        rotating = false;
        if (!Disposing && !IsDisposed) UpdateTimer();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (WorkPreview) return;
        if (meadowButton != MouseButtons.None)
        {
            if (!rotating)
            {
                GuidePaws();
                hand = new(e.X, e.Y);
                if (Holding) return;
            }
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
        bool head = Affection.Contains(FaceBounds, point);
        Cursor = head ? Cursors.Hand : Cursors.SizeWE;
        if (head != overHead)
        {
            overHead = head;
            Invalidate();
        }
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
            bool tap = !Holding && !rotating && !Dragged(e.Location) && ClientRectangle.Contains(e.Location);
            ReleaseMeadow();
            if (tap) Paw(Strike(e.Button), e.Location);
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
            pressing = false;
            ReleaseMeadow();
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (WorkPreview)
        {
            if (!Focused || options.ReducedMotion || !WorkKey.TryMap(keyData, msg.LParam, out var key))
                return base.ProcessCmdKey(ref msg, keyData);
            taps.Press(key, touchClock.Elapsed.TotalSeconds);
            mouseAt = double.NegativeInfinity;
            return true;
        }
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

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        if (WorkPreview) RefreshScene();
        else Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        taps.Reset();
        mouseAt = double.NegativeInfinity;
        base.OnLostFocus(e);
        if (WorkPreview && !Disposing && !IsDisposed) RefreshScene();
        else Invalidate();
    }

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
        if (Width == 0 || Height == 0) return;
        // A still preview keeps the light from when Studio opened. Repainting
        // a pet or switching styles must not advance its sky at a minute boundary.
        int minute = HighContrast || !background.IsEmpty ? -1 : options.ReducedMotion ? stillMinute : (int)DateTime.Now.TimeOfDay.TotalMinutes;
        if (backdrop?.Size != ClientSize || backdropMinute != minute)
        {
            ForgetBackdrop();
            backdropMinute = minute;
            backdrop = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
            using var art = Graphics.FromImage(backdrop);
            Prepare(art, ClientSize, SceneWidth, SceneHeight);
            var pet = Roster.Current(options);
            if (HighContrast) art.Clear(Linen);
            else if (background.IsEmpty) Meadow.Draw(art, pet, minute);
            else PreviewBackground.PaintStage(art, background);
            // Keep a small clean strip so a reaching paw can uncover the
            // sky behind the lettering without moving the feet or camera.
            sky = backdrop.Clone(new Rectangle(0, 0, Width, (int)Math.Ceiling(Height * 76d / SceneHeight)),
                PixelFormat.Format32bppPArgb);
            float titleSize = pet.Name.Length > 12 ? 27 : pet.Name.Length > 10 ? 32 : 36;
            Label(art, pet.Name, new(0, 4, SceneWidth, 52), Pine, titleSize, Face.Title, StringAlignment.Center);
            string description = $"{pet.Kind}  ·  {pet.Trait}";
            Label(art, description, new(0, 52, SceneWidth, 22), Ink, 14.5f, Face.Strong, StringAlignment.Center);
        }
        g.DrawImageUnscaled(backdrop, 0, 0);
        if (background.IsEmpty && !HighContrast && !options.ReducedMotion)
        {
            var state = g.Save();
            Prepare(g, ClientSize, SceneWidth, SceneHeight);
            Meadow.Breeze(g, Stopwatch.GetElapsedTime(breezeStart).TotalSeconds);
            g.Restore(state);
        }
        float scale = Width / (float)SceneWidth;
        if (frame == null)
        {
            if (restBounds.IsEmpty && !options.Sculpted)
            {
                var rest = Choreography.Preview(Act.Idle, .38f, InitialHeading) with { Listening = headphones };
                front.Render(options, rest, Resolution);
                restBounds = front.Bounds;
            }
            displayed = CurrentPose();
            frame = Render(front, options, displayed, Resolution, PreviewDesk(displayed));
        }
        int size = (int)MathF.Round(220 * scale * Magnification());
        // Apply the same world-space height as the desktop. Its shadow is
        // painted into the frame, so the lift has to scale with the drawing.
        float rise = displayed.Action == Act.Jump ? Choreography.JumpHeight * size / 220f : 28 * scale;
        if (options.ReducedMotion) rise = 0;
        int ground = (int)MathF.Round((front.LiveFrame ? 268 : 262) * scale - rise * displayed.Lift - size * (145f / 220f));
        float zoom = size / 220f;
        bool reaching = displayed.Action is Act.Left or Act.Right or Act.Both or Act.Drag;
        if (reaching || titleCover > 0 || captionCover > 0)
        {
            float top = ground + (front.Bounds.Top - (options.Outline ? 5 : 1)) * zoom;
            RevealSky(g, reaching ? top * SceneHeight / Height : SceneHeight);
        }
        int left = (Width - size) / 2;
        if (frame.Width == size) g.DrawImageUnscaled(frame, left, ground);
        else
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(frame, left, ground, size, size);
        }
        var face = front.HeadBounds;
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
        if (keyboard) FocusRing(g, new(24, 316, 276, 30), 10, Pine);
        string hint = WorkPreview
            ? options.ReducedMotion ? "Reduce motion keeps the keys still"
                : Focused ? "Type or click here  ·  Esc to finish" : "Click the preview, then try typing"
            : Holding ? "Guide the paws  ·  Release to settle"
            : pressing || overHead || reaction.HasValue
                ? options.ReducedMotion ? "Click or rub the head to pet" : "Rub to pet  ·  Wiggle for Dizzy"
            : keyboard ? "Space to paw  ·  Arrows to turn"
            : options.ReducedMotion ? "Click to paw  ·  Drag to turn" : "Rub to pet  ·  Hold to reach  ·  Drag to turn";
        Label(g, hint,
            new(0, 318, SceneWidth, 26), Pine, 14, Face.Strong, StringAlignment.Center);
    }

    private void RevealSky(Graphics g, float top)
    {
        if (sky == null) return;
        long now = Stopwatch.GetTimestamp();
        float step = options.ReducedMotion ? 1 : (float)Stopwatch.GetElapsedTime(headerTime, now).TotalSeconds / .085f;
        headerTime = now;
        int split = (int)MathF.Round(Height * 51f / SceneHeight);
        Fade(new(0, split, Width, sky.Height - split), 74, 10, ref captionCover);
        Fade(new(0, 0, Width, split), 47, 5, ref titleCover);

        void Fade(Rectangle row, float bottom, float clearance, ref float cover)
        {
            // Once a hand approaches, finish the fade even if it stops.
            // Leave a little hysteresis so breathing won't flash a title.
            bool hide = top < bottom + clearance + (cover > 0 ? 3 : 0);
            cover = top <= bottom ? 1 : Math.Clamp(cover + (hide ? step : -step), 0, 1);
            if (cover == 0 || row.Height <= 0) return;
            if (cover == 1)
            {
                g.DrawImage(sky, row, row, GraphicsUnit.Pixel);
                return;
            }
            using var fade = new ImageAttributes();
            fade.SetColorMatrix(new ColorMatrix { Matrix33 = Choreography.Ease(cover) });
            g.DrawImage(sky, row, row.Left, row.Top, row.Width, row.Height, GraphicsUnit.Pixel, fade);
        }
    }

    private void ForgetBackdrop()
    {
        backdrop?.Dispose();
        sky?.Dispose();
        backdrop = sky = null;
        titleCover = captionCover = 0;
        headerTime = 0;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (host != null) host.Resize -= HostResized;
            timer.Dispose();
            pending?.GetAwaiter().GetResult();
            front.Dispose();
            back.Dispose();
            ForgetBackdrop();
        }
        base.Dispose(disposing);
    }
}
