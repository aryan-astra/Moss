import Foundation
import Testing
@testable import MossCore

/// Replays the traces recorded from the original art/yarn.js.
struct YarnBallTests {
    private static let url = URL(filePath: #filePath).deletingLastPathComponent().deletingLastPathComponent()
        .appending(path: "Fixtures/yarn-traces.json")

    @Test func matchesTheOriginal() throws {
        let root = try #require(JSONSerialization.jsonObject(with: Data(contentsOf: Self.url)) as? [String: Any])
        let cases = try #require(root["cases"] as? [[String: Any]])
        #expect(cases.count >= 13)
        var checked = 0
        for item in cases { checked += try replay(item) }
        #expect(checked > 250)
    }

    private func replay(_ item: [String: Any]) throws -> Int {
        let name = try #require(item["name"] as? String)
        func number(_ key: String) throws -> Double { try #require(item[key] as? Double, "\(name) \(key)") }
        let dt = try number("dt")
        let pet = try #require(item["pet"] as? [Double])
        let ops = try #require(item["ops"] as? [[Any]])
        let samples = try #require(item["samples"] as? [[Any]])
        let recorded = try #require(item["events"] as? [[Any]])
        let expectedEvents: [String] = recorded.map { "\($0[0]) \($0[1])" }

        var yarn = YarnBall(), step = 0, index = 0, targets = 0
        var events: [String] = [], lastTarget: [Double]?
        yarn.resize(width: try number("width"), height: try number("height"), size: try number("size"),
                    homeY: try number("homeY"))

        func compare(_ op: String) throws {
            let sample = samples[index], at = Comment(rawValue: "\(name) #\(index) \(op)")
            index += 1
            #expect(sample[0] as? Int == step, at)
            #expect(sample[1] as? String == op, at)
            let values = [yarn.position.x, yarn.position.y, yarn.radius, yarn.rotation]
            for (i, value) in values.enumerated() {
                #expect(abs(value - (try #require(sample[i + 2] as? Double))) < 2e-6, at)
            }
            #expect(yarn.active == sample[6] as? Bool, at)
            guard sample.count > 7 else { return }
            let thread = try #require(sample[7] as? [Double])
            #expect(thread.count == yarn.thread.count * 2)
            for (i, point) in yarn.thread.enumerated() {
                #expect(abs((point.x - yarn.position.x) / yarn.radius - thread[2 * i]) < 1.1e-5, at)
                #expect(abs((point.y - yarn.position.y) / yarn.radius - thread[2 * i + 1]) < 1.1e-5, at)
            }
        }
        func drain() {
            for event in yarn.takeEvents() {
                switch event {
                case .target(let x, let y): (targets, lastTarget) = (targets + 1, [x, y])
                case .thrown: events.append("\(step) throw")
                default: events.append("\(step) \(event)")
                }
            }
        }

        // The case only records how often steps were sampled through its samples.
        let sampled = Set(samples.compactMap { $0[1] as? String == "step" ? $0[0] as? Int : nil })
        try compare("start")
        for op in ops {
            let kind = try #require(op.first as? String)
            let a: [Double] = op.dropFirst().compactMap { $0 as? Double }
            switch kind {
            case "step":
                let canBat = op.count > 2 ? op[2] as? Bool ?? true : true
                for _ in 0..<Int(a[0]) {
                    yarn.step(dt: dt, petX: pet[0], petY: pet[1], canBat: canBat)
                    step += 1
                    drain()
                    if sampled.contains(step) { try compare("step") }
                }
            case "resize": yarn.resize(width: a[0], height: a[1], size: a[2], homeY: a[3])
            case "toss": yarn.toss()
            case "park": yarn.park()
            case "pause": yarn.setPaused(op[1] as? Bool ?? false)
            case "grab": yarn.grab(at: CGPoint(x: a[0], y: a[1]), time: a[2] / 1000)
            case "drag": yarn.drag(to: CGPoint(x: a[0], y: a[1]), time: a[2] / 1000)
            case "release": yarn.release(at: CGPoint(x: a[0], y: a[1]), time: a[2] / 1000)
            case "cancel": yarn.cancel()
            default: Issue.record("Unknown op \(kind)")
            }
            drain()
            if kind != "step" { try compare(kind) }
        }
        try compare("end")
        #expect(index == samples.count, "\(name)")
        #expect(events == expectedEvents, "\(name)")
        #expect(targets == item["targetCount"] as? Int, "\(name)")
        if let expected = item["lastTarget"] as? [Double] {
            let last = try #require(lastTarget)
            #expect(abs(last[0] - expected[0]) < 2e-6 && abs(last[1] - expected[1]) < 2e-6, "\(name)")
        }
        return index
    }

    @Test func doesNothingWithoutRoom() {
        var yarn = YarnBall()
        yarn.toss()
        yarn.grab(at: .zero, time: 0)
        yarn.park()
        yarn.step(dt: 0.1, petX: 0, petY: 0)
        #expect(!yarn.active)
        #expect(!yarn.contains(.zero))
        #expect(yarn.takeEvents().isEmpty)
        yarn.resize(width: 400, height: 300, size: 80)
        #expect(yarn.contains(yarn.position))
        yarn.toss()
        yarn.resize(width: 0, height: 300, size: 80)
        #expect(!yarn.active)
        yarn.resize(width: 400, height: 300, size: 80)
        #expect(yarn.position.x.isFinite && yarn.rotation.isFinite)
    }

    @Test func shiftKeepsMomentumAndPlace() {
        var yarn = YarnBall()
        yarn.resize(width: 1000, height: 700, size: 80)
        yarn.toss()
        for _ in 0..<10 { yarn.step(dt: 1 / 60, petX: 0, petY: 0) }
        var moved = yarn
        _ = moved.takeEvents()
        moved.shift(dx: 120, dy: -40)
        moved.resize(width: 1000, height: 700, size: 80)
        #expect(moved.velocity == yarn.velocity && moved.rotation == yarn.rotation)
        #expect(moved.takeEvents().isEmpty)
        for (a, b) in zip([moved.position] + moved.thread, [yarn.position] + yarn.thread) {
            #expect(abs(a.x - b.x - 120) < 1e-9 && abs(a.y - b.y + 40) < 1e-9)
        }
        // Out of the new space: clamped by the resize, still without a throw.
        moved.shift(dx: -5000, dy: 0)
        moved.resize(width: 1000, height: 700, size: 80)
        #expect(moved.position.x == moved.radius && moved.velocity == yarn.velocity)
        #expect(moved.takeEvents().isEmpty)

        var parked = YarnBall()
        parked.resize(width: 1000, height: 700, size: 80)
        let home = parked.position
        parked.shift(dx: 300, dy: 300)
        parked.resize(width: 1000, height: 700, size: 80)
        #expect(parked.position == home)
        #expect(!parked.active && parked.takeEvents().isEmpty)

        // A hold stays under a pointer that shifts along.
        yarn.park()
        yarn.grab(at: yarn.position, time: 0)
        yarn.shift(dx: -100, dy: 0)
        yarn.resize(width: 900, height: 700, size: 80)
        let held = yarn.position
        yarn.drag(to: held, time: 0.01)
        #expect(yarn.isHeld && yarn.position == held && yarn.velocity == .zero)
    }

    @Test func staysInBoundsWhateverHappens() {
        var random = SystemRandomNumberGenerator()
        var yarn = YarnBall(), time = 0.0
        yarn.resize(width: 500, height: 300, size: 100)
        for _ in 0..<5000 {
            time += 0.01
            let point = CGPoint(x: .random(in: -200...700, using: &random), y: .random(in: -200...500, using: &random))
            switch Int.random(in: 0..<40, using: &random) {
            case 0: yarn.toss()
            case 1: yarn.grab(at: point, time: time)
            case 2...4: yarn.drag(to: point, time: time)
            case 5: yarn.release(at: point, time: time)
            case 6: yarn.cancel()
            default: yarn.step(dt: 0.016, petX: point.x, petY: point.y)
            }
            #expect(yarn.position.x >= yarn.radius && yarn.position.x <= 500 - yarn.radius)
            #expect(yarn.position.y >= yarn.radius && yarn.position.y <= 300 - yarn.radius)
            #expect(yarn.thread.allSatisfy { hypot($0.x - yarn.position.x, $0.y - yarn.position.y) < 3.9 * yarn.radius })
        }
    }
}
