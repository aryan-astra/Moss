import AppKit
import MossArt
import MossCore

/// The ball has its own small window, which takes the mouse only while the
/// pointer is on the wool. The thread and shadow lie in one that never does.
@MainActor
final class YarnPanels: NSObject {
    private let brain: PetBrain
    private let renderer = YarnRenderer()
    private let ballView = BallView()
    private let threadView = SpriteView()
    private let ball: OverlayPanel
    private let thread: OverlayPanel
    private var center = CGPoint.zero
    private var radius = 0.0
    private var interactive = false
    var takesMouse: Bool { !ball.ignoresMouseEvents }

    private(set) var isHeld = false
    private var byMouse = false

    init(brain: PetBrain) {
        self.brain = brain
        ball = OverlayPanel(content: ballView)
        thread = OverlayPanel(content: threadView)
        super.init()
        ball.ignoresMouseEvents = true
        thread.ignoresMouseEvents = true
        // Lets a resting pet notice the pointer leaving the wool.
        ball.acceptsMouseMovedEvents = true
        ballView.addGestureRecognizer(NSClickGestureRecognizer(target: self, action: #selector(clicked(_:))))
        ballView.addGestureRecognizer(NSPanGestureRecognizer(target: self, action: #selector(panned(_:))))
    }

    func show(overFullScreen: Bool) {
        thread.show(overFullScreen: overFullScreen)
        ball.show(overFullScreen: overFullScreen)
    }

    func close() {
        letGo()
        ball.close()
        thread.close()
    }

    /// Drop the ball and leave the mouse alone until the next frame says otherwise.
    func letGo() {
        if isHeld { brain.yarnCancel() }
        isHeld = false
        interactive = false
        ball.ignoresMouseEvents = true
    }

    /// Tell the ball where the pointer is, on the y-down desktop.
    func aim(_ point: CGPoint) {
        let over = isHeld || hits(point)
        if ball.ignoresMouseEvents == over { ball.ignoresMouseEvents = !over }
    }

    private func hits(_ point: CGPoint) -> Bool {
        interactive && hypot(point.x - center.x, point.y - center.y) <= radius
    }

    func draw(_ state: YarnState?, screens: ScreenGeometry, pointer: CGPoint?) {
        guard let state, let renderer else { return letGo() }
        center = state.position
        radius = state.radius
        interactive = state.interactive
        // A restored panel can appear directly under a stationary cursor.
        if interactive, let pointer { aim(pointer) } else { letGo() }
        let scale = ball.backingScaleFactor
        // The ball's window takes the mouse, so it gets no room beyond the wool.
        for (layer, panel, sprite, room) in [
            (renderer.thread(state, scale: scale), thread, threadView.sprite, 48.0),
            (renderer.ball(state, scale: scale), ball, ballView.sprite, 0),
        ] {
            guard let layer else { continue }
            sprite.contents = layer.surface
            panel.place(sprite, at: layer.frame, room: room, within: brain.bounds, screens: screens)
        }
    }

    @objc private func clicked(_ click: NSClickGestureRecognizer) {
        guard let primary = NSScreen.screens.first else { return }
        let place = ball.convertPoint(toScreen: click.location(in: nil))
        clickBall(at: CGPoint(x: place.x, y: primary.frame.maxY - place.y))
    }

    func clickBall(at point: CGPoint) {
        guard !isHeld, hits(point) else { return }
        brain.toss()
    }

    @objc private func panned(_ pan: NSPanGestureRecognizer) {
        guard let primary = NSScreen.screens.first else { return letGo() }
        if pan.state == .began { byMouse = NSEvent.pressedMouseButtons & 1 != 0 }
        // The moving window may be one frame behind the mouse. A touch has
        // only window coordinates, so convert it through the current frame.
        // At recognition use the event location, so the initial offset and
        // translation come from the same instant even for a fast flick.
        let place = byMouse && pan.state != .began
            ? NSEvent.mouseLocation : ball.convertPoint(toScreen: pan.location(in: nil))
        let point = CGPoint(x: place.x, y: primary.frame.maxY - place.y)
        let delta = pan.translation(in: nil)
        drag(pan.state, at: point, translation: delta, time: CACurrentMediaTime())
    }

    func drag(_ state: NSGestureRecognizer.State, at point: CGPoint, translation: CGPoint = .zero, time: TimeInterval) {
        switch state {
        case .began:
            // AppKit recognizes a pan after some travel. Hit-test where it
            // started, accounting for the inverted desktop y axis.
            let start = CGPoint(x: point.x - translation.x, y: point.y + translation.y)
            guard hits(start) else { return }
            isHeld = true
            brain.yarnGrab(at: start, time: time)
            brain.yarnDrag(at: point, time: time)
        // Pausing in the middle of a drag has already dropped the ball.
        case _ where !isHeld: break
        case .changed:
            brain.yarnDrag(at: point, time: time)
        case .ended:
            isHeld = false
            brain.yarnRelease(at: point, time: time)
        case .cancelled, .failed:
            isHeld = false
            brain.yarnCancel()
        default: break
        }
    }
}

/// Takes a press straight away, even though its window never becomes active.
private final class BallView: SpriteView {
    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
}
