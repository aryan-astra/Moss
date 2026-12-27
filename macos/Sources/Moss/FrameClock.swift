import AppKit
import QuartzCore

/// Calls back on the display's cadence while something moves, once after a
/// delay while the pet rests, and never at all when stopped.
@MainActor
final class FrameClock: NSObject {
    enum Pace: Equatable {
        case stopped, display
        case after(TimeInterval)
    }

    var onFrame: ((TimeInterval) -> Void)?
    private(set) var pace = Pace.stopped
    private var link: CADisplayLink?
    private var timer: Timer?

    /// The link follows the view from display to display.
    func attach(to view: NSView) {
        link?.invalidate()
        let link = view.displayLink(target: self, selector: #selector(tick))
        // Sixty is smooth for something this small, even on a 120 Hz display.
        link.preferredFrameRateRange = CAFrameRateRange(minimum: 30, maximum: 60, preferred: 60)
        link.isPaused = pace != .display
        link.add(to: .main, forMode: .common)
        self.link = link
    }

    func set(_ next: Pace) {
        if next == pace, next == .display || next == .stopped { return }
        pace = next
        timer?.invalidate()
        timer = nil
        link?.isPaused = next != .display
        guard case .after(let delay) = next else { return }
        let timer = Timer(timeInterval: max(0.001, delay), target: self,
                          selector: #selector(fire(_:)), userInfo: nil, repeats: false)
        timer.tolerance = delay * 0.1
        RunLoop.main.add(timer, forMode: .common)
        self.timer = timer
    }

    func invalidate() {
        set(.stopped)
        link?.invalidate()
        link = nil
    }

    @objc private func tick(_ link: CADisplayLink) { onFrame?(link.timestamp) }

    @objc private func fire(_ sender: Timer) {
        guard sender === timer else { return }
        timer = nil
        onFrame?(CACurrentMediaTime())
    }
}
