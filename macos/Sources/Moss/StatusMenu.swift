import AppKit
import MossCore
import MossStudio

/// The menu bar item. Its state is read from the settings each time it opens.
@MainActor
final class StatusMenu: NSObject, NSMenuDelegate {
    private let store: SettingsStore
    private let actions: StudioActions
    private let openStudio: () -> Void
    private let hasHotKey: Bool
    private let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)

    init(store: SettingsStore, actions: StudioActions, hasHotKey: Bool,
         openStudio: @escaping () -> Void) {
        self.store = store
        self.actions = actions
        self.hasHotKey = hasHotKey
        self.openStudio = openStudio
        super.init()
        let image = NSImage(systemSymbolName: "pawprint.fill", accessibilityDescription: "Moss")
        image?.isTemplate = true
        item.button?.image = image
        let menu = NSMenu()
        menu.delegate = self
        item.menu = menu
        refresh()
    }

    /// Dim the paw while the pet is away or paused.
    func refresh() {
        let settings = store.settings
        item.button?.appearsDisabled = settings.paused || !settings.visible
        item.button?.toolTip = settings.paused ? "Moss is paused" : "Moss"
    }

    func menuNeedsUpdate(_ menu: NSMenu) {
        let settings = store.settings
        menu.removeAllItems()
        menu.addItem(MenuAction("Open Studio…") { [openStudio] in openStudio() })
        menu.addItem(.separator())
        menu.addItem(toggle(settings.visible ? "Hide Pet" : "Show Pet", \.visible, marked: false))
        let pause = toggle(settings.paused ? "Resume" : "Pause", \.paused, marked: false)
        if hasHotKey {
            pause.keyEquivalent = "m"
            pause.keyEquivalentModifierMask = [.control, .option, .shift]
        }
        menu.addItem(pause)
        menu.addItem(.separator())

        let companion = NSMenu()
        for group in PetCatalog.groups {
            let pets = NSMenu()
            for pet in group.pets {
                let choice = MenuAction(pet.label) { [store] in store.settings.pet = pet.id }
                choice.state = pet.id == settings.pet ? .on : .off
                pets.addItem(choice)
            }
            let heading = submenu(group.title, pets)
            heading.state = group.pets.contains { $0.id == settings.pet } ? .mixed : .off
            companion.addItem(heading)
        }
        menu.addItem(submenu("Companion", companion))

        let style = NSMenu()
        for (title, variant) in [("Original", Variant.original), ("Anime", .anime)] {
            let choice = MenuAction(title) { [store] in store.settings.variant = variant }
            choice.state = variant == settings.variant ? .on : .off
            style.addItem(choice)
        }
        menu.addItem(submenu("Style", style))

        let play = NSMenu()
        for (title, action) in [
            ("Pat", PetAction.pat), ("Wave", .wave), ("Speak", .speak), ("Dance", .dance), ("Jump", .jump),
            ("Roll", .roll), ("Get Dizzy", .dizzy), ("Look Busy", .busy), ("Sit Still", .idle), ("Sleep", .sleep),
        ] {
            play.addItem(MenuAction(title) { [actions] in actions.play(action) })
        }
        menu.addItem(submenu("Actions", play))
        menu.addItem(MenuAction("Follow Pointer") { [actions] in actions.follow() })
        menu.addItem(MenuAction("Come Home") { [actions] in actions.home() })
        menu.addItem(.separator())

        menu.addItem(toggle("Yarn Ball", \.yarn))
        if PetController.canToss(settings) {
            menu.addItem(MenuAction("Toss Yarn") { [actions] in actions.toss() })
        }
        menu.addItem(toggle("Sound", \.sound))
        let login = MenuAction("Launch at Login") { [actions] in
            do {
                try actions.setLaunchAtLogin(!actions.launchAtLogin())
            } catch {
                NSApp.activate()
                NSAlert(error: error).runModal()
            }
        }
        login.state = actions.launchAtLogin() ? .on : .off
        menu.addItem(login)
        menu.addItem(.separator())

        for (title, link) in [("GitHub", StudioLink.github), ("Moss on the Web", .web), ("Support Moss", .donate)] {
            menu.addItem(MenuAction(title) { [actions] in actions.open(link) })
        }
        menu.addItem(MenuAction("About Moss") {
            NSApp.activate()
            NSApp.orderFrontStandardAboutPanel()
        })
        menu.addItem(MenuAction("Quit Moss") { NSApp.terminate(nil) })
    }

    private func toggle(_ title: String, _ path: WritableKeyPath<PetSettings, Bool>, marked: Bool = true) -> NSMenuItem {
        let item = MenuAction(title) { [store] in store.settings[keyPath: path].toggle() }
        item.state = marked && store.settings[keyPath: path] ? .on : .off
        return item
    }

    private func submenu(_ title: String, _ menu: NSMenu) -> NSMenuItem {
        let item = NSMenuItem(title: title, action: nil, keyEquivalent: "")
        item.submenu = menu
        return item
    }
}

/// A menu item that runs a closure.
@MainActor
final class MenuAction: NSMenuItem {
    private let run: () -> Void

    init(_ title: String, run: @escaping () -> Void) {
        self.run = run
        super.init(title: title, action: #selector(perform as () -> Void), keyEquivalent: "")
        target = self
    }

    @available(*, unavailable)
    required init(coder: NSCoder) { fatalError("Not used") }

    @objc private func perform() { run() }
}
