import CoreGraphics
import Foundation

public enum YarnEvent: Equatable, Sendable {
    /// Where the pet should run to.
    case target(x: Double, y: Double)
    /// The ball came within reach, so the paw should start its swing.
    case windup
    case grab, thrown, bat, rest
}

/// The physics of getmoss art/yarn.js, without any drawing or input.
/// Points, origin top-left, y down. Times are in seconds.
public struct YarnBall: Sendable {
    public static let threadCount = 13

    public private(set) var position = CGPoint.zero
    public private(set) var velocity = CGVector.zero
    /// Zero until the ball has room to exist.
    public private(set) var radius = 0.0
    public private(set) var rotation = 0.0
    /// The loose end, from the ball outwards.
    public private(set) var thread = [CGPoint](repeating: .zero, count: threadCount)
    public private(set) var isPaused = false

    private struct Hold: Sendable {
        var dx: Double, dy: Double, time: TimeInterval
        var moved = false
    }

    private var width = 0.0, height = 0.0, size = 0.0, home = 0.0
    private var age = 0.0, windup = 0.0
    private var hold: Hold?
    private var parked = true, batted = false, shifted = false
    private var events: [YarnEvent] = []

    public init() {}

    /// Held or rolling.
    public var active: Bool { hold != nil || velocity != .zero }
    public var isHeld: Bool { hold != nil }

    /// Whether a point is on the ball, for pointer hits.
    public func contains(_ point: CGPoint) -> Bool {
        radius > 0 && hypot(point.x - position.x, point.y - position.y) <= radius
    }

    /// Everything that happened since the last call, in order.
    public mutating func takeEvents() -> [YarnEvent] {
        guard !events.isEmpty else { return [] }
        defer { events = [] }
        return events
    }

    /// `homeY` is the pet's resting height. Nil means the middle.
    public mutating func resize(width: Double, height: Double, size: Double, homeY: Double? = nil) {
        let home = homeY ?? height * 0.5
        let same = width == self.width && height == self.height && size == self.size && home == self.home
        if same, !shifted { return }
        shifted = false
        self.width = width
        self.height = height
        self.size = size
        self.home = home
        radius = max(0, min(clamp(size * 0.21, 14, 34), width / 2, height / 2))
        guard radius > 0 else { return stop() }
        if parked { return park() }
        let last = position
        position.x = clamp(position.x, radius, width - radius)
        position.y = clamp(position.y, radius, height - radius)
        // Moved to an equal space and still inside it: the thread can stay as it lies.
        if same, position == last { return }
        layThread()
        settleThread()
    }

    /// Moves the ball and its thread to new coordinates, when the origin changes.
    /// Momentum and a hold carry on. Call `resize` next, which brings it back in bounds.
    public mutating func shift(dx: Double, dy: Double) {
        guard radius > 0, dx != 0 || dy != 0 else { return }
        position.x += dx
        position.y += dy
        for i in thread.indices {
            thread[i].x += dx
            thread[i].y += dy
        }
        shifted = true
    }

    public mutating func step(dt: Double, petX: Double, petY: Double, canBat: Bool = true) {
        guard !isPaused, hold == nil, velocity != .zero, dt > 0 else { return }
        let dt = min(0.1, dt)
        age += dt
        let damping = exp(-2.1 * dt)
        let travel = (1 - damping) / 2.1
        let nx = position.x + velocity.dx * travel, ny = position.y + velocity.dy * travel
        rotation += (nx - position.x + 0.28 * (ny - position.y)) / radius
        position.x = clamp(nx, radius, width - radius)
        position.y = clamp(ny, radius, height - radius)
        velocity.dx *= damping * (position.x == nx ? 1 : -0.76)
        velocity.dy *= damping * (position.y == ny ? 1 : -0.76)
        let dx = position.x - petX, dy = position.y - petY
        let distance = hypot(dx, dy)
        // Start lifting a paw before contact. A ball that slips out of reach
        // during the swing keeps rolling without a phantom kick.
        let inReach = canBat && !batted && distance < size * 0.8 + 6
        if inReach, windup == 0, age >= 0.23 {
            windup = age
            events.append(.windup)
        }
        if inReach, windup > 0, age - windup >= 0.12 {
            batted = true
            let kick = min(460, size * 3.3)
            velocity.dx += distance > 1 ? kick * dx / distance : (position.x < width / 2 ? kick : -kick)
            velocity.dy += distance > 1 ? kick * dy / distance : -kick * 0.4
            events.append(.bat)
        }
        if !canBat || age - windup > 0.2 { windup = 0 }
        settleThread()
        target()
        if hypot(velocity.dx, velocity.dy) < 3 {
            stop()
            events.append(.rest)
        }
    }

