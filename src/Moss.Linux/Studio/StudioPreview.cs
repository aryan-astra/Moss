using System.Drawing;
using System.Numerics;
using Moss.Core;

namespace Moss.Linux;

internal sealed partial class StudioWindow
{
    private const float InitialHeading = .48f;
    private readonly Meadow backdrop = new();
    private readonly Affection affection = new();
    private RectangleF head;
    private Pose? reaction;
    private Act action;
    private Act? paw;
    private double? lastTick;
    private double elapsed, pawStart;
    private float heading = InitialHeading, scale;
    private Vector2 pointer, torso, aim;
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

    internal void Tick(double seconds)
    {
        if (!Visible) return;
        bool narrow = !mini && N.gtk_widget_get_allocated_width(Handle) < StackBelow;
        if (narrow != stacked)
        {
            stacked = narrow;
            N.gtk_orientable_set_orientation(layout, narrow ? 1 : 0);
        }
        float delta = (float)Math.Clamp(seconds - (lastTick ?? seconds), 0, .25);
        lastTick = seconds;
        elapsed += delta * preferences.Tempo * .01;
        if (paw is Act strike && elapsed - pawStart >= Choreography.Duration(strike))
        {
            paw = null;
            N.gtk_widget_queue_draw(meadow);
        }
        if (affection.Active) Touch(delta);
        if (!preferences.ReducedMotion) N.gtk_widget_queue_draw(meadow);
    }

    private void AttachMeadow()
    {
        N.gtk_widget_set_size_request(meadow, 288, 226);
        N.gtk_widget_set_can_focus(meadow, 1);
        N.gtk_widget_add_events(meadow, (1 << 2) | (1 << 8) | (1 << 9) | (1 << 13));
        N.gtk_widget_set_tooltip_text(meadow, "Click or rub the head to pat. Click the grass or press Space to swat.\n" +
            "Drag or use the arrow keys to turn. Home faces forward.");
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

        var current = paw ?? action;
        float time = preferences.ReducedMotion ? Choreography.Duration(current) * .38f :
            (float)(elapsed - (paw == null ? 0 : pawStart));
        var pose = reaction ?? Choreography.Preview(current, time, heading);
        if (preferences.ReducedMotion) pose = pose with { Progress = .38f, ReducedMotion = true, Lift = 0 };
        if (paw.HasValue) pose = pose with { AimX = aim.X, AimY = aim.Y };

        // Fit once per action, never to a moving limb. The floor in the Live
        // canvas is 35 units below its center. Keep the hit zone from this draw
        // since thumbnails and the desktop share our renderer.
        float room = action is Act.Jump or Act.Speak ? 225 : 195;
        scale = Math.Min(w / 180f, h / room) * (.88f + .12f * (preferences.Size - 36) / 124);
        float x = w / 2f, y = h * .755f - (35 + pose.Lift * Choreography.JumpHeight) * scale;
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
        paw = null;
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
        pointer = Position(e);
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
            if (!paw.HasValue) Touch(0);
        }
        else if (button == 1 && (rotating || Vector2.Distance(point, pointer) > 4))
        {
            rotating = true;
            Turn(heading + (point.X - pointer.X) * MathF.Tau / N.gtk_widget_get_allocated_width(meadow));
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
        else if (!rotating && Vector2.Distance(point, pointer) <= 4 && scale > 0)
        {
            Paw(b switch { 1 => Act.Left, 3 => Act.Right, _ => Act.Both }, (point - torso) / (2.36f * scale));
        }
        rotating = false;
        return true;
    }

    private void Paw(Act strike, Vector2 target)
    {
        ResetTouch();
        paw = strike;
        pawStart = elapsed - .04;
        aim = target;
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
