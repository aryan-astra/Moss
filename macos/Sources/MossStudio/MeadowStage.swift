import AppKit
import MossArt
import MossCore
import QuartzCore

/// Shows the preview's frames as plain layers. It draws on the display's
/// cadence while something moves, and stops when nobody can see it.
@MainActor
final class MeadowStage: NSView {
    let preview: MeadowPet
    private let backdrop = CALayer(), thread = CALayer(), pet = CALayer(), ball = CALayer()
    private var link: CADisplayLink?
    private var timer: Timer?
    private var painted: Backdrop?
    private var scrolling: Any?

    private struct Backdrop: Equatable {
        var size: CGSize, scale: Double, night: Bool
    }

    init(preview: MeadowPet) {
        self.preview = preview
        super.init(frame: .zero)
        wantsLayer = true
        layerContentsRedrawPolicy = .never
        layer?.masksToBounds = true
        for child in [backdrop, thread, pet, ball] {
            // Every change is a finished frame, so nothing should fade or slide.
            child.actions = ["contents": NSNull(), "position": NSNull(), "bounds": NSNull(), "hidden": NSNull()]
            layer?.addSublayer(child)
        }
        setAccessibilityElement(false)
        preview.stage = self
    }

    @available(*, unavailable)
    required init?(coder: NSCoder) { fatalError("init(coder:) is not used") }

    override var isFlipped: Bool { true }

    // MARK: Visibility

    override func viewWillMove(toWindow newWindow: NSWindow?) {
        super.viewWillMove(toWindow: newWindow)
        if let window {
            NotificationCenter.default.removeObserver(
                self, name: NSWindow.didChangeOcclusionStateNotification, object: window)
        }
        guard newWindow == nil else { return }
        // The link retains its target, so it has to go with the window.
        link?.invalidate()
        link = nil
        suspend()
    }