    public mutating func toss() {
        guard !isPaused, radius > 0 else { return }
        velocity.dx = (position.x < width / 2 ? 1 : -1) * min(width * 1.08, 760)
        velocity.dy = (height / 2 - position.y) * 0.6 - min(145, height * 0.42)
        launch()
    }

    /// Back to its spot beside the pet, at rest.
    public mutating func park() {
        stop()
        parked = true
        rotation = 0
        guard radius > 0 else { return }
        position.x = clamp(width / 2 + 0.9 * size, radius, width - radius)
        position.y = clamp(home + 0.28 * size, radius, height - radius)
        layThread()
        settleThread()
    }

    public mutating func grab(at point: CGPoint, time: TimeInterval) {
        guard !isPaused, hold == nil, radius > 0 else { return }
        hold = Hold(dx: position.x - point.x, dy: position.y - point.y, time: time)
        velocity = .zero
        parked = false
        target()
        events.append(.grab)
    }

    public mutating func drag(to point: CGPoint, time: TimeInterval) {
        guard var held = hold else { return }
        let dx = clamp(point.x + held.dx, radius, width - radius) - position.x
        let dy = clamp(point.y + held.dy, radius, height - radius) - position.y
        if !held.moved, hypot(dx, dy) < 4 { return }
        let elapsed = time - held.time
        let dt = clamp(elapsed, 0.004, 0.05)
        // Filter over time, so high-frequency pointer events and a long hold
        // before the first flick both throw at the intended speed.
        let keep = elapsed > 0.09 ? 0 : exp(-dt / 0.024)
        held.time = time
        held.moved = true
        hold = held
        velocity.dx = keep * velocity.dx + (1 - keep) * dx / dt
        velocity.dy = keep * velocity.dy + (1 - keep) * dy / dt
        rotation += (dx + 0.28 * dy) / radius
        position.x += dx
        position.y += dy
        settleThread()
        target()
    }

    /// Throws the ball if it was dragged, tosses it if it was only clicked.
    public mutating func release(at point: CGPoint, time: TimeInterval) {
        guard let held = hold else { return }
        // A quick flick may end between two drag events.
        if hypot(point.x + held.dx - position.x, point.y + held.dy - position.y) >= 4 { drag(to: point, time: time) }
        guard let held = hold, held.moved else { return toss() }
        if time - held.time > 0.09 { velocity = .zero }
        launch()
    }

    /// The system took the drag away. The ball stays where it is.
    public mutating func cancel() {
        guard hold != nil else { return }
        stop()
        events.append(.rest)
    }

    /// A paused ball keeps its momentum, but drops out of the hand.
    public mutating func setPaused(_ paused: Bool) {
        isPaused = paused
        if paused, hold != nil { stop() }
    }

    private mutating func launch() {
        hold = nil
        parked = false
        batted = false
        age = 0
        windup = 0
        let cap = max(1, hypot(velocity.dx, velocity.dy) / 1250)
        velocity.dx /= cap
        velocity.dy /= cap
        target()
        events.append(velocity == .zero ? .rest : .thrown)
    }

    private mutating func stop() {
        hold = nil
        velocity = .zero
    }

    private mutating func target() {
        events.append(.target(x: position.x, y: position.y))
    }

    private mutating func layThread() {
        let side: Double = width - position.x > radius * 3 ? 1 : -1
        for i in thread.indices {
            let t = Double(i) / Double(thread.count - 1)
            thread[i].x = position.x + side * radius * 2.9 * t
            thread[i].y = position.y + radius * (0.7 + t * 0.25 + 0.22 * sin(t * 3.5 * .pi - 1.6))
        }
    }

    /// The loose end stays on the ground until the segment ahead pulls it taut.
    private mutating func settleThread() {
        thread[0] = CGPoint(x: position.x, y: position.y + radius * 0.5)
        for i in 1..<thread.count {
            let last = thread[i - 1]
            let dx = thread[i].x - last.x, dy = thread[i].y - last.y
            let length = hypot(dx, dy), reach = 0.28 * radius
            let pull = length > reach ? reach / length : 1
            thread[i] = CGPoint(x: last.x + dx * pull, y: last.y + dy * pull)
        }
    }
}
