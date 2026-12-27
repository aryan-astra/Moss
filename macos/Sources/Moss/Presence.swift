import AppKit

/// Knows when nobody can see the screen, so the pet can stop completely.
@MainActor
final class Presence: NSObject {
    private struct Away: OptionSet {
        let rawValue: Int
        static let locked = Away(rawValue: 1)
        static let asleep = Away(rawValue: 2)
        static let switched = Away(rawValue: 4)
    }

    var onChange: (() -> Void)?
    var isAway: Bool { !away.isEmpty }

    private var away: Away = [] {
        didSet { if away.isEmpty != oldValue.isEmpty { onChange?() } }
    }

    private let workspace: NotificationCenter
    private let session: NotificationCenter

    init(workspace: NotificationCenter = NSWorkspace.shared.notificationCenter,
         session: NotificationCenter = DistributedNotificationCenter.default()) {
        self.workspace = workspace
        self.session = session
        super.init()
        for (center, name, action) in [
            (workspace, NSWorkspace.screensDidSleepNotification, #selector(screensSlept)),
            (workspace, NSWorkspace.screensDidWakeNotification, #selector(screensWoke)),
            (workspace, NSWorkspace.sessionDidResignActiveNotification, #selector(sessionLeft)),
            (workspace, NSWorkspace.sessionDidBecomeActiveNotification, #selector(sessionReturned)),
            (session, Notification.Name("com.apple.screenIsLocked"), #selector(locked)),
            (session, Notification.Name("com.apple.screenIsUnlocked"), #selector(unlocked)),
        ] as [(NotificationCenter, Notification.Name, Selector)] {
            center.addObserver(self, selector: action, name: name, object: nil)
        }
    }

    isolated deinit {
        workspace.removeObserver(self)
        session.removeObserver(self)
    }

    @objc private func screensSlept(_ note: Notification) { away.insert(.asleep) }
    @objc private func screensWoke(_ note: Notification) { away.remove(.asleep) }
    @objc private func sessionLeft(_ note: Notification) { away.insert(.switched) }
    @objc private func sessionReturned(_ note: Notification) { away.remove(.switched) }
    @objc private func locked(_ note: Notification) { away.insert(.locked) }
    // Distributed notifications can arrive late. Never let one override the
    // separate sleep and session-switch state reported by the workspace.
    @objc private func unlocked(_ note: Notification) { away.remove(.locked) }
}
