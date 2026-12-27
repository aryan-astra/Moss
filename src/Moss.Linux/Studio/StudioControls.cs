using Moss.Core;

namespace Moss.Linux;

internal sealed partial class StudioWindow
{
    private readonly List<Action<Preferences>> bindings = [];

    private nint Companions()
    {
        var page = Box(vertical: true, spacing: 12);
        var row = Pack(page, Box(vertical: false, spacing: 8));
        Pack(row, Label("Choose a pet", "section"), expand: true);
        var style = Pack(row, Combo("Drawing style", ["Original", "Anime"]));
        Signal(style, "changed", () => Apply(preferences with { Anime = N.gtk_combo_box_get_active(style) == 1 }));
        bindings.Add(p => N.gtk_combo_box_set_active(style, p.Anime ? 1 : 0));

        Pack(page, Switcher(groups, "groups"));
        Pack(page, groups, expand: true);
        foreach (var group in Roster.Groups)
        {
            var flow = N.gtk_flow_box_new();
            N.gtk_flow_box_set_selection_mode(flow, 0);
            N.gtk_flow_box_set_homogeneous(flow, 1);
            N.gtk_flow_box_set_min_children_per_line(flow, 2);
            N.gtk_flow_box_set_max_children_per_line(flow, group.Count() is <= 6 or 9 ? 3u : 4u);
            N.gtk_stack_add_titled(groups, flow, group.Key.ToString(), group.Key.ToString());
            foreach (var pet in group)
            {
                var tile = Styled(N.gtk_toggle_button_new(), "portrait");
                Hint(tile, $"{pet.Name} · {pet.Kind} · {pet.Trait}");
                var column = Box(vertical: true);
                N.gtk_container_add(tile, column);
                var portrait = Pack(column, N.gtk_drawing_area_new(), expand: true);
                N.gtk_widget_set_size_request(portrait, 74, 68);
                var caption = Pack(column, Label(pet.Name, centered: true));
                N.gtk_label_set_ellipsize(caption, 3); // PANGO_ELLIPSIZE_END
                N.gtk_container_add(flow, tile);
                Event(portrait, "draw", cr =>
                {
                    double w = N.gtk_widget_get_allocated_width(portrait), h = N.gtk_widget_get_allocated_height(portrait);
                    double scale = Math.Min(w / 140, h / 120);
                    var look = pet.Select(new Preferences { Anime = preferences.Anime, Outline = false, Effects = false });
                    renderer.Draw(cr, look, Choreography.Preview(Act.Idle, .38f, .32f), w / 2, h / 2 + scale * 8, scale);
                    return true;
                });
                Signal(tile, "toggled", () =>
                {
                    if (Checked(tile)) Apply(pet.Select(preferences));
                    else if (pet.Matches(preferences)) Sync(() => N.gtk_toggle_button_set_active(tile, 1));
                });
                bindings.Add(p => N.gtk_toggle_button_set_active(tile, pet.Matches(p) ? 1 : 0));
            }
        }
        return page;
    }

    private nint Looks()
    {
        var page = Box(vertical: true, spacing: 12);
        var row = Pack(page, Box(vertical: false, spacing: 8));
        Pack(row, Label("Colors", "section"), expand: true);
        Pack(row, Button("Reset look", () => Apply(preferences with
        {
            Coat = Coat.Natural, CoatColor = null, EyeColor = null, EarColor = null, EyeSize = 1, EarSize = 1
        })));

        var coats = Pack(page, Box(vertical: false, spacing: 8));
        Pack(coats, Label("Coat preset"), expand: true);
        var coat = Pack(coats, Combo("Coat preset", Enum.GetNames<Coat>()));
        Signal(coat, "changed", () => Apply(preferences with
        {
            Coat = (Coat)N.gtk_combo_box_get_active(coat), CoatColor = null
        }));
        bindings.Add(p => N.gtk_combo_box_set_active(coat, p.CoatColor == null ? (int)p.Coat : -1));

        Color(page, "Coat", "#302b42", p => p.CoatColor, color => preferences with { Coat = Coat.Natural, CoatColor = color });
        Color(page, "Eyes", "#eca42d", p => p.EyeColor, color => preferences with { EyeColor = color });
        Color(page, "Ears", "#f4ada8", p => p.EarColor, color => preferences with { EarColor = color });

        Pack(page, Label("Proportions", "section"));
        Slider(page, "Eye size", 75, 125, "%", p => (int)MathF.Round(p.EyeSize * 100), n => preferences with { EyeSize = n / 100f });
        Slider(page, "Ear size", 75, 125, "%", p => (int)MathF.Round(p.EarSize * 100), n => preferences with { EarSize = n / 100f });
        var note = Pack(page, Label("Ear settings also adjust tufts, crests and fins. Your look applies across pets.", "muted"));
        N.gtk_label_set_line_wrap(note, 1);
        return page;
    }

