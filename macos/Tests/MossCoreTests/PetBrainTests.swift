import Foundation
import Testing
@testable import MossCore

/// Rules of the app that the web component doesn't have. Its own behaviour
/// is replayed in BrainTraceTests.
@MainActor
struct PetBrainTests {
    private let screen = CGRect(x: 0, y: 0, width: 1000, height: 700)

    private func settings(_ change: (inout PetSettings) -> Void = { _ in }) -> PetSettings {
        var settings = PetSettings()
        change(&settings)
        return settings
    }

    /// Runs at 60 Hz from `start`, and returns the last frame.
    @discardableResult
    private func run(_ brain: PetBrain, from start: Double = 0, for seconds: Double) -> PetFrame {
        var frame = brain.advance(to: start)
        for i in 1...Int(seconds * 60) { frame = brain.advance(to: start + Double(i) / 60) }
        return frame
    }

    @Test func worksOnADisplayWithANegativeOrigin() throws {
        let left = CGRect(x: -1920, y: -300, width: 1920, height: 1080)
        let moved = PetBrain(settings: settings { $0.yarn = true }, bounds: left)
        let plain = PetBrain(settings: settings { $0.yarn = true }, bounds: left.offsetBy(dx: 1920, dy: 300))
        #expect(moved.advance(to: 0).position == CGPoint(x: -960, y: 240))
        moved.pointer(PointerEvent(.move(pressed: false), at: CGPoint(x: -1700, y: -200)), at: 0)
        plain.pointer(PointerEvent(.move(pressed: false), at: CGPoint(x: 220, y: 100)), at: 0)
        let a = run(moved, for: 2), b = run(plain, for: 2)
        #expect(abs(a.position.x + 1920 - b.position.x) < 1e-6 && abs(a.position.y + 300 - b.position.y) < 1e-6)
        #expect(a.position.x < -1600)
        let (ball, other) = (try #require(a.yarn), try #require(b.yarn))
        #expect(abs(ball.position.x + 1920 - other.position.x) < 1e-6)
        let corner = moved.painted(PaintAnchors())
        #expect(abs(corner.x - (a.position.x - 66)) < 1e-6 && abs(corner.y - (a.position.y - 66)) < 1e-6)
    }

    @Test func walksInFromTheSharedEdgeOfAnotherDisplay() throws {
        let brain = PetBrain(settings: settings { $0.yarn = true }, bounds: screen)
        brain.pointer(PointerEvent(.move(pressed: false), at: CGPoint(x: 990, y: 350)), at: 0)
        let before = run(brain, for: 2)
        brain.setBounds(CGRect(x: 1000, y: -100, width: 1200, height: 900))
        let after = brain.advance(to: 2 + 1.0 / 60)
        #expect(abs(after.position.x - (1000 + 0.74 * 80)) < 1e-6)
        #expect(abs(after.position.y - before.position.y) < 1e-6)
        // The jump over the edge is not a stride, and nobody threw the ball.
        #expect(abs(after.pose.stride - before.pose.stride) < 1e-6)
        let ball = try #require(after.yarn)
        #expect(!ball.active && ball.position.x > 1000)
        brain.pointer(PointerEvent(.move(pressed: false), at: CGPoint(x: 1800, y: 350)), at: 2.1)
        #expect(run(brain, from: 2.1, for: 2).position.x > 1700)
    }

    @Test func aDisplaySeamDoesNotAddTurnsToAStroke() {
        let right = screen.offsetBy(dx: screen.width, dy: 0)
        func reaction(_ positions: [CGFloat]) -> PetAction? {
            let brain = PetBrain(settings: settings(), bounds: screen)
            for (i, x) in positions.enumerated() {
                brain.setBounds(x < right.minX ? screen : right)
                let point = CGPoint(x: x, y: 350)
                brain.pointer(PointerEvent(.move(pressed: false), at: point), at: Double(i) * 0.016)
            }
            return brain.action
        }
        #expect(reaction([970, 990, 1005, 1025, 1010]) == nil)
        #expect(reaction([970, 1030, 970, 1030, 970]) == .dizzy)
    }

    @Test func secondaryButtonsDoNotRepeatAPrimarySwat() {
        let brain = PetBrain(settings: settings(), bounds: screen)
        var cues: [SoundCue] = []
        brain.onSound = { cues.append($0) }
        let point = CGPoint(x: 900, y: 350)
        brain.pointer(PointerEvent(.down(.left), at: point), at: 0)
        brain.pointer(PointerEvent(.down(.right), at: point), at: 0.1)
        brain.pointer(PointerEvent(.up(.right), at: point), at: 0.2)
        brain.pointer(PointerEvent(.up(.left), at: point), at: 0.3)
        #expect(cues == [.left, .right])
    }

    @Test func aLostReleaseDoesNotKeepTheDisplayRunning() {
        let brain = PetBrain(settings: settings(), bounds: screen)
        let center = CGPoint(x: screen.midX, y: screen.midY)
        brain.pointer(PointerEvent(.down(.left), at: center), at: 0)
        #expect(run(brain, for: 2).nextFrame == .display)
        brain.stationaryPointer(pressed: false, at: 2)
        brain.stationaryPointer(pressed: true, at: 2.1)
        brain.stationaryPointer(pressed: false, at: 2.2)
        #expect(brain.advance(to: 2.21).nextFrame == .display)
        brain.stationaryPointer(pressed: false, at: 2.4)
        #expect(brain.advance(to: 2.4).nextFrame != .display)
        brain.pointer(PointerEvent(.up(.left), at: center), at: 2.5)
        #expect(brain.action == nil)
        brain.stationaryPointer(pressed: { Issue.record("No press to check"); return false }(), at: 3)
    }

    @Test func aQueuedReleaseStillPatsThePet() {
        let brain = PetBrain(settings: settings(), bounds: screen)
        let center = CGPoint(x: screen.midX, y: screen.midY)
        brain.pointer(PointerEvent(.down(.left), at: center), at: 0)
        brain.stationaryPointer(pressed: false, at: 0.1)
        brain.pointer(PointerEvent(.up(.left), at: center), at: 0.12)
        #expect(brain.action == .pat)
    }

    @Test func aReleaseClearsOnlyItsOwnButton() {
        let brain = PetBrain(settings: settings(), bounds: screen)
        let wheel = PointerEvent(.wheel(dx: 0, dy: 16))
        brain.pointer(PointerEvent(.down(.middle)), at: 0)
        brain.pointer(PointerEvent(.down(.left)), at: 0.1)
        brain.pointer(PointerEvent(.up(.left)), at: 0.2)
        brain.pointer(wheel, at: 0.3)
        #expect(brain.action == nil)
        brain.pointer(PointerEvent(.up(.middle)), at: 0.4)
        brain.pointer(wheel, at: 0.5)
        #expect(brain.action == .roll)
    }

    @Test func aRollingBallKeepsItsPlaceOnTheDesktop() throws {
        let brain = PetBrain(settings: settings { $0.yarn = true }, bounds: screen)
        _ = brain.advance(to: 0)
        brain.toss()
        let before = try #require(run(brain, for: 0.2).yarn)
        brain.setBounds(CGRect(x: -500, y: -200, width: 1800, height: 1200))
        let after = try #require(brain.advance(to: 0.2).yarn)
        #expect(before.active && after.active)
        #expect(hypot(after.position.x - before.position.x, after.position.y - before.position.y) < 1e-6)
    }

    @Test func unchangedSettingsDoNothing() {
        let brain = PetBrain(settings: settings(), bounds: screen)
        brain.play(.dance)
        run(brain, for: 1)
        var wakes = 0
        brain.onWake = { wakes += 1 }
        brain.update(settings: settings())
        #expect(wakes == 0)
        let before = brain.advance(to: 1.1).pose
        brain.update(settings: settings { $0.look.coatColor = "#ff8800" })
        #expect(wakes == 1)
        #expect(brain.advance(to: 1.1).pose.stride == before.stride && brain.action == .dance)
    }

    @Test(arguments: ["paused", "hidden", "suspended"])
    func stopsCompletely(when reason: String) {
        let brain = PetBrain(settings: settings(), bounds: screen)
        var silenced = 0, sounds = 0, wakes = 0
        brain.pointer(PointerEvent(.move(pressed: false), at: CGPoint(x: 800, y: 600)), at: 0)
        run(brain, for: 0.2)
        brain.onSilence = { silenced += 1 }
        brain.onSound = { _ in sounds += 1 }
        switch reason {
        case "paused": brain.update(settings: settings { $0.paused = true })
        case "hidden": brain.update(settings: settings { $0.visible = false })
        default: brain.suspended = true
        }
        let still = brain.advance(to: 1)
        #expect(still.nextFrame == .idle && silenced > 0)
        brain.onWake = { wakes += 1 }
        brain.pointer(PointerEvent(.move(pressed: false), at: CGPoint(x: 100, y: 100)), at: 1.1)
        brain.pointer(PointerEvent(.down(.right), at: CGPoint(x: 100, y: 100)), at: 1.2)
        #expect(wakes == 0 && sounds == 0)
        #expect(brain.advance(to: 5).position == still.position)
        brain.suspended = false
        brain.update(settings: settings())
        #expect(wakes > 0)
        // The time spent stopped doesn't count.
        #expect(brain.advance(to: 60).position == still.position)
        #expect(brain.advance(to: 60 + 1.0 / 60).nextFrame == .display)
    }

    @Test func napsAndIsWokenByFollow() {
        let brain = PetBrain(settings: settings(), bounds: screen)
        brain.pointer(PointerEvent(.move(pressed: false), at: CGPoint(x: 560, y: 380)), at: 0)
        run(brain, for: 14)
        #expect(!brain.sleeping)
        let asleep = run(brain, from: 14, for: 5)
        #expect(brain.sleeping)
        #expect(asleep.nextFrame == .after(0.1))
        brain.follow()
        _ = brain.advance(to: 19.1)
        #expect(!brain.sleeping)
    }

    @Test func reducedMotionShowsStills() {
        let brain = PetBrain(settings: settings { $0.reducedMotion = true; $0.yarn = true }, bounds: screen)
        brain.pointer(PointerEvent(.move(pressed: false), at: CGPoint(x: 900, y: 600)), at: 0)
        let still = run(brain, for: 1)
        #expect(still.nextFrame == .idle && still.position == CGPoint(x: 500, y: 350))
        #expect(still.yarn?.interactive == false)
        brain.play(.pat)
        #expect(brain.advance(to: 1).nextFrame == .after(1.2))
        #expect(brain.advance(to: 2.3).nextFrame == .idle)
        brain.play(.wave)
        let wave = brain.advance(to: 3)
        #expect(wave.pose.paw == 1 && wave.pose.side == 1 && wave.pose.sweep == 0)
        #expect(wave.pose.squash == 0 && wave.pose.turn == 0)
        #expect(wave.pose == brain.advance(to: 3.5).pose)
        #expect(brain.advance(to: 4.5).nextFrame == .idle)
    }

    @Test func survivesATinySpace() {
        let brain = PetBrain(settings: settings { $0.yarn = true }, bounds: .zero)
        #expect(brain.advance(to: 0).nextFrame == .idle)
        brain.pointer(PointerEvent(.down(.left)), at: 0)
        brain.toss()
        brain.setBounds(CGRect(x: 0, y: 0, width: 66, height: 400))
        let frame = run(brain, for: 1)
        #expect(abs(frame.size - 40) < 1e-9 && frame.position.x.isFinite)
    }
}
