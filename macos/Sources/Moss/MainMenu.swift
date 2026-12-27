import AppKit

/// Moss never shows this menu bar, but its shortcuts work in the studio.
@MainActor
enum MainMenu {
    static func make() -> NSMenu {
        let menus: [(String, [(String, Selector, String)])] = [
            ("Moss", [("Quit Moss", #selector(NSApplication.terminate), "q")]),
            ("File", [("Close", #selector(NSWindow.performClose), "w")]),
            ("Edit", [
                ("Undo", Selector(("undo:")), "z"), ("Redo", Selector(("redo:")), "Z"),
                ("Cut", #selector(NSText.cut), "x"), ("Copy", #selector(NSText.copy(_:)), "c"),
                ("Paste", #selector(NSText.paste), "v"), ("Select All", #selector(NSText.selectAll), "a"),
            ]),
            ("Window", [("Minimize", #selector(NSWindow.performMiniaturize), "m")]),
        ]
        let main = NSMenu()
        for (title, items) in menus {
            let menu = NSMenu(title: title)
            for (name, action, key) in items { menu.addItem(withTitle: name, action: action, keyEquivalent: key) }
            main.addItem(withTitle: title, action: nil, keyEquivalent: "").submenu = menu
        }
        return main
    }
}
