import Foundation

/// Decides what the pet does. A port of the element in getmoss moss-pet.js
/// without any drawing. Every point in and out is on one desktop plane with
/// y pointing down, whose origin may lie outside `bounds`. Inside, the top
/// left of `bounds` is zero. All times come from one steady clock.
@MainActor
public final class PetBrain {
    private struct PrimaryPress {
        var x, y: Double
        var dragging = false
        var pat: Bool
    }
    private struct Target { var x, y, stopX, stopY: Double }
    private enum Touch { case move, down(PointerEvent.Button), click }

    public private(set) var settings: PetSettings
    public private(set) var bounds: CGRect
    public private(set) var sleeping = false
    /// The gesture in progress, or nil while following the pointer.
    public private(set) var action: PetAction?

    private var yarn: YarnBall?

    /// Set while the screen is locked, asleep or can't show the pet.
    public var suspended = false { didSet { if suspended != oldValue { restart() } } }

    public var onSound: ((SoundCue) -> Void)?
    /// Stop anything still playing.
    public var onSilence: (() -> Void)?
    /// Something changed. Call `advance` on the next display refresh.
    public var onWake: (() -> Void)?

    private var motion = Motion()
    private var body = Body()
    private var head = (x: 0.0, y: 0.0, radius: 0.0)
    private var target: Target?
    private var primary: PrimaryPress?
    private var otherButtons: Set<PointerEvent.Button> = []
    private var holding: Bool { primary != nil || !otherButtons.isEmpty }
    private var releasedSince: TimeInterval?
    private var clickPending = false
    private var side = 1.0
    private var direction = 1.0
    private var rub = Stroke()
    private var wheelDelta = 0.0
    private var wheelTime = -Double.infinity
    private var rollSpeed = 1.0
    private var age = 0.0
    private var last: TimeInterval?
    private var width = 0.0, height = 0.0, size = 0.0
    private var drawn = (x: 0.0, y: 0.0)

    public init(settings: PetSettings, bounds: CGRect) {
        self.settings = settings.validated()
        self.bounds = bounds
        layout()
    }

    private var hidden: Bool { suspended || !settings.visible }
    private var stopped: Bool { hidden || settings.paused }
    private var reduced: Bool { settings.reducedMotion }

    // MARK: Settings and space

    /// Unchanged settings never restart anything.
    public func update(settings next: PetSettings) {
        let next = next.validated(), old = settings
        guard next != old else { return }
        settings = next
        if next.pet != old.pet || next.variant != old.variant {
            onSilence?()
            motion.reset()
        } else if old.sound && !next.sound {
            onSilence?()
        }
        // A new look keeps the gesture, the planted paws and any sound going.
        var plain = old
        plain.look = next.look
        if plain == next { onWake?() } else { layout() }
    }

    /// Move to another area, usually a different display. The pet keeps its
    /// place on the desktop and is only pulled in from outside the new bounds.
    /// Until something has called it over, it waits in the middle.
    public func setBounds(_ next: CGRect) {
        guard next != bounds else { return }
        let dx = bounds.minX - next.minX, dy = bounds.minY - next.minY
        bounds = next
        body.x += dx
        body.y += dy
        head.x += dx
        head.y += dy
        target?.x += dx
        target?.y += dy
        target?.stopX += dx
        target?.stopY += dy
        yarn?.shift(dx: dx, dy: dy)
        primary?.x += dx
        primary?.y += dy
        layout()
    }

    private func layout() {
        width = max(0, bounds.width)
        height = max(0, bounds.height)
        size = min(settings.size, width / Artboard.extent, height / Artboard.extent)
        if settings.yarn {
            if yarn == nil { yarn = YarnBall() }
            yarn?.resize(width: width, height: height, size: size, homeY: height / 2)
        } else {
            yarn = nil
        }
        if size > 0 {
            let parked = target == nil
            body.x = clamp(parked ? width / 2 : body.x, size * 0.74, width - size * 0.74)
            body.y = clamp(parked ? height / 2 : body.y, size * 0.68, height - size * 0.65)
        }
        restart()
    }

