import Foundation
import MossCore
import Testing
@testable import MossArt

/// Runs recorded sessions of the original element, moss-pet.js, through the
/// brain and the artists together. The drawn face and paw decide what counts
/// as a pat and how far a swat leans, so neither can be tested alone.
@MainActor
struct BrainTraceTests {
    @Test func behavesLikeTheOriginalElement() throws {
        let url = Art.root.appending(path: "macos/Tests/Fixtures/brain.json")
        let root = try JSONSerialization.jsonObject(with: Data(contentsOf: url)) as? [String: Any]
        let cases = try #require(root?["cases"] as? [[String: Any]])
        #expect(cases.count >= 10)
        let engine = try Art.engine()
        for item in cases { try replay(item, engine) }
    }

    private func number(_ value: Any?) -> Double { (value as? NSNumber)?.doubleValue ?? 0 }

    private func apply(_ name: String, _ value: String?, to settings: inout PetSettings) {
        switch name {
        case "pet": settings.pet = value ?? "midnight"
        case "variant": settings.variant = value.flatMap(Variant.init) ?? .original
        case "size": settings.size = value.flatMap(Double.init) ?? 80
        case "speed": settings.speed = value.flatMap(Double.init) ?? 1
        case "sound": settings.sound = value != nil
        case "yarn": settings.yarn = value != nil
        case "paused": settings.paused = value != nil
        case "reduced-motion": settings.reducedMotion = value != nil
        default: Issue.record("Unknown attribute \(name)")
        }
    }

    private func replay(_ item: [String: Any], _ engine: ArtEngine) throws {
        let name = item["name"] as? String ?? ""
        var settings = PetSettings()
        settings.sound = false
        for (key, value) in item["attrs"] as? [String: String] ?? [:] { apply(key, value, to: &settings) }
        let brain = PetBrain(settings: settings, bounds: CGRect(x: 0, y: 0, width: 1000, height: 700))
        // Only the anchors matter here. Skip the finishing, which is slow
        // without optimisation.
        let slot = engine.claimSlot(), painter = PathPainter(), page = try #require(Sticker(pixels: 69))
        defer { engine.releaseSlot(slot) }
        var selector = SoundCueSelector(), heard: [String] = [], wanted: [String] = []
        var now = 0.0, pressed = false, checked = 0, fresh = true
        brain.onSilence = { selector.reset() }
        brain.onSound = { cue in
            if let clip = selector.select(cue, pet: brain.settings.pet, now: now) { heard.append(clip.file) }
        }
        for step in item["steps"] as? [[Any]] ?? [] {
            guard step[0] as? String != "s" else {
                wanted.append(step[1] as? String ?? "")
                continue
            }
            now = number(step[1]) / 1000
            guard step[0] as? String == "t" else {
                let point = step.count > 4 ? CGPoint(x: number(step[3]), y: number(step[4])) : .zero
                let button = [PointerEvent.Button.left, .middle, .right][step.count > 5 ? Int(number(step[5])) : 0]
                switch step[2] as? String {
                case "move": brain.pointer(PointerEvent(.move(pressed: pressed), at: point), at: now)
                case "down":
                    pressed = true
                    brain.pointer(PointerEvent(.down(button), at: point), at: now)
                case "up":
                    pressed = false
                    brain.pointer(PointerEvent(.up(button), at: point), at: now)
                case "wheel": brain.pointer(PointerEvent(.wheel(dx: point.x, dy: point.y)), at: now)
                case "play": brain.play(PetAction(rawValue: step[3] as? String ?? "") ?? .idle)
                case "follow": brain.follow()
                case "home": brain.home()
                case "toss": brain.toss()
                case "grab": brain.yarnGrab(at: point, time: now)
                case "drag": brain.yarnDrag(at: point, time: now)
                case "drop": brain.yarnRelease(at: point, time: now)
                case "set":
                    apply(step[3] as? String ?? "", step[4] as? String, to: &settings)
                    brain.update(settings: settings)
                default: Issue.record("Unknown step \(step)")
                }
                continue
            }
            let frame = brain.advance(to: now)
            let drawing = try engine.record(
                pet: settings.pet, variant: settings.variant, look: settings.look, pose: frame.pose,
                plant: frame.plant, slot: slot, fresh: fresh)
            fresh = false
            try painter.paint(drawing.main, in: page.context, height: 69, scale: 1)
            var anchors = painter.anchors
            if frame.pose.attack <= 0 { anchors.contact = nil }
            let corner = brain.painted(anchors), half = frame.size * Artboard.extent / 2
            guard step.count > 3 else { continue }
            checked += 1
            if step.count == 7 {
                // Different arm lengths change the painted centre. Check the
                // pursuit path and where the painted paw reaches independently.
                let x = number(step[2]), y = number(step[3]), attack = number(step[6])
                #expect(hypot(frame.position.x - x, frame.position.y - y) < 0.01)
                #expect(abs(frame.pose.attack - attack) < 2e-6)
                let paw = try #require(anchors.contact)
                let unit = 2 * half / Artboard.units
                let tx = number(step[4]) - paw.x * unit, ty = number(step[5]) - paw.y * unit
                let distance = hypot(tx - x, ty - y)
                let reach = min(17 * unit, distance) * attack * attack
                let cx = corner.x + half, cy = corner.y + half
                #expect(abs(hypot(cx - x, cy - y) - reach) < 0.01)
                #expect(abs(hypot(cx - tx, cy - ty) - (distance - reach)) < 0.01)
                continue
            }
            let gap = hypot(corner.x + half - number(step[2]), corner.y + half - number(step[3]))
            guard gap < 0.01 else {
                Issue.record("\(name): \(gap) points off at \(corner.x + half), \(corner.y + half), expected \(step)")
                return
            }
        }
        #expect(checked > 20)
        #expect(heard == wanted, "\(name)")
    }
}
