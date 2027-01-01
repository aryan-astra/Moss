using System.Runtime.InteropServices;
using System.Windows.Forms.Automation;
using static Moss.Windows.StudioArt;

namespace Moss.Windows;

internal sealed partial class StudioForm
{
    private readonly StudioPage contact = new("Contact", "Write to Aryan at " + ContactClient.Address);

    internal static (string Action, string Guidance) ContactInstructions(bool available, bool preview, string destination)
    {
        if (!available)
            return ("Open email draft", "Review and send from your email app. Aryan will see the address you send from.");
        if (preview)
            return ("Save on this PC", "Preview messages stay on this PC for 90 days. Email delivery is off.\nTo reach Aryan, copy the message and email it yourself.");
        return ("Send message", $"Send to {destination} for Aryan to review.\nThe inbox keeps messages and attachments for 90 days.");
    }

    private void AddContact(ContactClient client)
    {
        var (action, guidance) = ContactInstructions(client.CanSend, client.IsPreview, MossService.Destination);
        bool local = client.CanSend && client.IsPreview;
        contact.Section(local ? "Local preview" : "Write to Aryan", 0, () => ContactClient.Address);
        contact.AccessibleDescription = $"{guidance} Contact address {ContactClient.Address}.";
        var kinds = new Panel { AccessibleName = "Message type", AccessibleRole = AccessibleRole.Grouping };
        Place(contact, kinds, 0, 34, Content, 32);
        foreach (string kind in new[] { "Bug", "Idea", "Question", "Praise", "Other" })
        {
            var choice = new GroupChoice(kind, 96) { Checked = kind == "Question", TabStop = kind == "Question" };
            Place(kinds, choice, kinds.Controls.Count * 101, 0, 96, 32);
        }
        var subject = Field("Subject", 0, 75, Content, 120);
        var message = Field("Message", 0, 138, Content, 4000, multiline: true);
        var name = Field("Name (optional)", 0, 256, 198, 80);
        var email = Field("Reply email (optional)", 212, 256, 288, 254);

        var include = new StudioSwitch("Include app details");
        Place(contact, include, 0, 319, 229, 40);
        var preview = Note(240, 319, 260, 40);
        preview.TextAlign = ContentAlignment.MiddleRight;
        var attach = new LookButton("Add screenshot…", 166);
        Place(contact, attach, 0, 365, 166, 34);
        var filename = Note(180, 365, 320, 34);
        filename.AutoEllipsis = true;
        var status = Note(0, 406, Content, 44);
        status.Name = "ContactStatus";
        status.LiveSetting = AutomationLiveSetting.Polite;
        var copy = new LookButton("Copy message", 146) { Enabled = false };
        Place(contact, copy, 0, 462, 146, 34);
        var submit = new ContactSubmit(action) { AccessibleDescription = guidance };
        hints.SetToolTip(submit, guidance);
        Place(contact, submit, 308, 458, 192, 42);

        // Text boxes and labels use real WinForms text, scaled to the fitted canvas.
        Font? font = null;
        CancellationTokenSource? request = null;
        void FitFont()
        {
            if (contact.Width == 0) return;
            var old = font;
            contact.Font = font = new Font("Segoe UI", 14f * contact.Width / Content, GraphicsUnit.Pixel);
            old?.Dispose();
        }
        contact.Resize += (_, _) => FitFont();
        FitFont();
        contact.Disposed += (_, _) =>
        {
            request?.Cancel();
            font?.Dispose();
        };

        // Keep the preview and the payload identical even if Studio changes mode
        // while the user is editing or retrying this draft.
        ContactTechnical? technical = null;
        ContactScreenshot? screenshot = null;
        string? receipt = null;
        bool busy = false;
        ShowDetails();
        ClearScreenshot();
        status.Text = guidance;
        foreach (var field in new[] { subject, message, name, email })
            field.TextChanged += (_, _) => Edited();
        foreach (var kind in kinds.Controls.OfType<GroupChoice>())
            kind.CheckedChanged += (_, _) => Edited();
        include.CheckedChanged += (_, _) => { ShowDetails(); Edited(); };
        attach.Click += async (_, _) =>
        {
            if (busy || !client.CanSend) return;
            if (screenshot != null)
            {
                ClearScreenshot();
                Edited();
                return;
            }
            using var picker = new OpenFileDialog
            {
                Title = "Choose a screenshot to share",
                Filter = "PNG or JPEG image|*.png;*.jpg;*.jpeg",
                AddToRecent = false
            };
            if (picker.ShowDialog(this) != DialogResult.OK) return;
            string path = picker.FileName;
            SetBusy(true);
            status.Text = "Preparing screenshot…";
            try
            {
                var image = await Task.Run(() => ContactScreenshot.FromFile(path));
                if (contact.IsDisposed) return;
                screenshot = image;
                Edited();
                filename.Text = Path.GetFileName(path);
                attach.Text = attach.AccessibleName = "Remove screenshot";
                attach.AccessibleDescription = $"Remove {filename.Text} from this message.";
                status.Text = "Check the screenshot for private information before sending.";
            }
            catch (InvalidDataException error)
            {
                if (!contact.IsDisposed) status.Text = error.Message;
            }
            finally { if (!contact.IsDisposed) SetBusy(false); }
        };
        copy.Click += (_, _) =>
        {
            if (busy) return;
            try
            {
                Clipboard.SetText(receipt ?? ContactClient.EmailText(Draft()));
                status.Text = receipt != null ? $"Copied receipt {receipt}." :
                    $"Text copied. Paste it into an email to {ContactClient.Address}." +
                    (screenshot != null ? "\nAttach the screenshot separately in your email app." : "");
            }
            catch (ExternalException)
            {
                status.Text = "The clipboard is busy. Try copying again.";
            }
        };
        submit.Click += async (_, _) =>
        {
            if (busy) return;
            var draft = Draft();
            if (ContactClient.Validate(draft) is { } error)
            {
                status.Text = error;
                (string.IsNullOrWhiteSpace(subject.Text) ? subject :
                    string.IsNullOrWhiteSpace(message.Text) ? message : email).Focus();
                return;
            }
            if (!client.CanSend)
            {
                status.Text = ContactClient.OpenEmail(draft)
                    ? "Review the draft and send it from your email app."
                    : $"Use Copy message and email {ContactClient.Address}.";
                return;
            }
            SetBusy(true);
            status.Text = local ? "Saving on this PC…" : "Sending message…";
            using var cancel = new CancellationTokenSource();
            request = cancel;
            try
            {
                var result = await client.SendAsync(draft, cancel.Token);
                if (contact.IsDisposed) return;
                if (result.Saved)
                {
                    subject.Clear();
                    message.Clear();
                    name.Clear();
                    email.Clear();
                    kinds.Controls.OfType<GroupChoice>().Single(k => k.Text == "Question").Checked = true;
                    include.Checked = false;
                    ClearScreenshot();
                    receipt = result.Id;
                    copy.Text = copy.AccessibleName = "Copy receipt";
                    submit.Text = submit.AccessibleName = action;
                }
                else submit.Text = submit.AccessibleName = local ? "Retry save" : "Retry sending";
                status.Text = result.Saved ? $"{result.Message}\nReceipt {result.Id}" : result.Message;
            }
            finally
            {
                request = null;
                if (!contact.IsDisposed) SetBusy(false);
            }
        };

        ContactDraft Draft() => new(
            kinds.Controls.OfType<GroupChoice>().Single(c => c.Checked).Text.ToLowerInvariant(),
            subject.Text, message.Text, name.Text, email.Text, technical, screenshot);

        void ShowDetails()
        {
            technical = include.Checked ? ContactTechnical.Current(options.Sculpted) : null;
            preview.Text = technical == null ? "Version, Windows build and mode" :
                $"Moss {technical.Version} · Windows {technical.WindowsBuild} · {technical.Mode.ToUpperInvariant()}";
            include.AccessibleDescription = preview.Text;
        }

        void ClearScreenshot()
        {
            screenshot = null;
            attach.Enabled = client.CanSend;
            attach.Text = attach.AccessibleName = "Add screenshot…";
            filename.Text = client.CanSend ? "Optional PNG or JPG, up to 16 MB" : "Attach an image in your email app.";
            attach.AccessibleDescription = client.CanSend
                ? "Choose one PNG or JPEG up to 16 MB. Moss removes the file name and metadata."
                : filename.Text;
        }

        void Edited()
        {
            if (receipt != null)
            {
                receipt = null;
                copy.Text = copy.AccessibleName = "Copy message";
            }
            copy.Enabled = !busy && !string.IsNullOrWhiteSpace(message.Text);
            if (submit.Text != action) submit.Text = submit.AccessibleName = action;
            if (!busy && status.Text != guidance) status.Text = guidance;
        }

        void SetBusy(bool value)
        {
            busy = value;
            foreach (Control item in contact.Controls)
                if (item is not System.Windows.Forms.Label) item.Enabled = !busy;
            copy.Enabled = !busy && (receipt != null || !string.IsNullOrWhiteSpace(message.Text));
        }

        Label Note(int x, int y, int width, int height)
        {
            var label = new Label { ForeColor = Muted, UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft };
            Place(contact, label, x, y, width, height);
            return label;
        }

        TextBox Field(string title, int x, int y, int width, int limit, bool multiline = false)
        {
            int height = multiline ? 111 : 56;
            var frame = new ContactField(title, width, height);
            var field = new TextBox
            {
                AccessibleName = title, BorderStyle = BorderStyle.None, BackColor = Paper, ForeColor = Ink,
                MaxLength = limit, AutoSize = false, Multiline = multiline, AcceptsReturn = multiline,
                ScrollBars = multiline ? ScrollBars.Vertical : ScrollBars.None
            };
            Place(contact, frame, x, y, width, height);
            Place(frame, field, 11, 29, width - 22, height - 36);
            frame.MouseDown += (_, _) => field.Focus();
            field.GotFocus += (_, _) => frame.Invalidate();
            field.LostFocus += (_, _) => frame.Invalidate();
            return field;
        }
    }
}

internal sealed class ContactField : Panel
{
    private readonly int width, height;

    public ContactField(string title, int width, int height)
    {
        this.width = width;
        this.height = height;
        Text = title;
        DoubleBuffered = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Paper);
        Prepare(g, ClientSize, width, height);
        Label(g, Text, new(0, 0, width, 20), Ink, 14, Face.Strong);
        Round(g, new(1, 23, width - 2, height - 24), 9, Paper, ContainsFocus ? Pine : Track,
            ContainsFocus ? 2 : 1);
    }
}

internal sealed class ContactSubmit : Button
{
    public ContactSubmit(string title)
    {
        Text = AccessibleName = title;
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Paper);
        Prepare(g, ClientSize, 192, 42);
        Round(g, new(1, 1, 190, 40), 11, !Enabled ? Sage : Hover(this) ? Leaf : Pine);
        Label(g, Text, new(0, 0, 192, 42), Enabled ? OnPine : Muted, 15, Face.Strong, StringAlignment.Center);
        if (Focused && ShowFocusCues) FocusRing(g, new(5, 5, 182, 32), 8, OnPine);
    }
}
