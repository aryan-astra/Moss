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
        defer { pet.stop() }
        #expect(!pet.canPlaySound)
        let panel = try #require(NSApp.windows.first { $0 is OverlayPanel && !earlier.contains(ObjectIdentifier($0)) })
        let view = try #require(panel.contentView as? SpriteView)
        #expect(view.sprite.contents != nil)
        let onScreen = { NSScreen.screens.contains { $0.frame.intersects(panel.frame) } }
        #expect(onScreen())

        panel.setFrameOrigin(CGPoint(x: 90_000, y: 90_000))
        try await Task.sleep(for: .milliseconds(200))
        NotificationCenter.default.post(name: NSApplication.didChangeScreenParametersNotification, object: NSApp)
        try await Task.sleep(for: .milliseconds(300))
        #expect(onScreen())

        var settings = store.settings
        settings.sound = true
        settings.paused = true
        pet.apply(settings)
        #expect(!pet.canPlaySound)
        settings.visible = false
        settings.paused = false
        pet.apply(settings)
        #expect(!pet.canPlaySound)
        #expect(!panel.isVisible)
        #expect(view.sprite.contents == nil)

        settings.visible = true
        pet.apply(settings)
        #expect(view.sprite.contents != nil)
        pet.stop()
        #expect(view.sprite.contents == nil)
        pet.apply(settings)
        NotificationCenter.default.post(name: NSApplication.didChangeScreenParametersNotification, object: NSApp)
        #expect(!pet.canPlaySound)
        #expect(!panel.isVisible)
    }
}

@MainActor
struct PresenceTests {
    @Test func unlockCannotUndoSleepOrSessionSwitch() {
        let workspace = NotificationCenter(), session = NotificationCenter()
        let presence = Presence(workspace: workspace, session: session)
        var changes = 0
        presence.onChange = { changes += 1 }
        session.post(name: Notification.Name("com.apple.screenIsLocked"), object: nil)
        workspace.post(name: NSWorkspace.screensDidSleepNotification, object: nil)
        workspace.post(name: NSWorkspace.sessionDidResignActiveNotification, object: nil)
        session.post(name: Notification.Name("com.apple.screenIsUnlocked"), object: nil)
        #expect(presence.isAway)
        workspace.post(name: NSWorkspace.screensDidWakeNotification, object: nil)
        #expect(presence.isAway)
        #expect(changes == 1)
        workspace.post(name: NSWorkspace.sessionDidBecomeActiveNotification, object: nil)
        #expect(!presence.isAway)
        #expect(changes == 2)
    }

    @Test func wakingDoesNotUnlock() {
        let workspace = NotificationCenter(), session = NotificationCenter()
        let presence = Presence(workspace: workspace, session: session)
        workspace.post(name: NSWorkspace.screensDidSleepNotification, object: nil)
        session.post(name: Notification.Name("com.apple.screenIsLocked"), object: nil)
        workspace.post(name: NSWorkspace.screensDidWakeNotification, object: nil)
        #expect(presence.isAway)
        session.post(name: Notification.Name("com.apple.screenIsUnlocked"), object: nil)
        #expect(!presence.isAway)
    }
}

@MainActor
struct YarnPanelTests {
    private let bounds = CGRect(x: 0, y: 0, width: 900, height: 700)
    private var screens: ScreenGeometry { ScreenGeometry(frames: [bounds]) }
    private let brain: PetBrain

    init() {
        _ = NSApplication.shared
        var settings = PetSettings()
        settings.yarn = true
        settings.sound = false
        brain = PetBrain(settings: settings, bounds: bounds)
    }

    @Test func restoredBallTakesAStationaryClick() throws {
        let state = try #require(brain.advance(to: 0).yarn)
        let first = YarnPanels(brain: brain)
        first.draw(state, screens: screens, pointer: state.position)
        #expect(first.takesMouse)
        first.close()
        #expect(!first.takesMouse)

        let restored = YarnPanels(brain: brain)
        defer { restored.close() }
        restored.draw(state, screens: screens, pointer: state.position)
        #expect(restored.takesMouse)
        restored.clickBall(at: .zero)
        #expect(brain.advance(to: 0).yarn?.active == false)
        restored.clickBall(at: state.position)
        #expect(brain.advance(to: 0).yarn?.active == true)
    }

    @Test func dragUsesOriginalHitPointAndDropsOnCancellation() throws {
        let panels = YarnPanels(brain: brain)
        defer { panels.close() }
        let state = try #require(brain.advance(to: 0).yarn)
        panels.draw(state, screens: screens, pointer: state.position)
        let moved = CGPoint(x: state.position.x + 40, y: state.position.y + 30)
        panels.drag(.began, at: moved, translation: CGPoint(x: 40, y: -30), time: 0.01)
        #expect(panels.isHeld)
        #expect(brain.advance(to: 0.01).yarn?.position == moved)
        panels.drag(.cancelled, at: moved, time: 0.02)
        #expect(!panels.isHeld)
        #expect(brain.advance(to: 0.02).yarn?.active == false)

        panels.draw(brain.advance(to: 0.03).yarn, screens: screens, pointer: moved)
        panels.drag(.began, at: moved, time: 0.04)
        panels.drag(.changed, at: state.position, time: 0.05)
        panels.drag(.ended, at: state.position, time: 0.06)
        #expect(!panels.isHeld)
        #expect(brain.advance(to: 0.06).yarn?.active == true)
    }

    @Test func reducingMotionStopsDragAndDisablesToss() throws {
        let panels = YarnPanels(brain: brain)
        defer { panels.close() }
        let state = try #require(brain.advance(to: 0).yarn)
        panels.draw(state, screens: screens, pointer: state.position)
        panels.drag(.began, at: state.position, time: 0)
        var settings = brain.settings
        settings.reducedMotion = true
        brain.update(settings: settings)
        panels.draw(brain.advance(to: 0.1).yarn, screens: screens, pointer: nil)
        #expect(!panels.isHeld)
        #expect(!panels.takesMouse)
        #expect(!PetController.canToss(settings))
    }
}

@MainActor
struct BundleSmokeTests {
    @Test func rendersBundledRosterAndFindsClips() throws {
        try BundleSmokeTest.run()
    }

    @Test func noticesMissingAlternatePat() {
        #expect(throws: BundleSmokeTest.Failure.self) {
            try BundleSmokeTest.checkSounds { $0 == "cat-pat-2" ? nil : ResourceLocator.sound($0) }
        }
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
