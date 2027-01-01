import AppKit
import MossCore
import SwiftUI

struct FeedbackSheet: View {
    @Environment(\.dismiss) private var dismiss
    @State private var draft = ContactDraft()
    @State private var pending: ContactSubmission?
    @State private var sending = false
    @State private var note: String?
    private let service = MossService.bundled

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            Text("Send Feedback").font(.title2.bold())
            Text("To \(ContactDraft.address)").textSelection(.enabled)
            Text(destination)
                .foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)
            VStack(alignment: .leading, spacing: 10) {
                Picker("Topic", selection: $draft.kind) {
                    Text("Bug").tag("bug")
                    Text("Idea").tag("idea")
                    Text("Question").tag("question")
                    Text("Praise").tag("praise")
                    Text("Other").tag("other")
                }
                .pickerStyle(.segmented)
                TextField("Subject", text: $draft.subject)
                TextField("Reply email (optional)", text: $draft.email)
                    .autocorrectionDisabled()
                HStack {
                    Text("Message")
                    Spacer()
                    Text("\(draft.message.utf16.count) / 4,000").monospacedDigit().foregroundStyle(.secondary)
                }
                TextEditor(text: $draft.message)
                    .accessibilityLabel("Message")
                    .font(.body)
                    .frame(height: 130)
                    .padding(6)
                    .background(.background, in: RoundedRectangle(cornerRadius: 6))
                    .overlay { RoundedRectangle(cornerRadius: 6).stroke(Color(nsColor: .separatorColor)) }
            }
            .disabled(sending)
            .textFieldStyle(.roundedBorder)
            .onChange(of: draft) {
                if draft != ContactDraft() { note = nil }
            }
            Text(hint)
                .foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)
                .frame(minHeight: 34, alignment: .top)
            HStack {
                Button("Close") { dismiss() }.keyboardShortcut(.cancelAction)
                Spacer()
                Button("Copy Message") {
                    let board = NSPasteboard.general
                    board.clearContents()
                    note = board.setString(draft.copyText, forType: .string)
                        ? "Message and destination copied." : "Couldn’t copy the message."
                }
                .disabled(draft.subject.isEmpty && draft.message.isEmpty)
                Button("Open Email Draft") {
                    guard let url = draft.emailURL else { return }
                    note = NSWorkspace.shared.open(url)
                        ? "Finish sending in your email app."
                        : "Couldn’t open an email app. Copy the message instead."
                }
                .disabled(draft.emailURL == nil)
                if service != nil {
                    Button(sending ? "Sending…" : pending?.draft == draft ? "Retry" : "Send") {
                        if pending?.draft != draft { pending = ContactSubmission(draft: draft) }
                        sending = pending != nil
                    }
                    .disabled(draft.validationError != nil)
                    .buttonStyle(.borderedProminent)
                }
            }
            .disabled(sending)
        }
        .task(id: sending) { @MainActor in
            guard sending, let pending, let service else { return }
            let saved = await service.submit(pending)
            guard !Task.isCancelled else { return }
            sending = false
            if saved {
                self.pending = nil
                draft = ContactDraft()
                note = "Saved in the Moss inbox. Thanks for your feedback."
            } else {
                note = "Receipt unconfirmed. Retry this message or use your email app."
            }
        }
        .interactiveDismissDisabled(sending)
        .controlSize(.regular)
        .padding(22)
        .frame(width: 520)
    }

    private var destination: String {
        guard let service else {
            return "Direct sending is off in this build. Open a draft in your email app or copy the message."
        }
        return "Send your topic, subject, message, optional reply address and platform (macOS) to the Moss inbox at \(service.origin.absoluteString)."
    }

    private var hint: String {
        if sending { return "Waiting for a receipt…" }
        if let note { return note }
        if let error = draft.validationError { return error }
        if draft.emailURL == nil { return "This message is too long for an email link. You can copy it in full." }
        return "Moss keeps this draft in memory until you close the form."
    }
}
