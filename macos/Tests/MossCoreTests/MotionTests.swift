import Foundation
import Testing
@testable import MossCore

/// Replays the traces recorded from the original art/motion.js.
struct MotionTests {
    private typealias T = Traces
    /// The traces are rounded to six decimals.
    private let tolerance = 2e-6

    @Test(arguments: [-1.0, 0.0, 1.0])
    func waveKeepsOnePawRaisedForThreeSweeps(side: Double) {
        var motion = Motion()
        var state = MotionState(action: .wave, age: 0)
        state.side = side
        let duration = PetAction.wave.duration
        var crossings = 0, previous = 1.0
        for step in 0...240 {
            let progress = Double(step) / 240
            state.age = duration * progress
            motion.step(dt: duration / 240, state: state)
            let pose = motion.pose
            #expect(pose.side == (side < 0 ? -1.0 : 1.0))
            #expect(pose.attack == 0 && abs(pose.sweep) <= 1)
            if progress < 0.07 || progress > 0.94 { #expect(pose.paw == 0) }
            if (0.25...0.77).contains(progress) { #expect(pose.paw == 1) }
            if pose.sweep * previous < 0 { crossings += 1 }
            previous = pose.sweep
        }
        #expect(crossings == 6)
        #expect(abs(previous - 0.64) < tolerance)
        motion.step(dt: 0.01, state: MotionState())
        #expect(motion.pose.paw == 0 && motion.pose.sweep == 0)
    }

    @Test func releasingADragMidGripKeepsTheOriginalPawLoaded() {
        var motion = Motion(), state = MotionState()
        state.dx = 32
        state.side = -1
        state.pressed = true
        for _ in 0..<20 { motion.step(dt: 1.0 / 120, state: state) }
        #expect(motion.pose.reach == .left && motion.pose.attack == 1)
        state.dragging = true
        motion.step(dt: 0.04, state: state)
        let first = motion.pose.supportPaw
        #expect(motion.pose.reach == .drag && first > -1 && first < 0)
        state.pressed = false
        state.dragging = false
        motion.step(dt: 0.04, state: state)
        #expect(motion.pose.supportPaw == first && motion.pose.reach == .both)
        for _ in 0..<30 { motion.step(dt: 1.0 / 120, state: state) }
        #expect(motion.pose.reach == nil && motion.pose.drag == 0 && motion.pose.supportPaw == 0)
    }

    @Test func onlyInkyHasAnExtendedReach() {
        for pet in PetCatalog.all {
            var motion = Motion(), state = MotionState()
            state.pet = pet.id
            state.dx = 1000
            motion.swat(side: 1)
            motion.step(dt: 0.05, state: state)
            let reach = hypot(motion.pose.aimX, motion.pose.aimY)
            #expect(abs(reach - (pet.id == "inky" ? 31 : 23)) < tolerance)
            state.dx = 0
            state.dy = 1000
            motion.step(dt: 0.05, state: state)
            #expect(abs(motion.pose.aimY - (pet.id == "inky" ? 27 : 23)) < tolerance)
        }
    }

    @Test func posesMatchTheOriginal() throws {
        let root = try T.load("motion")
        let scenarios = T.objects(root["scenarios"])
        #expect(scenarios.count > 10)
        for item in scenarios {
            var motion = Motion(), state = MotionState(), step = 0
            var wanted = T.rows(item)[...]
            #expect(!wanted.isEmpty)
            let dt = T.number(item["dt"])
            merge(root["defaults"], into: &state)
            for part in T.objects(item["parts"]) {
                if T.bool(part["reset"]) { motion.reset() }
                merge(part["set"], into: &state)
                if let side = part["swat"] as? NSNumber { motion.swat(side: side.doubleValue) }
                for i in 0..<Int(T.number(part["steps"])) {
                    state.age = T.number(part["age0"]) + (T.bool(part["hold"]) ? 0 : Double(i + 1) * dt)
                    motion.step(dt: dt, state: state)
                    step += 1
                    while let row = wanted.first, Int(T.number(row["step"])) == step {
                        wanted.removeFirst()
                        #expect(motion.attacking == T.bool(row["attacking"]))
                        guard matches(motion.pose, row, "\(item["name"] ?? "") step \(step)") else { return }
                    }
                }
            }
            #expect(wanted.isEmpty)
        }
    }

    @Test func pursuitMatchesTheOriginal() throws {
        let cases = T.objects(try T.load("pursuit")["cases"])
        #expect(cases.count > 5)
        for item in cases {
            let start = T.numbers(item["start"]), change = item["retarget"] as? T.Object
            var target = T.numbers(item["target"]), body = Body(x: start[0], y: start[1], vx: start[2], vy: start[3])
            var step = 0, last = 0.0, total = 0.0
            for sample in item["samples"] as? [[Any]] ?? [] {
                let want = T.numbers(sample)
                while step < Int(want[0]) {
                    step += 1
                    if let change, Int(T.number(change["step"])) == step { target = T.numbers(change["target"]) }
                    last = body.pursue(
                        stopX: target[0], stopY: target[1], size: T.number(item["size"]),
                        width: T.number(item["width"]), height: T.number(item["height"]),
                        dt: T.number(item["dt"]), attacking: T.bool(item["attacking"]))
                    total += last
                }
                for (got, want) in zip([body.x, body.y, body.vx, body.vy, last, total], want.dropFirst()) {
                    #expect(abs(got - want) <= tolerance, "\(item["name"] ?? "") step \(step)")
                }
            }
        }
    }

    @Test func chaseMatchesTheOriginal() throws {
        let cases = T.objects(try T.load("chase")["cases"])
        #expect(cases.count >= 4)
        for item in cases {
            let start = T.numbers(item["start"])
            try #require(start.count == 2)
            let width = T.number(item["width"]), height = T.number(item["height"])
            let dt = T.number(item["dt"]), steps = Int(T.number(item["stepsPerFrame"]))
            var body = Body(x: start[0], y: start[1]), motion = Motion(), state = MotionState()
            state.size = T.number(item["size"])
            state.speed = T.number(item["speed"])
            var frame = 0, points = T.objects(item["points"])[...]
            var target = (x: body.x, y: body.y), stop = target
            let rows = T.rows(item)
            #expect(!rows.isEmpty)
            for row in rows {
                while frame < Int(T.number(row["frame"])) {
                    frame += 1
                    if let point = points.first, Int(T.number(point["frame"])) == frame {
                        points.removeFirst()
                        target = (T.number(point["x"]), T.number(point["y"]))
                        // The element anchors the gap once per pointer event.
                        let dx = target.x - body.x, dy = target.y - body.y
                        let gap = min(1, state.size * 0.5 / max(1, hypot(dx, dy)))
                        stop = (target.x - dx * gap, target.y - dy * gap)
                        state.age = 0
                        if let side = point["swat"] as? Double { motion.swat(side: side) }
                    }
                    for _ in 0..<steps {
                        let distance = body.pursue(
                            stopX: stop.x, stopY: stop.y, size: state.size, width: width, height: height,
                            dt: dt * state.speed, attacking: motion.attacking)
                        state.age = distance == 0 ? state.age + dt : 0
                        state.distance = distance
                        state.vx = body.vx * state.speed
                        state.vy = body.vy * state.speed
                        state.dx = target.x - body.x
                        state.dy = target.y - body.y
                        motion.step(dt: dt, state: state)
                    }
                }
                let values = ["frame": Double(frame), "x": body.x, "y": body.y,
                              "vx": body.vx, "vy": body.vy, "age": state.age]
                guard matches(motion.pose, row, "\(item["name"] ?? "") frame \(frame)", values: values) else { return }
            }
            #expect(points.isEmpty)
        }
    }

    @Test func strokesMatchTheOriginal() throws {
        let cases = T.objects(try T.load("stroke")["cases"])
        #expect(cases.count > 10)
        for item in cases {
            var stroke = Stroke(), got: [String] = []
            for (i, point) in (item["points"] as? [[Any]] ?? []).enumerated() {
                let near = (item["near"] as? [Any]).map { T.bool($0[i]) } ?? T.bool(item["near"])
                let reaction = stroke.reaction(
                    x: T.number(point[0]), time: T.number(point[1]), size: T.number(item["size"]), near: near)
                if let reaction { got.append("\(i) \(reaction.rawValue)") }
            }
            let want = (item["results"] as? [[Any]] ?? []).map { "\(Int(T.number($0[0]))) \($0[1])" }
            #expect(got == want, "\(item["name"] ?? "")")
        }
    }

    @Test func restIsDrawnLessOften() {
        var motion = Motion(), state = MotionState()
        var slow = 0, blinking = 0
        for i in 0..<1200 {
            state.age = Double(i) / 120
            motion.step(dt: 1.0 / 120, state: state)
            let wait = motion.restingInterval(age: state.age)
            #expect(wait >= 1.0 / 30 && wait <= 0.1)
            if wait > 0.09 { slow += 1 }
            if motion.pose.blink > 0 {
                blinking += 1
                #expect(wait < 0.04)
            }
        }
        #expect(slow > 900 && blinking > 0)
    }

    private func merge(_ values: Any?, into state: inout MotionState) {
        for (key, value) in values as? T.Object ?? [:] {
            switch key {
            case "vx": state.vx = T.number(value)
            case "vy": state.vy = T.number(value)
            case "dx": state.dx = T.number(value)
            case "dy": state.dy = T.number(value)
            case "size": state.size = T.number(value)
            case "speed": state.speed = T.number(value)
            case "side": state.side = T.number(value)
            case "pressed": state.pressed = T.bool(value)
            case "dragging": state.dragging = T.bool(value)
            case "distance": state.distance = (value as? NSNumber)?.doubleValue
            case "action": state.action = (value as? String).flatMap(PetAction.init)
            default: Issue.record("Unknown state \(key)")
            }
        }
    }

    private func matches(
        _ pose: PetPose, _ row: T.Object, _ label: String, values: [String: Double] = [:]
    ) -> Bool {
        var got = values
        for child in Mirror(reflecting: pose).children { got[child.label ?? ""] = child.value as? Double }
        for (key, value) in row where !["step", "attacking"].contains(key) {
            if key == "action" {
                guard (value as? String) == (pose.reach?.rawValue ?? pose.action?.rawValue) else {
                    Issue.record("\(label) action")
                    return false
                }
            } else {
                guard let mine = got[key], abs(mine - T.number(value)) <= tolerance else {
                    Issue.record("\(label) \(key): \(got[key] ?? .nan), expected \(value)")
                    return false
                }
            }
        }
        return true
    }
}
