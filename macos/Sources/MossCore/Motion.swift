import Foundation

/// What the pet is doing during one step of its motion.
public struct MotionState: Sendable {
    public var vx = 0.0, vy = 0.0
    /// From the body to whatever it is watching.
    public var dx = 0.0, dy = 0.0
    /// Ground covered in this step, in drawing units. Nil derives it from the velocity.
    public var distance: Double?
    public var size = 80.0
    public var speed = 1.0
    public var action: PetAction?
    public var age = 0.0
    public var pressed = false
    public var dragging = false
    public var reducedMotion = false
    public var pet = PetCatalog.defaultPet
    public var side = 1.0

    public init() {}
    public init(action: PetAction?, age: Double) {
        self.action = action
        self.age = age
    }
}

/// Companion poses, a port of getmoss art/motion.js. Positive y faces the viewer.
public struct Motion: Sendable {
    static let tau = 2 * Double.pi
    static let front = 1.18
    /// The floor is foreshortened by this much on screen.
    static let depth = 0.62

    public internal(set) var pose = PetPose()
    private var repeats: [Double] = []
    private var turn = 0.0
    private var nextBlink = 2.2
    private var wake = 0.0
    private var strike: Double?
    private var wait = 0.0
    private var held = 0.0
    private var support = 0.0
    private var pace = 0.0
    private var flank = 1.0

    public var attacking: Bool { strike != nil }

    public init() {}

    /// Time to the next picture worth drawing while nothing is happening.
    /// Blinks, stretches and dozing off stay smooth.
    func restingInterval(age: Double) -> Double {
        let smooth = 1.0 / 30, slow = 0.1
        let dozing = pose.sleep > 0.02 && pose.sleep < 0.98
        let settling = pose.sleep < 0.5 && pose.sit < 0.98
        if dozing || settling || pose.stretch > 0 || (age > 11.9 && age < 13.3) { return smooth }
        // Eyes are already shut while asleep.
        if pose.sleep >= 0.98 { return slow }
        let blink = nextBlink - 0.09 - pose.time
        return blink <= smooth ? smooth : min(slow, blink)
    }

    static func units(size: Double) -> Double { 69 / (1.65 * max(1, size)) }

    public mutating func reset() { self = Motion() }

    // Latch a down edge independently of the held state. Even a down/up pair
    // between display frames gets a complete lift, contact and recovery.
    private mutating func begin(_ side: Double) {
        strike = 0
        wait = 0
        held = 0
        support = 0
        pose.side = side
    }

    public mutating func swat(side: Double) {
        // Let fast double-clicks finish their first contact. Discard stale taps
        // if the device sends more events than the pet can physically perform.
        if let strike, strike < 0.19 {
            if repeats.count == 2 { repeats.removeFirst() }
            repeats.append(side)
        } else {
            begin(side)
        }
    }

