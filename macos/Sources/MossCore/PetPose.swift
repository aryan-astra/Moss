/// One moment of a pet's movement, in the units the shared artists expect.
/// The initial values are the resting pose.
public struct PetPose: Equatable, Sendable {
    /// Pointer gestures use the same arms as Studio actions, but can happen mid-stride.
    public enum Reach: String, CaseIterable, Sendable {
        case left, right, both, drag
    }

    /// Nil while walking.
    public var action: PetAction? = .idle
    public var reach: Reach?
    public var time = 0.0
    public var facing = Motion.front
    public var stride = 0.0
    public var strideDistance = 24.0
    public var travel = 0.0
    public var sprint = 0.0
    public var push = 0.0
    public var turn = 0.0
    public var jump = 0.0
    public var squash = 0.0
    public var gazeX = 0.25
    public var gazeY = 0.3
    public var sleep = 0.0
    public var blink = 0.0
    public var tilt = 0.0
    public var paw = 0.0
    /// The side-to-side wrist or wing movement of a wave.
    public var sweep = 0.0
    /// -1 left, 1 right, 0 both.
    public var side = 1.0
    /// How much weight remains on the first paw as a second one takes hold.
    public var supportPaw = 0.0
    public var sit = 1.0
    public var stretch = 0.0
    public var curl = 0.0
    public var spin = 0.0
    public var purr = 0.0
    public var dizzy = 0.0
    public var drag = 0.0
    public var attack = 0.0
    public var aimX = 0.0
    public var aimY = 0.0
    public var lift = 0.0

    public init() {}
}

extension PetPose {
    /// A still for thumbnails: the resting pose, or a telling moment of a gesture.
    public static func still(_ action: PetAction? = nil) -> PetPose {
        var motion = Motion()
        guard let action else { return motion.pose }
        let age = action == .roll ? 0.23 : action == .jump ? 0.28 : 0.55
        motion.step(dt: 0.05, state: MotionState(action: action, age: age))
        if action == .sleep { motion.pose.sleep = 1 }
        return motion.pose
    }
}
