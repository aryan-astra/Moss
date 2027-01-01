import AppKit
import MossArt
import MossCore

/// Joins the brain, the painter and the windows. Work happens only on frames
/// the brain asked for, or when a real event arrives.
@MainActor
final class PetController {
    /// Keep sampling this long after the pointer stops, so a pause in the
    /// middle of a movement doesn't bounce between the display and the monitors.
    private static let settle = 0.25

    /// The user's own settings, before the system's Reduce Motion is added.
    private var stored: PetSettings
    private var settings: PetSettings
    private var screens: ScreenGeometry

    private let brain: PetBrain
    private let renderer: PetRenderer
    private let insights: Insights?
    private let sound = SoundPlayer()
    private let clock = FrameClock()
    private let watch = PointerWatch()
    let presence = Presence()
    private var observers: [(NotificationCenter, any NSObjectProtocol)] = []
    private var stopped = false

    private let picture = SpriteView()
    private let panel: OverlayPanel
    private var yarn: YarnPanels?

    /// A full-screen app hides the pet unless the user asked otherwise.
    private var covered = false
    private var pointer = CGPoint(x: CGFloat.infinity, y: 0)
    private var lastMotion = 0.0
    /// When the brain wants its next frame. Infinity means not until something happens.
    private var due = 0.0
    private var reportedFailure = false

    init(store: SettingsStore, engine: ArtEngine, insights: Insights? = nil) {
        self.insights = insights
        stored = store.settings
        settings = Self.effective(stored)
        screens = Self.currentScreens()
        let index = screens.index(at: NSEvent.mouseLocation)
        brain = PetBrain(settings: settings, bounds: index.map { [screens] in screens.flip(screens.frames[$0]) } ?? .zero)
        renderer = PetRenderer(engine: engine)
        panel = OverlayPanel(content: picture)
        panel.ignoresMouseEvents = true
        clock.attach(to: picture)

        brain.onSound = { [weak self] cue in
            guard let self else { return }
            sound.play(cue, pet: settings.pet)
        }
        brain.onSilence = { [weak self] in self?.sound.stop() }
        brain.onWake = { [weak self] in self?.wake() }
        clock.onFrame = { [weak self] in self?.tick($0) }
        watch.onPress = { [weak self] in self?.press($0) }
        watch.onMotion = { [weak self] in self?.moved() }
        presence.onChange = { [weak self] in self?.refresh() }
        observe(NSApplication.didChangeScreenParametersNotification) { $0.screensChanged() }
        observe(NSWindow.didChangeOcclusionStateNotification, object: panel) { $0.occlusionChanged() }
        let workspace = NSWorkspace.shared.notificationCenter
        observe(NSWorkspace.accessibilityDisplayOptionsDidChangeNotification, center: workspace) { $0.apply($0.stored) }
        refresh()
    }

    isolated deinit { stop() }

    func stop() {
        guard !stopped else { return }
        stopped = true
        presence.onChange = nil
        brain.onWake = nil
        brain.onSilence = nil
        brain.onSound = nil
        brain.suspended = true
        sound.stop()
        for (center, observer) in observers { center.removeObserver(observer) }
        observers.removeAll()
        watch.watchesMotion = false
        watch.watchesPresses = false
        clock.invalidate()
        yarn?.close()
        yarn = nil
        panel.close()
        clearPicture()
    }

    // MARK: Commands

    func apply(_ next: PetSettings) {
        guard !stopped else { return }
        stored = next
        settings = Self.effective(next)
        brain.update(settings: settings)
        refresh()
    }

    func play(_ action: PetAction) { brain.play(action) }
    func follow() { brain.follow() }
    func home() { brain.home() }
    func toss() { brain.toss() }

    static func canToss(_ settings: PetSettings) -> Bool { !effective(settings).reducedMotion }
    var canPlaySound: Bool { running && settings.sound }

    private static func effective(_ settings: PetSettings) -> PetSettings {
        var settings = settings
        if NSWorkspace.shared.accessibilityDisplayShouldReduceMotion { settings.reducedMotion = true }
        return settings
    }

    // MARK: Running and resting

    private var shown: Bool { !stopped && settings.visible && !presence.isAway && !screens.frames.isEmpty }
    private var running: Bool { shown && !covered && !settings.paused }
    /// With motion reduced and no ball to grab, the pointer's place never matters.
    private var tracksPointer: Bool { !settings.reducedMotion }

    /// Bring the windows, monitors and clock in line with the current state.
    private func refresh(moved: Bool = false) {
        if !shown { covered = false }
        if !running || !tracksPointer { yarn?.letGo() }
        brain.suspended = !shown || covered
        let hasYarn = shown && settings.yarn
        if !hasYarn { yarn?.close() }
        // Place windows before they appear or change display. The display link
        // never fires for a window with no size, or one off every display, so
        // waiting for it could strand the pet.
        if shown, !covered, moved || !panel.isVisible || hasYarn && yarn == nil {
            if hasYarn, yarn == nil { yarn = YarnPanels(brain: brain) }
            draw(CACurrentMediaTime())
        }
        if !hasYarn { yarn = nil }
        if shown {
            panel.show(overFullScreen: settings.showOverFullScreen)
            yarn?.show(overFullScreen: settings.showOverFullScreen)
        } else {
            panel.orderOut(nil)
            clearPicture()
        }
        watch.watchesPresses = running
        // While covered, only a trip to another display can bring the pet back.
        watch.watchesMotion = tracksPointer && shown && covered && !settings.paused && screens.frames.count > 1
        wake()
    }

