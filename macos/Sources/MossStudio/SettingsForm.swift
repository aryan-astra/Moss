import MossCore
import SwiftUI

/// Everything about how the pet behaves, on the desktop and in the meadow.
struct SettingsForm: View {
    @Bindable var store: SettingsStore
    let preview: MeadowPet
    let actions: StudioActions
    @State private var login = false
    @State private var loginNote: String?
    @State private var showingFeedback = false
    @State private var showingReports = false
    @Environment(\.accessibilityReduceMotion) private var reduceMotion

    var body: some View {
        Form {
            Section("Pet") {
                ValueSlider(
                    title: "Size", value: $store.settings.size, range: PetSettings.sizes, step: 1,
                    text: "\(Int(store.settings.size)) pt")
                ValueSlider(
                    title: "Speed", value: $store.settings.speed, range: PetSettings.speeds, step: 0.1,
                    text: store.settings.speed.formatted(.number.precision(.fractionLength(1))) + "×")
            }
            Section("Play") {
                Toggle("Ball of yarn", isOn: $store.settings.yarn)
                    .accessibilityLabel("Ball of yarn")
                Toggle("Sounds", isOn: $store.settings.sound)
                    .accessibilityLabel("Sounds")
                    .onChange(of: store.settings.sound) {
                        guard store.settings.sound else { return }
                        preview.update(store.settings, reduceMotion: reduceMotion)
                        preview.play(.speak)
                    }
                Toggle(isOn: $store.settings.reducedMotion) {
                    Text("Reduce motion")
                    Text(reduceMotion ? "Your Mac is already reducing motion." : "Still poses, and no walking about.")
                }
                .accessibilityLabel("Reduce motion")
            }
            Section("Mac") {
                Toggle("Show over full-screen apps", isOn: $store.settings.showOverFullScreen)
                    .accessibilityLabel("Show over full-screen apps")
                Toggle(isOn: Binding { login } set: { setLogin($0) }) {
                    Text("Open at login")
                    if let loginNote { Text(loginNote) }
                }
                .accessibilityLabel("Open at login")
            }
            Section("Support") {
                Button("Send Feedback…", systemImage: "envelope") { showingFeedback = true }
                    .sheet(isPresented: $showingFeedback) { FeedbackSheet() }
                if let insights = actions.insights {
                    Button("Privacy & Reports…", systemImage: "hand.raised") { showingReports = true }
                        .sheet(isPresented: $showingReports) { ReportsSheet(insights: insights) }
                }
            }
            Section("Links") {
                link("Star Moss on GitHub", .github)
                link("Play Online", .web)
                link("Donate", .donate)
            }
        }
        .formStyle(.grouped)
        .toggleStyle(.switch)
        .controlSize(.small)
        .onAppear { login = actions.launchAtLogin() }
        // The answer can change in System Settings while the studio is open.
        .onReceive(NotificationCenter.default.publisher(for: NSApplication.didBecomeActiveNotification)) { _ in
            login = actions.launchAtLogin()
            if login { loginNote = nil }
        }
    }

    private func link(_ title: String, _ link: StudioLink) -> some View {
        Button { actions.open(link) } label: {
            HStack {
                Text(title)
                Spacer()
                Image(systemName: "arrow.up.right").font(.caption).foregroundStyle(.secondary)
            }
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .accessibilityAddTraits(.isLink)
        .accessibilityHint("Opens in your browser")
    }

    private func setLogin(_ enabled: Bool) {
        do {
            try actions.setLaunchAtLogin(enabled)
            login = actions.launchAtLogin()
            loginNote = login == enabled ? nil : "Allow Moss in System Settings → General → Login Items."
        } catch {
            login = actions.launchAtLogin()
            loginNote = error.localizedDescription
        }
    }
}
