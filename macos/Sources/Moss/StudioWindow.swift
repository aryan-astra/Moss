import AppKit
import MossArt
import MossCore
import MossStudio
import SwiftUI

/// Hosts the studio. Closing it frees the whole view tree.
@MainActor
final class StudioWindow: NSObject, NSWindowDelegate {
    private let store: SettingsStore
    private let engine: ArtEngine
    private let actions: StudioActions
    private var window: NSWindow?

    init(store: SettingsStore, engine: ArtEngine, actions: StudioActions) {
        self.store = store
        self.engine = engine
        self.actions = actions
    }

    func open() {
        let opening = window?.isVisible != true
        let start = opening ? actions.insights?.startTiming() : nil
        let window = window ?? make()
        self.window = window
        NSApp.activate()
        window.makeKeyAndOrderFront(nil)
        if opening { actions.insights?.studioOpened() }
        if let start { actions.insights?.record(.studioOpen, since: start) }
    }

    private func make() -> NSWindow {
        let window = NSWindow(
            contentRect: NSRect(x: 0, y: 0, width: 960, height: 680),
            styleMask: [.titled, .closable, .miniaturizable, .resizable, .fullSizeContentView],
            backing: .buffered, defer: true)
        window.title = "Moss Studio"
        window.titlebarAppearsTransparent = true
        window.isReleasedWhenClosed = false
        // The desktop pet watches the pointer here too.
        window.acceptsMouseMovedEvents = true
        window.collectionBehavior = [.moveToActiveSpace, .fullScreenPrimary]
        let host = NSHostingView(rootView: StudioView(store: store, engine: engine, actions: actions))
        host.sizingOptions = [.minSize]
        window.contentView = host
        window.delegate = self
        window.center()
        window.setFrameAutosaveName("Studio")
        return window
    }

    func windowWillClose(_ notification: Notification) {
        window?.contentView = nil
        window?.delegate = nil
        window = nil
    }
}