    override func viewDidMoveToWindow() {
        super.viewDidMoveToWindow()
        guard let window else { return }
        // Reparenting within a window can call this again without a detach.
        if link == nil {
            let link = displayLink(target: self, selector: #selector(tick))
            link.preferredFrameRateRange = CAFrameRateRange(minimum: 30, maximum: 60, preferred: 60)
            link.isPaused = true
            link.add(to: .main, forMode: .common)
            self.link = link
        }
        NotificationCenter.default.addObserver(
            self, selector: #selector(occlusionChanged), name: NSWindow.didChangeOcclusionStateNotification, object: window)
        updateVisibility()
    }

    override func viewDidHide() {
        super.viewDidHide()
        updateVisibility()
    }

    override func viewDidUnhide() {
        super.viewDidUnhide()
        updateVisibility()
    }

    @objc private func occlusionChanged(_ notification: Notification) { updateVisibility() }

    private func updateVisibility() {
        let visible = window?.occlusionState.contains(.visible) == true && !isHiddenOrHasHiddenAncestor
        guard visible else { return suspend() }
        watchScrolling(true)
        preview.brain.suspended = false
        paintBackdrop()
    }

    /// A hidden meadow may stay mounted for the entire menu bar session.
    /// Release both the renderers' workspaces and the layers' last frames.
    private func suspend() {
        rest()
        watchScrolling(false)
        preview.cancelPress()
        preview.brain.suspended = true
        preview.renderer.purge()
        preview.yarnRenderer?.purge()
        for layer in [backdrop, thread, pet, ball] { layer.contents = nil }
        painted = nil
    }

    // MARK: Clock

    var isRunning: Bool { link?.isPaused == false || timer != nil }

    func wake() {
        guard !preview.brain.suspended, let link else { return rest() }
        timer?.invalidate()
        timer = nil
        link.isPaused = false
    }

    private func rest() {
        timer?.invalidate()
        timer = nil
        link?.isPaused = true
    }

    @objc private func tick(_ link: CADisplayLink) {
        guard link === self.link, !link.isPaused else { return }
        show(at: link.timestamp)
    }

    @objc private func fire(_ timer: Timer) {
        guard timer === self.timer else { return }
        self.timer = nil
        show(at: CACurrentMediaTime())
    }

    private func schedule(_ next: NextFrame) {
        switch next {
        case .display: wake()
        case .idle: rest()
        case .after(let delay):
            rest()
            let timer = Timer(timeInterval: max(0.001, delay), target: self, selector: #selector(fire), userInfo: nil, repeats: false)
            timer.tolerance = delay * 0.1
            RunLoop.main.add(timer, forMode: .common)
            self.timer = timer
        }
    }

    private func show(at time: TimeInterval) {
        let scale = window?.backingScaleFactor ?? 2
        let frame = preview.advance(to: time)
        CATransaction.begin()
        CATransaction.setDisableActions(true)
        if frame.size > 0, let picture = try? preview.renderer.render(frame, settings: preview.brain.settings, scale: scale) {
            pet.contents = picture.surface
            pet.frame = CGRect(origin: preview.brain.painted(picture.anchors), size: picture.size)
            pet.isHidden = false
        } else {
            pet.isHidden = true
        }
        if let yarn = frame.yarn {
            show(preview.yarnRenderer?.thread(yarn, scale: scale), in: thread)
            show(preview.yarnRenderer?.ball(yarn, scale: scale), in: ball)
        } else if thread.contents != nil || ball.contents != nil {
            thread.contents = nil
            ball.contents = nil
            preview.yarnRenderer?.purge()
        }
        CATransaction.commit()
        schedule(frame.nextFrame)
    }

    private func show(_ yarn: YarnLayer?, in layer: CALayer) {
        layer.isHidden = yarn == nil
        guard let yarn else { return }
        layer.contents = yarn.surface
        layer.frame = yarn.frame
    }

    // MARK: Scenery

    override func layout() {
        super.layout()
        placeBounds()
        paintBackdrop()
    }

    /// The pet walks on the grass, with its head free to reach above the horizon.
    func placeBounds() {
        let top = max(0, bounds.height * MeadowPainter.horizon - preview.brain.settings.size)
        preview.brain.setBounds(CGRect(x: 0, y: top, width: bounds.width, height: max(0, bounds.height - top)))
    }

    override func viewDidChangeEffectiveAppearance() {
        super.viewDidChangeEffectiveAppearance()
        paintBackdrop()
    }

    override func viewDidChangeBackingProperties() {
        super.viewDidChangeBackingProperties()
        paintBackdrop()
        wake()
    }

    override func viewDidEndLiveResize() {
        super.viewDidEndLiveResize()
        paintBackdrop()
    }

    private func paintBackdrop() {
        guard !preview.brain.suspended, let window, bounds.width > 0, bounds.height > 0 else { return }
        CATransaction.begin()
        CATransaction.setDisableActions(true)
        defer { CATransaction.commit() }
        backdrop.frame = bounds
        // Stretch the last picture during a drag, then draw it properly.
        if inLiveResize, painted != nil { return }
        let next = Backdrop(
            size: bounds.size, scale: window.backingScaleFactor,
            night: effectiveAppearance.bestMatch(from: [.aqua, .darkAqua]) == .darkAqua)
        guard next != painted else { return }
        painted = next
        backdrop.contents = MeadowPainter.image(
            width: next.size.width, height: next.size.height, scale: next.scale, night: next.night)
    }

    // MARK: Input

    // Clicks and drags are SwiftUI gestures on a clear view in front, so touches
    // from an iPad work too. SwiftUI has no scroll wheel, so watch for it here.
    override func hitTest(_ point: NSPoint) -> NSView? { nil }

    private func watchScrolling(_ watch: Bool) {
        guard watch != (scrolling != nil) else { return }
        if let scrolling { NSEvent.removeMonitor(scrolling) }
        scrolling = !watch ? nil : NSEvent.addLocalMonitorForEvents(matching: .scrollWheel) { [weak self] event in
            MainActor.assumeIsolated { self?.scroll(event) }
            return event
        }
    }

    func scroll(_ event: NSEvent) {
        guard event.window === window, bounds.contains(convert(event.locationInWindow, from: nil)),
              !event.modifierFlags.contains(.control) else { return }
        let step = event.hasPreciseScrollingDeltas ? 1.0 : 16
        preview.scroll(dx: -event.scrollingDeltaX * step, dy: -event.scrollingDeltaY * step)
    }
}
