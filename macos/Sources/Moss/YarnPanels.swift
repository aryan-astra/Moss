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
    private var pointer = CGPoint(x: CGFloat.infinity, y: 0)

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
        // Zero seconds makes this a plain press: down, every movement, then up.
        let press = NSPressGestureRecognizer(target: self, action: #selector(pressed))
        press.minimumPressDuration = 0
        press.allowableMovement = .greatestFiniteMagnitude
        ballView.addGestureRecognizer(press)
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
        pointer = point
        let over = isHeld || (interactive && hypot(point.x - center.x, point.y - center.y) <= radius)
        if ball.ignoresMouseEvents == over { ball.ignoresMouseEvents = !over }
    }

    func draw(_ state: YarnState?, screens: ScreenGeometry) {
        guard let state, let renderer else { return }
        center = state.position
        radius = state.radius
        interactive = state.interactive
        aim(pointer)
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

    @objc private func pressed(_ press: NSPressGestureRecognizer) {
        guard let primary = NSScreen.screens.first else { return }
        if press.state == .began { byMouse = NSEvent.pressedMouseButtons & 1 != 0 }
        // The window moves with the ball, so a place inside it can be a frame
        // old. The mouse has a place on the screen. A touch only has the window.
        let place = byMouse ? NSEvent.mouseLocation : ball.convertPoint(toScreen: press.location(in: nil))
        let point = CGPoint(x: place.x, y: primary.frame.maxY - place.y)
        let now = CACurrentMediaTime()
        switch press.state {
        case .began:
            // The window is square and the wool is round.
            guard hypot(point.x - center.x, point.y - center.y) <= radius + 2 else { return }
            isHeld = true
            brain.yarnGrab(at: point, time: now)
        // Pausing in the middle of a drag has already dropped the ball.
        case _ where !isHeld: break
        case .changed:
            brain.yarnDrag(at: point, time: now)
        case .ended:
            isHeld = false
            brain.yarnRelease(at: point, time: now)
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