    public mutating func step(dt: Double, state: MotionState) {
        let (dx, dy, size, speed) = (state.dx, state.dy, state.size, state.speed)
        let (action, age, dragging) = (state.action, state.age, state.dragging)
        pose.time += dt
        // Unproject screen movement onto the same ground plane as the paws.
        // At high refresh rates displacement can be much smaller than a pixel.
        let units = Self.units(size: size)
        let velocity = action != nil ? 0 : hypot(state.vx, state.vy / Self.depth) * units / speed
        let moving = velocity > 3
        let sleeping = action == .sleep ||
            (action == nil && !moving && !state.pressed && !dragging && age >= 15)
        let dancing = action == .dance
        let waving = action == .wave
        let rolling = action == .roll
        let jumping = action == .jump
        let speaking = action == .speak
        let phase = 8 * Self.tau * clamp(age / PetAction.dance.duration, 0, 1)
        let distance = hypot(dx, dy)
        let watching = action == nil && !sleeping && distance > 1

        if state.pressed && held == 0 && strike == nil && action == nil { begin(state.side) }
        held = state.pressed ? held + dt : 0
        let gripping = state.pressed && (dragging || held >= 0.22 || state.side == 0)
        if (action != nil || gripping) && !repeats.isEmpty { repeats.removeAll() }
        if action != nil { strike = nil }
        if var now = strike {
            // Keep the original paw on the target as its partner closes the grip.
            // A quick release freezes that transfer until both paws settle.
            if gripping && pose.side != 0 {
                support = pose.side
                pose.side = 0
            }
            if state.pressed { support = sign(support) * max(0, abs(support) - dt / 0.135) }
            now += dt
            // A moving pet can wind up for longer than one blocked at the edge.
            if now > 0.08 && now < 0.14 && distance > size * 0.84 && !gripping {
                let hold = min(now - 0.08, max(0, (moving ? 0.65 : 0.22) - wait))
                wait += hold
                now -= hold
            }
            if !repeats.isEmpty && now >= 0.19 {
                begin(repeats.removeFirst())
                now = 0
            }
            if state.pressed { now = min(now, 0.23) }
            strike = now >= 0.45 ? nil : now
        }
        let swiping = strike != nil
        if swiping {
            pose.reach = pose.side < 0 ? .left : pose.side > 0 ? .right : gripping && dragging ? .drag : .both
        } else {
            pose.reach = nil
            pose.side = dancing ? 0 : waving && state.side == 0 ? flank : state.side
        }
        pose.supportPaw = swiping ? sign(support) * ease(abs(support)) : 0
        let recover = strike.map { ease((0.45 - $0) / 0.22) } ?? 0
        pose.paw = strike.map { ease($0 / 0.08) * recover } ?? 0
        pose.attack = strike.map { ease(($0 - 0.07) / 0.07) * recover } ?? 0
        pose.lift = (pose.paw - pose.attack) * (pose.side != 0 ? 0.72 : 1)
        // The 69-unit canvas is 1.65 pet sizes wide. Its visual center sits
        // 2.7 drawing units above the rig pivot at (0, -18).
        let ax = dx * units, ay = dy * units - 2.7
        // Inky can extend farther. Leave room for the suction cup or mitten
        // on the square sticker, whose pivot sits below the centre.
        let radius = hypot(ax, ay)
        let reachLimit = state.pet == "inky" ? max(1, radius / 31, ay / 27) : max(1, radius / 23)
        pose.aimX = swiping ? ax / reachLimit : 0
        pose.aimY = swiping ? ay / reachLimit : 0

        if !sleeping && pose.action == .sleep && pose.sleep > 0.6 { wake = 0.65 }
        wake = max(0, wake - dt)
        pose.action = action ?? (sleeping ? .sleep : moving ? nil : .idle)

        // Lead with the eyes, lean into a turn, then settle facing the viewer.
        // A little hysteresis at the centre keeps tiny strokes from repeatedly
        // switching flanks. Retain the last direction briefly after braking.
        if watching && abs(dx) > size * 0.12 { flank = sign(dx) }
        var heading = flank > 0 ? Self.front : .pi - Self.front
        if swiping && watching {
            heading = atan2(max(0.48 * distance, dy), dx)
        } else if moving {
            heading = atan2(state.vy / Self.depth, state.vx)
        } else if dancing {
            heading = .pi / 2 + 0.5 * sin(phase / 2)
        } else if watching && age < 0.4 && distance >= size * 0.35 {
            heading = atan2(dy / Self.depth, dx)
        }
        var arc = angle(heading - pose.facing)
        // On an about-face, turn through the front when both flanks are visible.
        if abs(arc) > 2.45 && sin(heading) > -0.25 && sin(pose.facing) > -0.25 &&
            sin(pose.facing + arc / 2) < 0 { arc -= sign(arc) * Self.tau }
        let delta = clamp(arc * (1 - exp(-18 * dt)), -15 * dt, 15 * dt)
        pose.facing = angle(pose.facing + delta)
        if dt != 0 { turn = smooth(turn, delta / dt, 14, dt) }
        pose.turn = clamp(turn / 15, -1, 1)
        let reach = max(distance, size * 0.35)
        let lookX = action == .busy ? 0.6 * sin(age * 4.5) : watching ? dx / reach : cos(pose.facing)
        let lookY = watching ? dy / reach : sin(pose.facing)
        pose.gazeX = smooth(pose.gazeX, lookX * (0.65 + pose.travel * 0.35), 22, dt)
        pose.gazeY = smooth(pose.gazeY, lookY * 0.35, 22, dt)
        pose.tilt = clamp(turn * 0.019, -0.24, 0.24) + 0.05 * sin(pose.time * 2)
        if swiping {
            let hand = pose.side != 0 ? pose.side : pose.supportPaw
            let shoulder = hand * sin(pose.facing) + (1 - abs(hand)) * cos(pose.facing)
            let intent = distance > 0 ? dx / distance : shoulder
            pose.tilt += 0.15 * (intent * pose.attack - shoulder * (pose.paw - pose.attack))
        }
        if dancing { pose.tilt += 0.17 * cos(phase / 2) * sin(pose.facing) }
        if speaking { pose.tilt += 0.17 * sin(.pi * age) }

        let travel = dancing ? 1 : moving ? min(1, velocity / 16) : 0
        pose.travel = smooth(pose.travel, travel, travel != 0 ? 20 : 17, dt)
        let speedSample = min(velocity, 264)
        pose.push = smooth(pose.push, clamp((speedSample - pace) / 90, -1, 1), 22, dt)
        pace = smooth(pace, speedSample, 12, dt)
        pose.sprint = smooth(pose.sprint, dancing ? 0.65 : ease((velocity - 48) / 108), 14, dt)
        pose.strideDistance = 24 * (1 + pose.sprint)
        // Advance by measured distance, even through acceleration and braking.
        // A long pointer warp may outpace the fastest readable gallop.
        let distanceRun = state.distance ?? velocity * speed * dt
        let cycles = min(5.5 * speed * dt, distanceRun / pose.strideDistance)
        // A dance alternates sides at half the phase. Wrapping would skip every other step.
        pose.stride = dancing ? phase : (pose.stride + Self.tau * cycles).truncatingRemainder(dividingBy: Self.tau)
        pose.drag = swiping && pose.side == 0 ? pose.attack * (1 - abs(pose.supportPaw)) : 0
        let sitting = travel == 0 && !swiping && !dragging && !rolling && !jumping && (!watching || age > 2)
        pose.sit = smooth(pose.sit, sitting ? 1 : 0, 8, dt)

        if dancing { pose.paw = 0.5 - 0.5 * cos(phase) }
        pose.purr = action == .pat ? sin(.pi * clamp(age / 1.2, 0, 1)) : 0
        pose.dizzy = action == .dizzy ? max(0, 2.5 - age) : 0
        pose.curl = rolling ? ease(age / 0.14) * ease((0.65 - age) / 0.14) : smooth(pose.curl, 0, 13, dt)
        pose.spin = rolling ? state.side * Self.tau * ease(age / 0.65) : smooth(angle(pose.spin), 0, 15, dt)

        // A crouch winds up the jump. The centre of mass follows a parabola
        // between toe-off and landing, then the legs absorb the impact.
        let flight = clamp((age - 0.1) / 0.36, 0, 1)
        pose.jump = jumping ? 4 * flight * (1 - flight) : 0
        let compression = age < 0.1 ? age / 0.1 : (age - 0.46) / 0.12
        pose.squash = jumping ? 0.14 * sin(.pi * clamp(compression, 0, 1)) : 0
        if speaking { pose.squash = 0.075 * sin(.pi * 4 * age) * sin(.pi * age) }
        if swiping { pose.squash = 0.054 * (pose.paw - pose.attack) - 0.024 * pose.attack }
        if pose.purr > 0 {
            pose.tilt += 0.17 * (state.side == 0 ? flank : state.side) * pose.purr
            pose.squash = 0.1 * pose.purr
        }
        pose.sweep = 0
        if waving { wave(progress: age / PetAction.wave.duration, still: state.reducedMotion) }

        pose.sleep = smooth(pose.sleep, sleeping ? 1 : 0, 6, dt)
        let stretch = action == nil && !moving && !state.pressed && !dragging && age > 12 && age < 13.3
        pose.stretch = max(ease(wake / 0.65) * (1 - max(pose.travel, pose.paw)),
                           stretch ? sin(.pi * (age - 12) / 1.3) : 0)
        pose.blink = max(0, 1 - abs(pose.time - nextBlink) / 0.09)
        if pose.time > nextBlink + 0.09 { nextBlink += 3.6 + sin(pose.time * 0.82) }
    }

