import Foundation

/// Tracks the turning points of a rub instead of counting pointer events.
/// A slow rub must reach the pet. A vigorous shake can start farther away.
/// Times are in milliseconds, as in getmoss.
public struct Stroke: Sendable {
    private var x = 0.0
    private var time = 0.0
    private var start: Double?
    private var direction = 0.0
    private var turns = 0
    private var distance = 0.0
    private var near = false

    public init() {}

    public mutating func reaction(x: Double, time: Double, size: Double, near: Bool) -> PetAction? {
        guard let start, time - self.time <= 360, time - start <= 1450 else {
            self = Stroke()
            self.x = x
            self.time = time
            self.start = time
            self.near = near
            return nil
        }
        let dx = x - self.x
        let direction = sign(dx)
        if direction != self.direction && abs(dx) < max(5, size * 0.13) { return nil }
        // Zero is its own opposite, as it is in the original.
        if direction == -self.direction { turns += 1 }
        distance += abs(dx)
        self.near = self.near || near
        self.x = x
        self.time = time
        self.direction = direction
        if turns < 3 { return nil }
        let rate = 1000 * distance / (size * max(1, time - start))
        self.start = nil
        if rate > 4 && (self.near || rate > 8) { return .dizzy }
        return self.near ? .pat : nil
    }
}
