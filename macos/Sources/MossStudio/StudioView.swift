import MossArt
import MossCore
import SwiftUI

/// The studio window: pets on the left, the meadow in the middle, and the look
/// and settings on the right.
public struct StudioView: View {
    private let store: SettingsStore
    private let actions: StudioActions
    @State private var preview: MeadowPet
    @State private var thumbnails: Thumbnails

    public init(store: SettingsStore, engine: ArtEngine, actions: StudioActions) {
        self.store = store
        self.actions = actions
        preview = MeadowPet(engine: engine, settings: store.settings)
        thumbnails = Thumbnails(engine: engine)
    }

    public var body: some View {
        HStack(spacing: 0) {
            PetPicker(store: store, thumbnails: thumbnails)
                .frame(width: 238)
                .background { Sidebar().ignoresSafeArea() }
            Divider().ignoresSafeArea()
            VStack(spacing: 0) {
                MeadowView(store: store, preview: preview)
                    .ignoresSafeArea()
                Divider()
                VStack(spacing: 10) {
                    TrickBar(store: store, preview: preview, actions: actions)
                    Divider()
                    DesktopBar(store: store)
                }
                .padding(12)
            }
            Divider().ignoresSafeArea()
            Inspector(store: store, preview: preview, actions: actions)
                .frame(width: 256)
        }
        // The title bar adds 28 points to these heights.
        .frame(minWidth: 760, idealWidth: 960, minHeight: 532, idealHeight: 652)
    }
}

private struct Inspector: View {
    enum Tab { case look, settings }

    let store: SettingsStore
    let preview: MeadowPet
    let actions: StudioActions
    @State private var tab = Tab.look

    var body: some View {
        VStack(spacing: 0) {
            Picker("Show", selection: $tab) {
                Text("Look").tag(Tab.look)
                Text("Settings").tag(Tab.settings)
            }
            .pickerStyle(.segmented)
            .labelsHidden()
            .padding(.horizontal, 12)
            .padding(.top, 10)
            switch tab {
            case .look: LookEditor(store: store)
            case .settings: SettingsForm(store: store, preview: preview, actions: actions)
            }
        }
    }
}

/// Where the real pet is, and the two switches people reach for most.
private struct DesktopBar: View {
    @Bindable var store: SettingsStore

    var body: some View {
        HStack {
            Toggle("Show on desktop", isOn: $store.settings.visible)
                .accessibilityLabel("Show on desktop")
                .toggleStyle(.switch)
                .controlSize(.small)
            Spacer()
            Button(store.settings.paused ? "Resume" : "Pause", systemImage: store.settings.paused ? "play.fill" : "pause.fill") {
                store.settings.paused.toggle()
            }
            .disabled(!store.settings.visible)
            .help(store.settings.paused ? "Let your pet move again" : "Freeze your pet on the desktop")
        }
    }
}

private struct Sidebar: NSViewRepresentable {
    func makeNSView(context: Context) -> NSVisualEffectView {
        let view = NSVisualEffectView()
        view.material = .sidebar
        view.blendingMode = .behindWindow
        return view
    }

    func updateNSView(_ view: NSVisualEffectView, context: Context) {}
}
