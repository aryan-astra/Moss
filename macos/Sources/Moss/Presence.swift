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

    override init() {
        super.init()
        let workspace = NSWorkspace.shared.notificationCenter
        let session = DistributedNotificationCenter.default()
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

    @objc private func screensSlept() { away.insert(.asleep) }
    @objc private func screensWoke() { away.remove(.asleep) }
    @objc private func sessionLeft() { away.insert(.switched) }
    @objc private func sessionReturned() { away.remove(.switched) }
    @objc private func locked() { away.insert(.locked) }
    // Unlocking proves the screen is on and in use, whatever else was missed.
    @objc private func unlocked() { away = [] }
}
