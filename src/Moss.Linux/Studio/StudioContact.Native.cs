using System.Runtime.InteropServices;

namespace Moss.Linux;

internal sealed partial class StudioWindow
{
    private static partial class N
    {
        // Opaque, caller-allocated GtkTextIter storage (80 bytes in GTK 3 on x64).
        [StructLayout(LayoutKind.Sequential, Size = 80)]
        internal struct TextIter { }

        [DllImport(Gtk)] internal static extern nint gtk_entry_new();
        [DllImport(Gtk)] internal static extern void gtk_entry_set_placeholder_text(nint entry, string text);
        [DllImport(Gtk)] internal static extern void gtk_entry_set_text(nint entry, string text);
        [DllImport(Gtk)] internal static extern nint gtk_entry_get_text(nint entry);
        [DllImport(Gtk)] internal static extern void gtk_label_set_selectable(nint label, int selectable);
        [DllImport(Gtk)] internal static extern void gtk_label_set_line_wrap_mode(nint label, int mode);
        [DllImport(Gtk)] internal static extern void gtk_button_set_label(nint button, string text);
        [DllImport(Gtk)] internal static extern nint gtk_text_view_new();
        [DllImport(Gtk)] internal static extern nint gtk_text_view_get_buffer(nint view);
        [DllImport(Gtk)] internal static extern void gtk_text_view_set_wrap_mode(nint view, int mode);
        [DllImport(Gtk)] internal static extern void gtk_text_view_set_accepts_tab(nint view, int accepts);
        [DllImport(Gtk)] internal static extern int gtk_text_buffer_get_char_count(nint buffer);
        [DllImport(Gtk)] internal static extern void gtk_text_buffer_set_text(nint buffer, string text, int length);
        [DllImport(Gtk)] internal static extern void gtk_text_buffer_get_bounds(nint buffer, out TextIter start, out TextIter end);
        [DllImport(Gtk)] internal static extern nint gtk_text_buffer_get_text(nint buffer, in TextIter start, in TextIter end, int includeHidden);
        [DllImport("libglib-2.0.so.0")] internal static extern void g_free(nint address);
        [DllImport(Gtk)] internal static extern int gtk_show_uri_on_window(nint window, string uri, uint time, nint error);
        [DllImport(Gdk)] internal static extern nint gdk_atom_intern(string name, int onlyIfExists);
        [DllImport(Gtk)] internal static extern nint gtk_clipboard_get(nint selection);
        [DllImport(Gtk)] internal static extern void gtk_clipboard_set_text(nint clipboard, string text, int length);
    }
}