    private void Color(nint page, string title, string fallback, Func<Preferences, string?> read, Func<string?, Preferences> write)
    {
        var row = Pack(page, Box(vertical: false, spacing: 8));
        Pack(row, Label(title), expand: true);
        var hex = Pack(row, Label("", "muted"));
        var picker = Pack(row, N.gtk_color_button_new());
        Hint(picker, $"Choose color for {title.ToLowerInvariant()}");
        var reset = Pack(row, Button("Reset", () => Apply(write(null))));
        Hint(reset, $"Reset {title.ToLowerInvariant()} color");
        Signal(picker, "color-set", () =>
        {
            N.gtk_color_chooser_get_rgba(picker, out var rgba);
            static int Byte(double value) => (int)Math.Round(value * 255);
            Apply(write($"#{Byte(rgba.Red):x2}{Byte(rgba.Green):x2}{Byte(rgba.Blue):x2}"));
        });
        bindings.Add(p =>
        {
            string? value = read(p);
            N.gtk_label_set_text(hex, value ?? "Default");
            N.gtk_widget_set_sensitive(reset, value != null ? 1 : 0);
            if (N.gdk_rgba_parse(out var rgba, value ?? fallback) != 0)
                N.gtk_color_chooser_set_rgba(picker, in rgba);
        });
    }

    private nint Settings()
    {
        var page = Box(vertical: true, spacing: 10);
        Pack(page, Label("Movement", "section"));
        Slider(page, "Pet size", 36, 160, " px", p => p.Size, n => preferences with { Size = n });
        Slider(page, "Pointer gap", 0, 80, " px", p => p.Gap, n => preferences with { Gap = n });
        Slider(page, "Response", 40, 200, "%", p => p.Speed, n => preferences with { Speed = n });
        Slider(page, "Tempo", 50, 150, "%", p => p.Tempo, n => preferences with { Tempo = n });
        Pack(page, Label("Sound & effects", "section"));
        var volume = Slider(page, "Volume", 0, 100, "%", p => p.Volume, n => preferences with { Volume = n });
        bindings.Add(p => N.gtk_widget_set_sensitive(volume, p.Sound ? 1 : 0));
        Toggle("Sound", p => p.Sound, b => preferences with { Sound = b });
        Toggle("Outline", p => p.Outline, b => preferences with { Outline = b });
        Toggle("Particles", p => p.Effects, b => preferences with { Effects = b });
        Toggle("Reduce motion", p => p.ReducedMotion, b => preferences with { ReducedMotion = b });
        return page;

        void Toggle(string title, Func<Preferences, bool> read, Func<bool, Preferences> write)
        {
            var check = Pack(page, N.gtk_check_button_new_with_label(title));
            Signal(check, "toggled", () => Apply(write(Checked(check))));
            bindings.Add(p => N.gtk_toggle_button_set_active(check, read(p) ? 1 : 0));
        }
    }

    private nint Slider(nint page, string title, int min, int max, string unit, Func<Preferences, int> read, Func<int, Preferences> write)
    {
        var row = Pack(page, Box(vertical: false, spacing: 8));
        N.gtk_widget_set_size_request(Pack(row, Label(title)), 90, -1);
        var scale = Pack(row, N.gtk_scale_new_with_range(0, min, max, 1), expand: true);
        N.gtk_scale_set_draw_value(scale, 0);
        Hint(scale, title);
        var value = Pack(row, Label("", "value"));
        N.gtk_widget_set_size_request(value, 54, -1);
        Signal(scale, "value-changed", () => Apply(write((int)Math.Round(N.gtk_range_get_value(scale)))));
        bindings.Add(p =>
        {
            int n = read(p);
            N.gtk_range_set_value(scale, n);
            N.gtk_label_set_text(value, $"{n}{unit}");
        });
        return row;
    }

    private static nint Box(bool vertical, int spacing = 0, uint padding = 0, string? style = null)
    {
        var box = N.gtk_box_new(vertical ? 1 : 0, spacing);
        N.gtk_container_set_border_width(box, padding);
        return Styled(box, style);
    }

    private static nint Pack(nint box, nint child, bool expand = false)
    {
        N.gtk_box_pack_start(box, child, expand ? 1 : 0, 1, 0);
        return child;
    }

    private static nint Styled(nint widget, string? style)
    {
        if (style != null) N.gtk_style_context_add_class(N.gtk_widget_get_style_context(widget), style);
        return widget;
    }

    private static void Hint(nint widget, string hint)
    {
        N.gtk_widget_set_tooltip_text(widget, hint);
        N.atk_object_set_name(N.gtk_widget_get_accessible(widget), hint);
    }

    private static nint Label(string text, string? style = null, bool centered = false)
    {
        var label = Styled(N.gtk_label_new(text), style);
        N.gtk_label_set_xalign(label, centered ? .5f : 0);
        return label;
    }

    private nint Button(string text, Action click, string? style = null)
    {
        var button = Styled(N.gtk_button_new_with_label(text), style);
        Signal(button, "clicked", click);
        return button;
    }

    private static nint Combo(string title, IEnumerable<string> choices)
    {
        var combo = N.gtk_combo_box_text_new();
        foreach (var choice in choices) N.gtk_combo_box_text_append_text(combo, choice);
        Hint(combo, title);
        return combo;
    }

    private static bool Checked(nint toggle) => N.gtk_toggle_button_get_active(toggle) != 0;

    private static nint Switcher(nint stack, string style)
    {
        var switcher = Styled(N.gtk_stack_switcher_new(), style);
        N.gtk_stack_switcher_set_stack(switcher, stack);
        return switcher;
    }
}
