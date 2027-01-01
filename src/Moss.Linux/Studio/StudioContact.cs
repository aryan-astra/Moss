using System.Runtime.InteropServices;

namespace Moss.Linux;

internal sealed partial class StudioWindow
{
    private sealed record Submission(CancellationTokenSource Cancel, Task<ContactResult> Work, Action<ContactResult> Finish);
    private Submission? submission;

    private static nint Note(string text, string style = "muted")
    {
        var label = Label(text, style);
        N.gtk_label_set_line_wrap(label, 1);
        N.gtk_label_set_line_wrap_mode(label, 2); // PANGO_WRAP_WORD_CHAR for long hosts and receipts
        N.gtk_label_set_max_width_chars(label, 48);
        return label;
    }

    private static nint Entry(string title)
    {
        var entry = N.gtk_entry_new();
        N.gtk_entry_set_placeholder_text(entry, title);
        Hint(entry, title);
        return entry;
    }

    private static string ReadEntry(nint entry) => Marshal.PtrToStringUTF8(N.gtk_entry_get_text(entry)) ?? "";

    private static string ReadMessage(nint buffer)
    {
        N.gtk_text_buffer_get_bounds(buffer, out var start, out var end);
        var text = N.gtk_text_buffer_get_text(buffer, in start, in end, 0);
        try { return Marshal.PtrToStringUTF8(text) ?? ""; }
        finally { N.g_free(text); }
    }