    private func restart() {
        last = nil
        if stopped { onSilence?() }
        if stopped || reduced { cancelPresses() }
        yarn?.setPaused(stopped || reduced)
        onWake?()
    }

    // MARK: Commands

    public func play(_ next: PetAction) {
        action = next
        rollSpeed = 1
        if next == .roll && side == 0 { side = direction }
        if let cue = SoundCue(rawValue: next.rawValue) { sound(cue) }
        age = 0
        body.vx = 0
        body.vy = 0
        rub = Stroke()
        cancelPresses()
        restart()
    }

    /// End a lasting action, or wake up, and go back to following the pointer.
    public func follow() {
        action = nil
        age = 0
        restart()
    }

    /// Back to the middle, with the yarn beside the pet.
    public func home() {
        yarn?.park()
        target = nil
        cancelPresses()
        body.vx = 0
        body.vy = 0
        direction = 1
        side = 1
        rub = Stroke()
        wheelDelta = 0
        motion.reset()
        action = nil
        age = 0
        layout()
    }

    // MARK: Yarn

    public func toss() { play { $0.toss() } }
    public func yarnGrab(at point: CGPoint, time: TimeInterval) { play { $0.grab(at: self.local(point), time: time) } }
    public func yarnDrag(at point: CGPoint, time: TimeInterval) { play { $0.drag(to: self.local(point), time: time) } }
    /// Letting go throws the ball. A press that never moved tosses it.
    public func yarnRelease(at point: CGPoint, time: TimeInterval) {
        play { $0.release(at: self.local(point), time: time) }
    }
    public func yarnCancel() { play { $0.cancel() } }

    private func local(_ point: CGPoint) -> CGPoint {
        CGPoint(x: point.x - bounds.minX, y: point.y - bounds.minY)
    }

    private func play(stepping: Bool = false, _ change: (inout YarnBall) -> Void) {
        guard yarn != nil else { return }
        change(&yarn!)
        // A ball that comes to rest in this step was still rolling when it
        // asked to be chased.
        let lively = stepping || yarn!.active
        for event in yarn!.takeEvents() {
            switch event {
            case .target(let x, let y): chase(x, y, ball: lively)
            case .windup:
                side = direction
                motion.swat(side: side)
            case .grab, .thrown:
                cancelPresses()
                action = nil
                age = 0
                if event == .thrown { sound(.throwing) }
            case .bat: sound(.bat)
            case .rest: break
            }
        }
    }

    // MARK: Pointer

    private func cancelPresses() {
        primary = nil
        otherButtons.removeAll()
        releasedSince = nil
        clickPending = false
    }

    /// A release may be delivered to a different app or swallowed by a menu.
    /// Only sample buttons during a hold. Give a queued up event time to arrive
    /// before cancelling, so an ordinary pat still completes.
    package func stationaryPointer(pressed: @autoclosure () -> Bool, at time: TimeInterval) {
        guard holding else { return }
        if pressed() {
            releasedSince = nil
        } else if let releasedSince {
            if time - releasedSince >= 0.15 { cancelPresses() }
        } else {
            releasedSince = time
        }
    }

    public func pointer(_ event: PointerEvent, at time: TimeInterval) {
        let point = local(event.location)
        switch event.kind {
        case .move(let pressed):
            releasedSince = nil
            if !pressed && holding { cancelPresses() }
            touch(.move, point.x, point.y, time)
        case .down(let button):
            if stopped { return }
            releasedSince = nil
            if button == .left { clickPending = true }
            touch(.down(button), point.x, point.y, time)
        case .up(let button):
            guard button == .left else {
                otherButtons.remove(button)
                return
            }
            primary = nil
            guard clickPending else { return }
            clickPending = false
            touch(.click, point.x, point.y, time)
        case .wheel(let dx, let dy):
            wheel(dx, dy, time)
        case .cancel:
            cancelPresses()
        }
    }

