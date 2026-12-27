import AppKit
import MossArt
import MossCore
import Testing
@testable import Moss

@MainActor
struct OverlayTests {
    init() { _ = NSApplication.shared }

    @Test func panelsNeverTakeFocus() {
        let panel = OverlayPanel(content: SpriteView())
        #expect(!panel.canBecomeKey)
        #expect(!panel.canBecomeMain)
        #expect(panel.styleMask.contains(.nonactivatingPanel))
        #expect(!panel.hidesOnDeactivate)
    }

    @Test func placingIsExactAndMovesTheWindowRarely() {
        let screens = ScreenGeometry(frames: [
            CGRect(x: 0, y: 0, width: 1440, height: 900), CGRect(x: -1000, y: 300, width: 1000, height: 1000),
        ])
        let view = SpriteView()
        let panel = OverlayPanel(content: view)
        for (index, room) in [(0, 48.0), (1, 48), (0, 0), (1, 0)] {
            let area = screens.flip(screens.frames[index])
            var moves = 0, before = CGRect.null
            for step in 0...200 {
                let corner = CGPoint(
                    x: area.minX + Double(step) * (area.width - 132) / 200,
                    y: area.minY + Double(step) * (area.height - 158.4) / 200)
                let rect = CGRect(origin: corner, size: CGSize(width: 132, height: 158.4))
                panel.place(view.sprite, at: rect, room: room, within: area, screens: screens)
                let shown = view.sprite.frame.offsetBy(dx: panel.frame.minX, dy: panel.frame.minY)
                let back = screens.flip(shown)
                #expect(abs(back.minX - corner.x) < 1e-9 && abs(back.minY - corner.y) < 1e-9)
                #expect(panel.frame.contains(shown.insetBy(dx: 1e-9, dy: 1e-9)))
                #expect(panel.frame.minX == panel.frame.minX.rounded())
                if room > 0 { #expect(screens.frames[index].contains(panel.frame)) }
                if panel.frame != before { moves += 1 }
                before = panel.frame
            }
            if room > 0 { #expect(moves < 40) }
        }
    }
}

@MainActor
struct PetControllerTests {
    /// The display link stops for a window off every display, so a change of
    /// displays has to bring the pet back without it.
    @Test(.enabled(if: !NSScreen.screens.isEmpty)) func aStrandedPetComesBack() async throws {
        _ = NSApplication.shared
        let name = "moss-tests-\(UUID().uuidString)"
        let defaults = try #require(UserDefaults(suiteName: name))
        defer { defaults.removePersistentDomain(forName: name) }
        let store = SettingsStore(defaults: defaults)
        store.settings.sound = false
        let earlier = Set(NSApp.windows.map(ObjectIdentifier.init))
        let pet = PetController(store: store, engine: try ArtEngine.load())
        let panel = try #require(NSApp.windows.first { $0 is OverlayPanel && !earlier.contains(ObjectIdentifier($0)) })
        let onScreen = { NSScreen.screens.contains { $0.frame.intersects(panel.frame) } }
        #expect(onScreen())

        panel.setFrameOrigin(CGPoint(x: 90_000, y: 90_000))
        try await Task.sleep(for: .milliseconds(200))
        NotificationCenter.default.post(name: NSApplication.didChangeScreenParametersNotification, object: NSApp)
        try await Task.sleep(for: .milliseconds(300))
        #expect(onScreen())

        store.settings.visible = false
        pet.apply(store.settings)
        #expect(!panel.isVisible)
    }
}

@MainActor
struct FrameClockTests {
    @Test func aDelayFiresOnceAndStoppingCancelsIt() async throws {
        let clock = FrameClock()
        var frames = 0
        clock.onFrame = { _ in frames += 1 }
        clock.set(.after(0.02))
        try await Task.sleep(for: .milliseconds(300))
        #expect(frames == 1)
        clock.set(.after(0.1))
        clock.set(.stopped)
        try await Task.sleep(for: .milliseconds(300))
        #expect(frames == 1)
    }
}

@MainActor
struct MenuTests {
    @Test func menuActionsRunTheirClosure() {
        var runs = 0
        let item = MenuAction("Test") { runs += 1 }
        _ = item.target?.perform(item.action)
        #expect(runs == 1)
    }

    @Test func mainMenuKeepsStudioShortcuts() {
        let keys = MainMenu.make().items.flatMap { $0.submenu?.items ?? [] }.map(\.keyEquivalent)
        for key in ["q", "w", "c", "v"] { #expect(keys.contains(key)) }
    }
}
