import AppKit
import MossArt
import MossCore
import MossStudio
import Observation

@MainActor
final class AppDelegate: NSObject, NSApplicationDelegate {
    private let store = SettingsStore()
    private lazy var insights = Insights(paused: store.settings.paused)
    private var pet: PetController?
    private var menu: StatusMenu?
    private var studio: StudioWindow?
    private var hotKey: HotKey?

    func applicationDidFinishLaunching(_ notification: Notification) {
        guard !handOverToRunningCopy() else { return }
        start()
    }

    private func start() {
        let startup = insights.startTiming()
        let engine: ArtEngine
        do {
            engine = try ArtEngine.load()
        } catch {
            NSApp.activate()
            NSAlert(error: error).runModal()
            return NSApp.terminate(nil)
        }

        NSApp.mainMenu = MainMenu.make()
        let pet = PetController(store: store, engine: engine, insights: insights.available ? insights : nil)
        self.pet = pet
        if insights.available {
            insights.launched(pet: store.settings.pet)
            store.onChange = { [insights] previous, next in
                insights.setPaused(next.paused)
                if previous.pet != next.pet { insights.companionChanged(to: next.pet) }
                if !previous.yarn && next.yarn { insights.yarnStarted() }
            }
        }
        let actions = StudioActions(
            play: { [weak self] action in self?.showPet { $0.play(action) } },
            follow: { [weak self] in self?.showPet { $0.follow() } },
            home: { [weak self] in self?.showPet { $0.home() } },
            toss: { [weak self] in
                guard let self, PetController.canToss(store.settings) else { return }
                store.settings.yarn = true
                showPet { $0.toss() }
            },
            open: { NSWorkspace.shared.open($0.url) },
            launchAtLogin: { LoginItem.isEnabled },
            setLaunchAtLogin: { [insights] enabled in
                do { try LoginItem.set(enabled) }
                catch {
                    insights.handled(.app)
                    throw error
                }
            },
            desktopCanPlaySound: { [weak self] in self?.pet?.canPlaySound == true },
            insights: insights)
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
        if let startup { insights.record(.startup, since: startup) }
    }

    /// Opening Moss again is how someone finds the studio without the menu bar.
    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        studio?.open()
        return false
    }

    func applicationWillTerminate(_ notification: Notification) {
        guard pet != nil else { return }
        insights.setPaused(true)
        store.save()
        hotKey?.unregister()
        pet?.stop()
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

    /// A bundle identifier alone doesn't establish the identity of another
    /// install. Only reopen our own path, and only yield to an older instance.
    private func handOverToRunningCopy() -> Bool {
        guard let id = Bundle.main.bundleIdentifier else { return false }
        let url = Bundle.main.bundleURL.standardizedFileURL
        let current = NSRunningApplication.current
        let older = NSRunningApplication.runningApplications(withBundleIdentifier: id).filter { app in
            guard app != current, !app.isTerminated, app.bundleURL?.standardizedFileURL == url else { return false }
            if let a = app.launchDate, let b = current.launchDate, a != b { return a < b }
            return app.processIdentifier < current.processIdentifier
        }
        guard !older.isEmpty else { return false }
        NSWorkspace.shared.openApplication(at: url, configuration: .init()) { [weak self] app, error in
            Task { @MainActor in
                if error == nil, let app, !app.isTerminated, older.contains(app) {
                    NSApp.terminate(nil)
                } else {
                    self?.start()
                }
            }
        }
        return true
    }
}