    private func touch(_ touch: Touch, _ x: Double, _ y: Double, _ time: TimeInterval) {
        guard !stopped, size > 0, x >= 0, y >= 0, x <= width, y <= height else { return }
        // The resting cursor is half a body length away. Only a direct click
        // on the head or torso pets it, so a normal click can still reach out.
        let near = hypot((x - body.x) / 0.32, (y - body.y) / 0.4) < size ||
            (hypot(x - head.x, y - head.y) < head.radius && hypot(x - body.x, y - body.y) < 0.48 * size)
        if case .click = touch, near { return play(.pat) }
        if reduced || yarn?.active == true { return }
        switch touch {
        case .down(let button):
            if button == .left {
                primary = PrimaryPress(x: x, y: y, pat: near)
                if near { return }
                clickPending = false
            } else {
                otherButtons.insert(button)
            }
            swat(button == .middle ? 0 : button == .right ? 1 : -1)
        case .click:
            swat(-1)
        case .move:
            if let held = primary, !held.dragging, hypot(x - held.x, y - held.y) > 6 {
                primary?.dragging = true
                clickPending = false
                if held.pat { swat(0) }
            }
        }
        chase(x, y, ball: false)
        if case .move = touch, !holding, action == nil {
            // A change of display must not look like a reversal of the pointer.
            if let reaction = rub.reaction(x: bounds.minX + x, time: time * 1000, size: size, near: near) {
                play(reaction)
            }
        } else {
            rub = Stroke()
        }
    }

    private func wheel(_ dx: Double, _ dy: Double, _ time: TimeInterval) {
        let rolling = action == .roll
        if stopped || reduced || holding || (action != nil && !rolling) || yarn?.active == true { return }
        let delta = abs(dx) > abs(dy) ? dx : dy
        if time - wheelTime > 0.16 || delta * wheelDelta < 0 { wheelDelta = 0 }
        wheelTime = time
        wheelDelta += delta
        // Ignore the subpixel tail of a trackpad fling. Retain small deliberate
        // ticks until they add up to a movement the pet should answer.
        if abs(wheelDelta) < 8 { return }
        let turn = sign(wheelDelta)
        // Mirror time as well as direction to keep the painted angle continuous.
        if rolling && turn != side { age = PetAction.roll.duration - age }
        side = turn
        if !rolling { play(.roll) }
        rollSpeed = min(2.2, rollSpeed + abs(wheelDelta) / 300)
        wheelDelta = 0
    }

    private func swat(_ paw: Double) {
        if let action, !action.duration.isFinite { return }
        action = nil
        side = paw
        motion.swat(side: paw)
        sound(paw == 0 ? .both : paw > 0 ? .right : .left)
    }

    private func sound(_ cue: SoundCue) {
        if settings.sound && !stopped { onSound?(cue) }
    }

    private func chase(_ x: Double, _ y: Double, ball: Bool) {
        // Anchor the stopping point on input, not on each animation frame.
        // Approaching the face must never shove the pet backwards.
        let dx = x - body.x, dy = y - body.y
        let gap = size * (ball ? 0.56 : 0.5)
        let offset = min(1, gap / max(1, hypot(dx, dy)))
        target = Target(x: x, y: y, stopX: x - dx * offset, stopY: y - dy * offset)
        if action == nil { age = 0 }
        onWake?()
    }

    // MARK: Frames

    private func pose(_ dt: Double, distance: Double = 0) {
        var state = MotionState(action: action, age: age)
        state.vx = body.vx * settings.speed
        state.vy = body.vy * settings.speed
        state.dx = (target?.x ?? body.x) - body.x
        state.dy = (target?.y ?? body.y) - body.y
        state.distance = distance
        state.size = size
        state.speed = settings.speed
        state.dragging = primary?.dragging ?? false
        state.reducedMotion = reduced
        state.pet = settings.pet
        state.pressed = state.dragging || primary?.pat == false || !otherButtons.isEmpty
        state.side = side
        motion.step(dt: dt, state: state)
    }

    private func step(_ dt: Double) {
        age += action == .roll ? dt * rollSpeed : dt
        rollSpeed = 1 + (rollSpeed - 1) * exp(-5 * dt)
        if let done = action, age >= done.duration {
            age -= done.duration
            action = nil
        }
        var distance = 0.0
        if dt != 0, action == nil || action == .roll || action == .jump, let target {
            distance = body.pursue(
                stopX: target.stopX, stopY: target.stopY, size: size, width: width, height: height,
                dt: dt * settings.speed, attacking: motion.attacking)
        }
        if distance != 0 && action == nil {
            age = 0
            if abs(body.vx) > 12 { direction = sign(body.vx) }
        }
        pose(dt, distance: action != nil ? 0 : distance)
    }