    private func clearPicture() {
        picture.sprite.contents = nil
        renderer.purge()
    }

    /// A paused pet still gets one frame, so a new look shows at once.
    private func wake() {
        guard shown, !covered else { return clock.set(.stopped) }
        due = 0
        watch.watchesMotion = false
        clock.set(.display)
    }

    private func moved() {
        guard shown, !settings.paused, tracksPointer else { return }
        let location = NSEvent.mouseLocation
        guard !covered else { return follow(location) }
        yarn?.aim(screens.flip(location))
        lastMotion = CACurrentMediaTime()
        watch.watchesMotion = false
        clock.set(.display)
    }

    private func tick(_ now: TimeInterval) {
        guard running else {
            if shown, !covered { draw(now) }
            return clock.set(.stopped)
        }
        if tracksPointer { sample(now) }
        if due <= now { draw(now) }
        if due <= now || (tracksPointer && now - lastMotion < Self.settle) || yarn?.isHeld == true {
            clock.set(.display)
        } else {
            clock.set(due.isFinite ? .after(due - now) : .stopped)
            watch.watchesMotion = tracksPointer
        }
    }

    private func draw(_ now: TimeInterval) {
        // The brain may ask for another frame while making this one.
        due = .infinity
        let frame = brain.advance(to: now)
        switch frame.nextFrame {
        case .display: due = 0
        case .after(let delay): due = min(due, now + delay)
        case .idle: break
        }
        guard frame.size > 0 else { return }
        do {
            let start = insights?.startTiming()
            let drawn = try renderer.render(frame, settings: settings, scale: panel.backingScaleFactor)
            let corner = brain.painted(drawn.anchors)
            CATransaction.begin()
            CATransaction.setDisableActions(true)
            // Setting the same surface again tells Core Animation it was redrawn.
            picture.sprite.contents = drawn.surface
            panel.place(
                picture.sprite, at: CGRect(origin: corner, size: drawn.size), room: 48,
                within: brain.bounds, screens: screens)
            yarn?.draw(frame.yarn, screens: screens, pointer: frame.yarn?.interactive == true
                ? screens.flip(NSEvent.mouseLocation) : nil)
            CATransaction.commit()
            if let start { insights?.record(.frame, since: start) }
        } catch {
            if !reportedFailure {
                NSLog("Moss could not draw the pet: %@", "\(error)")
                insights?.handled(.renderer)
                reportedFailure = true
            }
        }
    }

    private func occlusionChanged() {
        let hidden = shown && !panel.occlusionState.contains(.visible)
        guard hidden != covered else { return }
        covered = hidden
        refresh()
    }

    // MARK: Input

    private func sample(_ now: TimeInterval) {
        let location = NSEvent.mouseLocation
        let point = screens.flip(location)
        yarn?.aim(point)
        guard location != pointer else {
            brain.stationaryPointer(pressed: NSEvent.pressedMouseButtons != 0, at: now)
            return
        }
        lastMotion = now
        pointer = location
        follow(location)
        if yarn?.isHeld == true { return }
        brain.pointer(PointerEvent(.move(pressed: NSEvent.pressedMouseButtons != 0), at: point), at: now)
    }

    /// Let the pet walk onto the display the pointer went to.
    private func follow(_ location: CGPoint) {
        guard yarn?.isHeld != true, let index = screens.index(at: location) else { return }
        let next = screens.flip(screens.frames[index])
        guard next != brain.bounds else { return }
        brain.setBounds(next)
        guard covered else { return }
        // Try the new display. If that one is covered too, AppKit says so again.
        covered = false
        refresh(moved: true)
    }

    private func press(_ event: NSEvent) {
        // Events from other apps have no window. A click in the studio or on the
        // ball belongs there, not to the pet on the desktop.
        guard running, event.window == nil else { return }
        let kind: PointerEvent.Kind
        switch event.type {
        case .scrollWheel:
            if event.modifierFlags.contains(.control) { return }
            let scale = event.hasPreciseScrollingDeltas ? -1.0 : -16
            kind = .wheel(dx: event.scrollingDeltaX * scale, dy: event.scrollingDeltaY * scale)
        case .leftMouseDown: kind = .down(.left)
        case .leftMouseUp: kind = .up(.left)
        case .rightMouseDown: kind = .down(.right)
        case .rightMouseUp: kind = .up(.right)
        case .otherMouseDown where event.buttonNumber == 2: kind = .down(.middle)
        case .otherMouseUp where event.buttonNumber == 2: kind = .up(.middle)
        default: return
        }
        // With no window, the location is already in screen points.
        let location = event.locationInWindow
        // A pet that isn't walking stays on its display.
        if tracksPointer { follow(location) }
        brain.pointer(PointerEvent(kind, at: screens.flip(location)), at: event.timestamp)
    }

    // MARK: Displays

    private static func currentScreens() -> ScreenGeometry {
        ScreenGeometry(frames: NSScreen.screens.map(\.frame))
    }

    private func screensChanged() {
        yarn?.letGo()
        screens = Self.currentScreens()
        if let index = screens.index(at: NSEvent.mouseLocation) {
            brain.setBounds(screens.flip(screens.frames[index]))
        }
        covered = false
        refresh(moved: true)
    }

    private func observe(
        _ name: Notification.Name, object: AnyObject? = nil, center: NotificationCenter = .default,
        _ action: @escaping @MainActor (PetController) -> Void
    ) {
        let token = center.addObserver(forName: name, object: object, queue: .main) { [weak self] _ in
            MainActor.assumeIsolated {
                if let self, !self.stopped { action(self) }
            }
        }
        observers.append((center, token))
    }
}
