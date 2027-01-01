using System.Drawing;
using System.Numerics;
using Moss.Core;

namespace Moss.Linux;

internal sealed partial class StudioWindow
{
    private const float InitialHeading = .48f;
    private readonly Meadow backdrop = new();
    private readonly Affection affection = new();
    private readonly MeadowPaws paws = new();
    private RectangleF head;
    private Pose? reaction;
    private Act action;
    private double? lastTick;
    private double elapsed, lastRedraw;
    private float heading = InitialHeading, scale;
    private Vector2 pointer, torso, pressPoint;
    private uint button;
    private bool rotating, pressing;

    private static string ActionName(Act act) => act switch
    {
        Act.Left => "Left paw",
        Act.Right => "Right paw",
        Act.Both => "Both paws",
        Act.Wake => "Wake up",
        Act.Lie => "Lie down",
        _ => act.ToString()
    };

    private void Preview(Act act)
    {
        if (!Enum.IsDefined(act)) return;
        ResetTouch();
        action = act;
        elapsed = 0;
        Sync(() => N.gtk_combo_box_set_active(tricks, (int)act));
        RefreshPreview();
        play(act);
    }

    private void RefreshPreview()
    {
        string label = $"{Roster.Current(preferences).Name} · {ActionName(action)} preview";
        N.atk_object_set_name(N.gtk_widget_get_accessible(meadow), label);
        N.gtk_widget_queue_draw(meadow);
    }

    // Keep the gesture simulation and animation clock running at their usual
    // speed. Only skip expensive JavaScriptCore/Cairo draws for resting poses.
    internal static bool RedrawDue(Act action, bool interacting, bool reducedMotion, double age) =>
        !reducedMotion && (interacting || age >= (action switch
        {
            Act.Idle => .031,
            Act.Sleep => .095,
            _ => 0
        }));

    internal bool Tick(double seconds)
    {
        CheckContact();
        if (!Visible) { lastTick = null; return false; }
        bool narrow = !mini && N.gtk_widget_get_allocated_width(Handle) < StackBelow;
        if (narrow != stacked)
        {
            stacked = narrow;
            N.gtk_orientable_set_orientation(layout, narrow ? 1 : 0);
        }
        float delta = (float)Math.Clamp(seconds - (lastTick ?? seconds), 0, .25);
        lastTick = seconds;
        elapsed += delta * preferences.Tempo * .01;
        if (paws.Action.HasValue || button != 0 && !pressing && !rotating && scale > 0)
        {
            var before = paws.Action;
            paws.Step(preferences, delta, button, button == 0 ? default : Aim(pointer));
            if (before != paws.Action)
            {
                if (paws.Holding) sound(MeadowPaws.Strike(button));
                N.gtk_widget_queue_draw(meadow);
            }
        }
        if (affection.Active) Touch(delta);
        if (RedrawDue(action, button != 0 || paws.Action.HasValue || reaction != null,
            preferences.ReducedMotion, seconds - lastRedraw))
        {
            lastRedraw = seconds;
            N.gtk_widget_queue_draw(meadow);
        }
        return true;
    }

    private void AttachMeadow()
    {
        N.gtk_widget_set_size_request(meadow, 288, 226);
        N.gtk_widget_set_can_focus(meadow, 1);
        N.gtk_widget_add_events(meadow, (1 << 2) | (1 << 8) | (1 << 9) | (1 << 13));
        N.gtk_widget_set_tooltip_text(meadow, "Click or rub the head to pat. Click the grass or press Space to swat.\n" +
            "Hold still to reach, or drag right away to turn. Arrow keys turn and Home faces forward.");
        Event(meadow, "draw", DrawMeadow);
        Event(meadow, "button-press-event", Press);
        Event(meadow, "button-release-event", Release);
        Event(meadow, "motion-notify-event", Move);
        Event(meadow, "grab-broken-event", _ => { ResetTouch(); N.gtk_widget_queue_draw(meadow); return false; });
        Event(meadow, "leave-notify-event", _ =>
        {
            if (button == 0 && !affection.Touching) affection.Reset();
            return false;
        });
        Event(meadow, "key-press-event", Key);
        Event(meadow, "focus-in-event", _ => { N.gtk_widget_queue_draw(meadow); return false; });
        Event(meadow, "focus-out-event", _ => { ResetTouch(); N.gtk_widget_queue_draw(meadow); return false; });
    }