    // Shift the weight before lifting one paw, then keep it aloft through
    // three gradually smaller strokes. Wings use the same sweep to open.
    private mutating func wave(progress u: Double, still: Bool) {
        pose.paw = ease((u - 0.07) / 0.17) * ease((0.94 - u) / 0.16)
        let lean = ease(u / 0.21) * ease((1 - u) / 0.15)
        if !still {
            let stroke = clamp((u - 0.24) / 0.54, 0, 1)
            let phase = 3 * Self.tau * stroke * (1 + 0.14 * (1 - stroke))
            pose.sweep = cos(phase) * (1 - 0.36 * ease(stroke))
            let dip = ease(u / 0.085) * ease((0.19 - u) / 0.105)
                + 0.48 * ease((u - 0.86) / 0.08) * ease((1 - u) / 0.06)
            let nod = ease((u - 0.12) / 0.15) * ease((0.48 - u) / 0.21)
            pose.squash = 0.046 * dip - 0.027 * nod
            pose.turn += pose.side * 0.15 * lean
        }
        pose.tilt -= pose.side * sin(pose.facing) * lean * (0.14 + 0.035 * pose.sweep)
    }
}

func clamp(_ value: Double, _ low: Double, _ high: Double) -> Double { max(low, min(value, high)) }
func ease(_ t: Double) -> Double { 0.5 - 0.5 * cos(.pi * clamp(t, 0, 1)) }
/// Zero stays zero, unlike FloatingPoint.sign.
func sign(_ value: Double) -> Double { value > 0 ? 1 : value < 0 ? -1 : 0 }
private func angle(_ radians: Double) -> Double { atan2(sin(radians), cos(radians)) }
private func smooth(_ value: Double, _ target: Double, _ rate: Double, _ dt: Double) -> Double {
    target + (value - target) * exp(-rate * dt)
}
