import CoreGraphics
import Foundation

/// A mouse event in the brain's coordinates.
public struct PointerEvent: Sendable {
    public enum Button: Sendable { case left, middle, right }
    public enum Kind: Sendable {
        /// `pressed` is true while any button is down.
        case move(pressed: Bool)
        case down(Button)
        case up(Button)
        /// Points of scrolling, positive toward the end of the content. That is
        /// the opposite sign to NSEvent.scrollingDelta. A wheel without precise
        /// deltas counts 16 points to a line. Leave out zooming with Control held.
        case wheel(dx: Double, dy: Double)
        /// Forget a press whose release went missing.
        case cancel
    }

    public var kind: Kind
    public var location: CGPoint
    public init(_ kind: Kind, at location: CGPoint = .zero) {
        self.kind = kind
        self.location = location
    }
}

/// When to call `PetBrain.advance` again.
public enum NextFrame: Equatable, Sendable {
    case display
    case after(TimeInterval)
    /// Not until `onWake`.
    case idle
}

public struct YarnState: Equatable, Sendable {
    public var position: CGPoint
    public var radius: Double
    public var roll: Double
    /// The loose end, from the ball outward.
    public var thread: [CGPoint]
    /// Held or rolling.
    public var active: Bool
    /// False when paused or while motion is reduced. The ball then ignores the mouse.
    public var interactive: Bool

    public init(position: CGPoint, radius: Double, roll: Double, thread: [CGPoint], active: Bool, interactive: Bool) {
        self.position = position
        self.radius = radius
        self.roll = roll
        self.thread = thread
        self.active = active
        self.interactive = interactive
    }
}

public struct PetFrame: Sendable {
    public var pose: PetPose
    /// The centre of the pet's square artboard, raised during a jump.
    public var position: CGPoint
    /// Height above the ground, in points.
    public var rise: Double
    /// The ground under the pet in drawing units, for keeping paws planted.
    public var plant: CGPoint
    /// The drawn size. Smaller than the setting only in a tiny space.
    public var size: Double
    public var yarn: YarnState?
    public var nextFrame: NextFrame
}

/// Points the painter found in the finished drawing, in drawing units from
/// the centre of the artboard.
public struct PaintAnchors: Equatable, Sendable {
    public var head: CGPoint?
    public var headRadius = 0.0
    public var contact: CGPoint?
    public init() {}
}

/// The artboard is 69 drawing units square and 1.65 pet sizes wide.
/// Room below holds the shadow during a jump.
public enum Artboard {
    public static let units = 69.0
    public static let extent = 1.65
    public static let aspect = 1.2
    /// The size of a pet's picture and panel, in points.
    public static func size(for petSize: Double) -> CGSize {
        CGSize(width: petSize * extent, height: petSize * extent * aspect)
    }
}