    private bool DrawMeadow(nint cr)
    {
        int w = N.gtk_widget_get_allocated_width(meadow), h = N.gtk_widget_get_allocated_height(meadow);
        if (w < 1 || h < 1) return true;
        backdrop.Paint(cr, w, h, N.gtk_widget_get_scale_factor(meadow), N.gtk_widget_has_focus(meadow) != 0);

        float time = preferences.ReducedMotion ? Choreography.Duration(action) * .38f : (float)elapsed;
        var pose = reaction ?? paws.Sample(preferences, heading) ?? Choreography.Preview(preferences, action, time, heading);
        if (preferences.ReducedMotion) pose = pose with { Progress = .38f, ReducedMotion = true, Lift = 0 };

        // Fit once per action, never to a moving limb. The floor in the Live
        // canvas is 35 units below its center. Keep the hit zone from this draw
        // since thumbnails and the desktop share our renderer.
        bool flying = action is Act.Run or Act.Bound && Personality.For(preferences).Travel == TravelMode.Fly;
        float room = flying || action is Act.Jump or Act.Speak ? 225 : 195;
        scale = Math.Min(w / 180f, h / room) * (.88f + .12f * (preferences.Size - 36) / 124);
        float rise = pose.Action == Act.Jump ? Choreography.JumpHeight : 28;
        float x = w / 2f, y = h * .755f - (35 + pose.Lift * rise) * scale;
        renderer.Draw(cr, preferences, pose, x, y, scale);
        var face = renderer.HeadBounds;
        head = new(x + (face.X - 110) * scale, y + (face.Y - 110) * scale, face.Width * scale, face.Height * scale);
        torso = new(x, y - 5 * scale);
        return true;
    }

    private void ResetTouch()
    {
        affection.Reset();
        reaction = null;
        paws.Reset();
        button = 0;
        pressing = rotating = false;
    }

    private void Touch(float dt, bool down = false)
    {
        var sample = new PointerSample(pointer, pressing ? Buttons.Left : Buttons.None, down ? Buttons.Left : Buttons.None);
        var rest = new FollowerFrame(default, new Pose(Heading: heading), 0);
        var previous = reaction?.Action;
        reaction = affection.TryStep(sample, head, rest, preferences, scale, dt, out var frame) && affection.Touching
            ? frame.Pose with { Heading = heading } : null;
        if (affection.Started && reaction is Pose gesture) sound(gesture.Action);
        if (previous != reaction?.Action) N.gtk_widget_queue_draw(meadow);
    }

    private static Vector2 Position(nint e)
    {
        N.gdk_event_get_coords(e, out double x, out double y);
        return new((float)x, (float)y);
    }

    private bool Press(nint e)
    {
        if (button != 0 || N.gdk_event_get_button(e, out uint b) == 0 || b is < 1 or > 3) return false;
        N.gtk_widget_grab_focus(meadow);
        ResetTouch();
        pressPoint = pointer = Position(e);
        button = b;
        pressing = b == 1 && Affection.Contains(head, pointer);
        if (pressing) Touch(0, down: true);
        N.gtk_widget_queue_draw(meadow);
        return true;
    }

    private bool Move(nint e)
    {
        var point = Position(e);
        if (button == 0 || pressing)
        {
            pointer = point;
            if (!paws.Action.HasValue) Touch(0);
        }
        else
        {
            // Once the paws have caught the pointer its drag steers the reach.
            if (!paws.Holding && (rotating || Vector2.Distance(point, pressPoint) > 4))
            {
                rotating = true;
                if (button == 1)
                    Turn(heading + (point.X - pointer.X) * MathF.Tau / N.gtk_widget_get_allocated_width(meadow));
            }
            pointer = point;
        }
        return true;
    }

    private bool Release(nint e)
    {
        if (N.gdk_event_get_button(e, out uint b) == 0 || b != button) return false;
        button = 0;
        var point = Position(e);
        if (pressing)
        {
            pressing = false;
            Touch(0);
        }
        else if (paws.Holding) paws.Release();
        else if (!rotating && Vector2.Distance(point, pressPoint) <= 4 && scale > 0)
        {
            Paw(MeadowPaws.Strike(b), Aim(point));
        }
        rotating = false;
        return true;
    }

    private Vector2 Aim(Vector2 point) => (point - torso) / (2.36f * scale);

    private void Paw(Act strike, Vector2 target)
    {
        ResetTouch();
        paws.Tap(strike, target);
        sound(strike);
        N.gtk_widget_queue_draw(meadow);
    }

    private void Turn(float value)
    {
        heading = MathF.IEEERemainder(value, MathF.Tau);
        N.gtk_widget_queue_draw(meadow);
    }

    private bool Key(nint e)
    {
        if (N.gdk_event_get_keyval(e, out uint key) == 0) return false;
        switch (key)
        {
            case ' ': Paw(Act.Left, default); return true;
            case 0xff51: Turn(heading - MathF.PI / 12); break;
            case 0xff53: Turn(heading + MathF.PI / 12); break;
            case 0xff50: Turn(0); break;
            default: return false;
        }
        ResetTouch();
        return true;
    }
}
