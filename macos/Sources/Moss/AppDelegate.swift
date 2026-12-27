import AppKit
import MossArt
import MossCore
import MossStudio
import Observation

@MainActor
final class AppDelegate: NSObject, NSApplicationDelegate {
    private let store = SettingsStore()
    private var pet: PetController?
    private var menu: StatusMenu?
    private var studio: StudioWindow?
    private var hotKey: HotKey?

    func applicationDidFinishLaunching(_ notification: Notification) {
        guard !handOverToRunningCopy() else { return }
        let engine: ArtEngine
        do {
            engine = try ArtEngine.load()
        } catch {
            NSApp.activate()
            NSAlert(error: error).runModal()
            return NSApp.terminate(nil)
        }

        NSApp.mainMenu = MainMenu.make()
        let pet = PetController(store: store, engine: engine)
        self.pet = pet
        let actions = StudioActions(
            play: { [weak self] action in self?.showPet { $0.play(action) } },
            follow: { [weak self] in self?.showPet { $0.follow() } },
            home: { [weak self] in self?.showPet { $0.home() } },
            toss: { [weak self] in
                self?.store.settings.yarn = true
                self?.showPet { $0.toss() }
            },
            open: { NSWorkspace.shared.open($0.url) },
            launchAtLogin: { LoginItem.isEnabled },
            setLaunchAtLogin: { try LoginItem.set($0) })
        let studio = StudioWindow(store: store, engine: engine, actions: actions)
        self.studio = studio
        hotKey = HotKey { [weak self] in self?.store.settings.paused.toggle() }
        menu = StatusMenu(
            store: store, actions: actions, hasHotKey: hotKey != nil,
            openStudio: { studio.open() })

        observeSettings()
        // A pet with no window or Dock icon is easy to miss the first time.
        if store.isFirstRun {
            store.save()
            studio.open()
        }
    }

    /// Opening Moss again is how someone finds the studio without the menu bar.
    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        studio?.open()
        return false
    }

    func applicationWillTerminate(_ notification: Notification) {
        guard pet != nil else { return }
        store.save()
        hotKey?.unregister()
    }

    /// Asking for something the pet can't do while hidden or paused wakes it.
    private func showPet(then act: (PetController) -> Void) {
        store.settings.visible = true
        store.settings.paused = false
        guard let pet else { return }
        pet.apply(store.settings)
        act(pet)
    }

    private func observeSettings() {
        let settings = withObservationTracking {
            store.settings
        } onChange: { [weak self] in
            // This runs just before the change, so read the value afterwards.
            Task { @MainActor in self?.observeSettings() }
        }
        pet?.apply(settings)
        menu?.refresh()
    }

    /// A second copy, perhaps from another folder, opens the first one's studio.
    private func handOverToRunningCopy() -> Bool {
        guard let id = Bundle.main.bundleIdentifier,
              let other = NSRunningApplication.runningApplications(withBundleIdentifier: id)
                .first(where: { $0 != .current && !$0.isTerminated }),
              let url = other.bundleURL else { return false }
        NSWorkspace.shared.openApplication(at: url, configuration: .init()) { _, _ in
            Task { @MainActor in NSApp.terminate(nil) }
        }
        return true
    }
}
