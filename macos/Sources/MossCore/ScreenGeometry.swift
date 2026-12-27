import CoreGraphics

/// AppKit measures up from the bottom left of the primary display. The pet
/// lives in the same plane measured down from the primary display's top left,
/// so displays to the left or above simply have negative coordinates.
public struct ScreenGeometry: Equatable, Sendable {
    /// Display frames in AppKit coordinates, primary first.
    public var frames: [CGRect]

    public init(frames: [CGRect]) {
        self.frames = frames
    }

    /// Converts a point either way. The flip is its own inverse.
    public func flip(_ point: CGPoint) -> CGPoint {
        CGPoint(x: point.x, y: (frames.first?.maxY ?? 0) - point.y)
    }

    public func flip(_ rect: CGRect) -> CGRect {
        CGRect(x: rect.minX, y: (frames.first?.maxY ?? 0) - rect.maxY, width: rect.width, height: rect.height)
    }

    /// The display holding an AppKit point, or the nearest one if it falls in a gap.
    public func index(at point: CGPoint) -> Int? {
        frames.firstIndex { Self.contains($0, point) }
            ?? frames.indices.min { Self.distance(frames[$0], point) < Self.distance(frames[$1], point) }
    }

    // The pointer's top row reports y == maxY, which belongs to this display.
    private static func contains(_ frame: CGRect, _ point: CGPoint) -> Bool {
        point.x >= frame.minX && point.x < frame.maxX && point.y > frame.minY && point.y <= frame.maxY
    }

    private static func distance(_ frame: CGRect, _ point: CGPoint) -> CGFloat {
        let dx = max(frame.minX - point.x, 0, point.x - frame.maxX)
        let dy = max(frame.minY - point.y, 0, point.y - frame.maxY)
        return dx * dx + dy * dy
    }
}
