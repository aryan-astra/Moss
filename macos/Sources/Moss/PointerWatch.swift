import AppKit
import MossCore

/// Mouse events from every app. Watching the mouse needs no permission, and
/// nothing can be changed or swallowed here. While Moss is resting, the only
/// thing that can wake it is a real event, so there is no polling.
@MainActor
final class PointerWatch {
    private static let presses: NSEvent.EventTypeMask = [
        .leftMouseDown, .rightMouseDown, .otherMouseDown,
        .leftMouseUp, .rightMouseUp, .otherMouseUp, .scrollWheel,
    ]
    private static let motion: NSEvent.EventTypeMask = [
        .mouseMoved, .leftMouseDragged, .rightMouseDragged, .otherMouseDragged,
    ]

    /// Buttons and wheel, in every app.
    var onPress: ((NSEvent) -> Void)?
    var onMotion: (() -> Void)?

    private var pressMonitors: [Any] = []
    private var motionMonitors: [Any] = []

    var watchesPresses = false {
        didSet {
            guard watchesPresses != oldValue else { return }
            if watchesPresses {
                pressMonitors = monitors(Self.presses) { [weak self] in self?.onPress?($0) }
            } else {
                Self.remove(&pressMonitors)
            }
        }
    }

    var watchesMotion = false {
        didSet {
            guard watchesMotion != oldValue else { return }
            if watchesMotion {
                motionMonitors = monitors(Self.motion) { [weak self] _ in self?.onMotion?() }
            } else {
                Self.remove(&motionMonitors)
            }
        }
    }

    private func monitors(_ mask: NSEvent.EventTypeMask, _ action: @escaping @MainActor (NSEvent) -> Void) -> [Any] {
        [
            NSEvent.addGlobalMonitorForEvents(matching: mask) { event in action(event) },
            NSEvent.addLocalMonitorForEvents(matching: mask) { event in
                action(event)
                return event
            },
        ].compactMap { $0 }
    }

    private static func remove(_ monitors: inout [Any]) {
        monitors.forEach(NSEvent.removeMonitor)
        monitors = []
    }
}