    /// Move everything to `now` and describe what to draw. Afterwards pass
    /// what the painter found to `painted`, which places the picture.
    public func advance(to now: TimeInterval) -> PetFrame {
        guard !hidden, size > 0 else { return frame(rise: 0, next: .idle) }
        let elapsed = settings.paused ? 0 : max(0, now - (last ?? now))
        last = now
        // Keep gesture clocks in real time, but don't simulate an entire stalled
        // frame. Use short steps to sample braking and contact even at 30 Hz.
        let dt = reduced ? 0 : min(elapsed, 0.1)
        age += elapsed - dt
        if yarn?.active == true {
            let (x, y, free) = (body.x, body.y, action == nil)
            play(stepping: true) { $0.step(dt: dt, petX: x, petY: y, canBat: free) }
        }
        let steps = max(1, Int((dt * 120).rounded(.up)))
        for _ in 0..<steps { step(dt / Double(steps)) }
        let duration = (action ?? .idle).duration
        if reduced {
            motion.reset()
            if action != nil {
                let real = age
                age = duration.isFinite ? duration / 2 : 0
                pose(0)
                age = real
                if action == .sleep { motion.pose.sleep = 1 }
            }
        }
        sleeping = motion.pose.action == .sleep
        let rise = reduced ? 0 : motion.pose.jump * min(0.4 * size, body.y - 0.68 * size)
        return frame(rise: rise, next: nextFrame(duration))
    }

    private func nextFrame(_ duration: Double) -> NextFrame {
        if settings.paused || (reduced && !duration.isFinite) { return .idle }
        if reduced { return .after(max(0, duration - age)) }
        if yarn?.active == true || holding || motion.attacking || age < 1 || duration.isFinite {
            return .display
        }
        // Lying or sitting still. The web component redraws 30 times a second
        // here, but a gentle sway doesn't need that all day.
        return .after(action == .busy ? 1.0 / 30 : motion.restingInterval(age: age))
    }

    private func frame(rise: Double, next: NextFrame) -> PetFrame {
        drawn = (body.x, body.y - rise)
        let units = Motion.units(size: size)
        let (left, top) = (bounds.minX, bounds.minY)
        return PetFrame(
            pose: motion.pose,
            position: CGPoint(x: left + drawn.x, y: top + drawn.y),
            rise: rise,
            plant: CGPoint(x: (left + body.x) * units, y: (top + body.y) * units),
            size: size,
            yarn: yarn.map { ball in
                YarnState(
                    position: CGPoint(x: left + ball.position.x, y: top + ball.position.y),
                    radius: ball.radius, roll: ball.rotation,
                    thread: ball.thread.map { CGPoint(x: left + $0.x, y: top + $0.y) },
                    active: ball.active, interactive: !ball.isPaused && ball.radius > 0)
            },
            nextFrame: next)
    }

    /// Returns the top left corner for the picture of the latest frame.
    public func painted(_ anchors: PaintAnchors) -> CGPoint {
        let unit = Artboard.extent * size / Artboard.units
        var (x, y) = drawn
        if let contact = anchors.contact, let target, !reduced {
            // The limb aims within its joint limits. Close the last gap to the
            // actual cursor with the body, independently of the pursuit spring.
            let dx = target.x - x - contact.x * unit
            let dy = target.y - y - contact.y * unit
            let attack = motion.pose.attack
            let lean = attack * attack * min(1, 17 * unit / max(0.01, hypot(dx, dy)))
            x = clamp(x + lean * dx, size * 0.74, width - size * 0.74)
            y = clamp(y + lean * dy, size * 0.68, height - size * 0.65)
        }
        if let point = anchors.head {
            head = (x + point.x * unit, y + point.y * unit, anchors.headRadius * unit)
        } else {
            head = (x, y, 0)
        }
        let half = Artboard.extent * size / 2
        return CGPoint(x: bounds.minX + x - half, y: bounds.minY + y - half)
    }
}