    private nint Contact(ContactClient client)
    {
        string[] topics = ["Bug", "Idea", "Question", "Praise", "Other"];
        var page = Box(vertical: true, spacing: 8);
        var heading = Pack(page, Box(vertical: false, spacing: 8));
        Pack(heading, Label("Write to Aryan", "section"), expand: true);
        var address = Pack(heading, Label(ContactClient.Address, "value"));
        N.gtk_label_set_selectable(address, 1);
        Pack(page, Note(!client.CanSend ? "Open a draft and send it from your email app. Aryan will see the address you send from."
            : MossService.IsPreview ? $"Local preview at {MossService.Destination}. Saving here won’t email Aryan."
            : $"Send to {MossService.Destination} or use your email app."));

        var fields = Pack(page, Box(vertical: true, spacing: 8), expand: true);
        var topic = Pack(fields, Box(vertical: false, spacing: 8));
        var kind = Pack(topic, Combo("Topic", topics));
        N.gtk_combo_box_set_active(kind, 2);
        var subject = Pack(topic, Entry("Subject"), expand: true);
        var line = Pack(fields, Box(vertical: false, spacing: 8));
        Pack(line, Label("Message", "value"), expand: true);
        var count = Pack(line, Label("0 / 4,000", "muted"));
        var scroll = Pack(fields, N.gtk_scrolled_window_new(0, 0), expand: true);
        N.gtk_widget_set_size_request(scroll, -1, 90);
        var message = N.gtk_text_view_new();
        Hint(message, "Message, up to 4,000 characters");
        N.gtk_text_view_set_wrap_mode(message, 3); // GTK_WRAP_WORD_CHAR
        N.gtk_text_view_set_accepts_tab(message, 0);
        N.gtk_container_add(scroll, message);
        var buffer = N.gtk_text_view_get_buffer(message);
        var reply = Pack(fields, Box(vertical: false, spacing: 8));
        var sender = Pack(reply, Entry("Name (optional)"));
        var email = Pack(reply, Entry("Reply email (optional)"), expand: true);
        var details = ContactTechnical.Current(false);
        var include = Pack(fields, N.gtk_check_button_new_with_label(
            $"Include Moss {details.Version} · {details.Description} · {details.Mode.ToUpperInvariant()}"));

        const string guidance = "Leave out passwords and other private details.";
        var feedback = Pack(page, Note(guidance));
        N.gtk_label_set_selectable(feedback, 1);
        var actions = Pack(page, Box(vertical: false, spacing: 8));
        string? receipt = null;
        string submitLabel = MossService.IsPreview ? "Save locally" : "Send message";
        var copy = Pack(actions, Button("Copy message", Copy), expand: true);
        Pack(actions, Button("Email draft", Email, client.CanSend ? null : "primary"), expand: true);
        nint send = 0;
        if (client.CanSend) send = Pack(actions, Button(submitLabel, Send, "primary"), expand: true);
        Signal(buffer, "changed", () =>
        {
            N.gtk_label_set_text(count, $"{N.gtk_text_buffer_get_char_count(buffer):N0} / 4,000");
            Edited();
        });
        foreach (var field in new[] { kind, subject, sender, email }) Signal(field, "changed", Edited);
        Signal(include, "toggled", Edited);
        return page;

        void Status(string text) => N.gtk_label_set_text(feedback, text);

        void Edited()
        {
            if (receipt != null)
            {
                receipt = null;
                N.gtk_button_set_label(copy, "Copy message");
            }
            if (send != 0) N.gtk_button_set_label(send, submitLabel);
            Status(guidance);
        }

        ContactDraft? Draft()
        {
            if (N.gtk_text_buffer_get_char_count(buffer) > 4000)
            {
                Status("Shorten your message to 4,000 characters.");
                N.gtk_widget_grab_focus(message);
                return null;
            }
            var index = N.gtk_combo_box_get_active(kind);
            var draft = new ContactDraft(index >= 0 ? topics[index].ToLowerInvariant() : "", ReadEntry(subject),
                ReadMessage(buffer), ReadEntry(sender), ReadEntry(email), Checked(include) ? details : null);
            if (ContactClient.Validate(draft) is not { } error) return draft;
            Status(error);
            N.gtk_widget_grab_focus(string.IsNullOrWhiteSpace(draft.Subject) || draft.Subject.Trim().Length > 120 ? subject :
                string.IsNullOrWhiteSpace(draft.Message) || draft.Message.Trim().Length > 4000 ? message :
                draft.Name?.Trim().Length > 80 ? sender : email);
            return null;
        }

        void Copy()
        {
            string text;
            if (receipt != null) text = receipt;
            else if (Draft() is { } draft) text = ContactClient.EmailText(draft);
            else return;
            var clipboard = N.gtk_clipboard_get(N.gdk_atom_intern("CLIPBOARD", 0));
            if (clipboard == 0) { Status("Clipboard unavailable. Try again."); return; }
            N.gtk_clipboard_set_text(clipboard, text, -1);
            Status(receipt != null ? $"Copied receipt {receipt}." : $"Copied. Paste into an email to {ContactClient.Address}.");
        }

        void Email()
        {
            if (Draft() is not { } draft) return;
            Status(ContactClient.EmailUri(draft) is { } uri && N.gtk_show_uri_on_window(Handle, uri, 0, 0) != 0
                ? "Review and send in your email app. If it didn’t open, use Copy message."
                : $"Use Copy message and email {ContactClient.Address}.");
        }

        void Send()
        {
            if (submission != null || Draft() is not { } draft) return;
            N.gtk_widget_set_sensitive(fields, 0);
            N.gtk_widget_set_sensitive(actions, 0);
            Status(MossService.IsPreview ? "Saving locally…" : "Sending message…");
            var cancel = new CancellationTokenSource();
            submission = new(cancel, client.SendAsync(draft, cancel.Token), Finish);
        }

        void Finish(ContactResult result)
        {
            N.gtk_widget_set_sensitive(fields, 1);
            N.gtk_widget_set_sensitive(actions, 1);
            if (!result.Saved)
            {
                N.gtk_button_set_label(send, "Retry");
                Status(result.Message);
                return;
            }
            Sync(() =>
            {
                N.gtk_combo_box_set_active(kind, 2);
                foreach (var entry in new[] { subject, sender, email }) N.gtk_entry_set_text(entry, "");
                N.gtk_text_buffer_set_text(buffer, "", 0);
                N.gtk_label_set_text(count, "0 / 4,000");
                N.gtk_toggle_button_set_active(include, 0);
            });
            receipt = result.Id;
            N.gtk_button_set_label(copy, "Copy receipt");
            N.gtk_button_set_label(send, submitLabel);
            Status($"{result.Message}\nReceipt {receipt}");
        }
    }

    // GTK has no managed synchronization context. Only the existing UI timer
    // handles receipts, so a late HTTP response never touches destroyed widgets.
    private void CheckContact()
    {
        if (submission is not { Work.IsCompleted: true } done) return;
        submission = null;
        done.Cancel.Dispose();
        if (done.Work.IsCompletedSuccessfully) done.Finish(done.Work.Result);
        else
        {
            _ = done.Work.Exception;
            done.Finish(new(false, "", "Couldn’t confirm receipt. Retry or use your email app."));
        }
    }

    private void CancelContact()
    {
        if (submission is not { } pending) return;
        submission = null;
        pending.Cancel.Cancel();
        pending.Cancel.Dispose();
    }
}
