import Foundation
import MossArt
import MossCore
import Observation

/// The small part of a frame that changes the keyboard and VoiceOver controls.
struct MeadowActivity: Equatable {
    let lasting: PetAction?
    let sleeping: Bool
    let reducedMotion: Bool
    let chasingYarn: Bool

    @MainActor
    init(brain: PetBrain, frame: PetFrame? = nil) {
        lasting = brain.action.flatMap { $0.duration.isFinite ? nil : $0 }
        sleeping = brain.sleeping
        reducedMotion = brain.settings.reducedMotion
        chasingYarn = frame?.yarn?.active == true
    }

    // Movement wakes a natural nap. An explicit nap lasts until another action.
    var acceptsMovement: Bool { !reducedMotion && !chasingYarn && lasting == nil }

    func description(for name: String) -> String {
        if sleeping || lasting == .sleep { return "\(name) is napping" }
        if lasting == .busy { return "\(name) is busy" }
        if lasting == .idle { return "\(name) is resting" }
        if reducedMotion { return "\(name) is still" }
        if chasingYarn { return "\(name) is playing with yarn" }
        return "\(name) follows the pointer"
    }
}

/// The pet in the meadow. It has a brain and a renderer of its own, so playing
/// here never moves the pet on the desktop. Frames go straight to the stage's
/// layers. SwiftUI only hears about activity and changes to the pointer.
@MainActor
@Observable
final class MeadowPet {
    private(set) var activity: MeadowActivity
    var lasting: PetAction? { activity.lasting }
    private(set) var overYarn = false

    @ObservationIgnored weak var stage: MeadowStage?
    @ObservationIgnored let brain: PetBrain
    @ObservationIgnored let renderer: PetRenderer
    @ObservationIgnored let yarnRenderer = YarnRenderer()
    @ObservationIgnored private let sounds = SoundPlayer()
    @ObservationIgnored private var quiet = false
    @ObservationIgnored private var held = Held.nothing
    @ObservationIgnored private var pointer: CGPoint?
    @ObservationIgnored private(set) var frame: PetFrame?

    private enum Held { case nothing, press, yarn }

    init(engine: ArtEngine, settings: PetSettings, reduceMotion: Bool = false) {
        let initial = PetBrain(settings: Self.local(settings, reduceMotion: reduceMotion), bounds: .zero)
        brain = initial
        activity = MeadowActivity(brain: initial)
        renderer = PetRenderer(engine: engine)
        brain.suspended = true
        brain.onWake = { [weak self] in self?.stage?.wake() }
        brain.onSilence = { [weak self] in self?.sounds.stop() }
        brain.onSound = { [weak self] cue in
            guard let self, !quiet else { return }
            sounds.play(cue, pet: brain.settings.pet)
        }
    }

    /// Hiding or pausing the desktop pet doesn't affect the meadow.
    static func local(_ settings: PetSettings, reduceMotion: Bool) -> PetSettings {
        var result = settings
        result.visible = true
        result.paused = false
        result.reducedMotion = settings.reducedMotion || reduceMotion
        return result
    }

    func update(_ settings: PetSettings, reduceMotion: Bool) {
        let next = Self.local(settings, reduceMotion: reduceMotion)
        let other = next.pet != brain.settings.pet
        let resized = next.size != brain.settings.size
        brain.update(settings: next)
        if other { brain.home() }
        if resized { stage?.placeBounds() }
    }

    func advance(to time: TimeInterval) -> PetFrame {
        let next = brain.advance(to: time)
        frame = next
        let current = MeadowActivity(brain: brain, frame: next)
        if current != activity { activity = current }
        return next
    }

    // MARK: Buttons

    /// `quietly` leaves the sound to the desktop pet doing the same thing.
    func play(_ action: PetAction, quietly: Bool = false) {
        quiet = quietly
        brain.play(action)
        quiet = false
    }

    func toss(quietly: Bool = false) {
        quiet = quietly
        brain.toss()
        quiet = false
    }

    // MARK: Pointer

    func hover(_ point: CGPoint) {
        guard held == .nothing else { return }
        let over = isOnYarn(point)
        if over != overYarn { overYarn = over }
        guard point != pointer else { return }
        pointer = point
        brain.pointer(PointerEvent(.move(pressed: false), at: inside(point)), at: now)
    }

    func hoverEnded() {
        if overYarn { overYarn = false }
    }

    func press(_ point: CGPoint) {
        let time = now
        switch held {
        case .nothing:
            pointer = point
            if isOnYarn(point) {
                held = .yarn
                brain.yarnGrab(at: point, time: time)
            } else {
                held = .press
                brain.pointer(PointerEvent(.down(.left), at: inside(point)), at: time)
            }
        case .press:
            guard point != pointer else { return }
            pointer = point
            brain.pointer(PointerEvent(.move(pressed: true), at: inside(point)), at: time)
        case .yarn:
            guard point != pointer else { return }
            pointer = point
            brain.yarnDrag(at: point, time: time)
        }
    }

    func release(_ point: CGPoint) {
        switch held {
        case .nothing: return
        case .press: brain.pointer(PointerEvent(.up(.left), at: inside(point)), at: now)
        case .yarn: brain.yarnRelease(at: point, time: now)
        }
        held = .nothing
    }

    /// The system took the gesture away. After a normal release nothing is held.
    func cancelPress() {
        switch held {
        case .nothing: return
        case .press: brain.pointer(PointerEvent(.cancel), at: now)
        case .yarn: brain.yarnCancel()
        }
        held = .nothing
    }

    func scroll(dx: Double, dy: Double) {
        brain.pointer(PointerEvent(.wheel(dx: dx, dy: dy)), at: now)
    }

    // MARK: Keyboard

    /// Leads the pet a step, as if the pointer had moved past it.
    func lead(dx: Double, dy: Double) {
        guard let frame else { return }
        let reach = frame.size * 1.5
        let point = CGPoint(x: frame.position.x + dx * reach, y: frame.position.y + frame.rise + dy * reach)
        pointer = point
        brain.pointer(PointerEvent(.move(pressed: false), at: inside(point)), at: now)
    }

    /// Reaches out with both paws.
    func pounce() {
        guard let frame else { return }
        let point = inside(CGPoint(x: frame.position.x, y: frame.position.y + frame.size * 0.55))
        brain.pointer(PointerEvent(.down(.middle), at: point), at: now)
        brain.pointer(PointerEvent(.up(.middle), at: point), at: now)
    }

    // MARK: Helpers

    private var now: TimeInterval { ProcessInfo.processInfo.systemUptime }

    private func isOnYarn(_ point: CGPoint) -> Bool {
        guard let yarn = frame?.yarn, yarn.interactive else { return false }
        return hypot(point.x - yarn.position.x, point.y - yarn.position.y) <= yarn.radius + 3
    }

    /// The pet stays on the grass when the pointer is in the sky.
    private func inside(_ point: CGPoint) -> CGPoint {
        let bounds = brain.bounds
        return CGPoint(
            x: min(max(point.x, bounds.minX), bounds.maxX), y: min(max(point.y, bounds.minY), bounds.maxY))
    }
}
