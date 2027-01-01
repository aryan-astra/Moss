import CoreGraphics
import Foundation
import IOSurface
import MossCore
import Testing
@testable import MossArt

@MainActor
struct ArtTests {
    /// A small page to paint command lists on.
    @MainActor
    private struct Page {
        let painter = PathPainter()
        let sticker: Sticker

        init() throws { sticker = try #require(Sticker(pixels: 69)) }

        func paint(_ data: [Double]) throws {
            try data.withUnsafeBufferPointer {
                try painter.paint($0, in: sticker.context, height: 69, scale: 1)
            }
        }

        /// Row 0 is the top, as in the script.
        func pixel(_ x: Int, _ y: Int) throws -> UInt32 {
            sticker.context.flush()
            return try #require(sticker.context.data).assumingMemoryBound(to: UInt32.self)[y * 69 + x]
        }
    }

    @Test func drawsEveryPetInBothStyles() throws {
        let engine = try Art.engine(), page = try Page()
        for pet in PetCatalog.all {
            var streams: [[Double]] = []
            for variant in Variant.allCases {
                for action in [nil] + PetAction.allCases {
                    let drawing = try engine.record(pet: pet.id, variant: variant, look: PetLook(), pose: .still(action))
                    #expect(drawing.main.count > 100)
                    try page.painter.paint(drawing.main, in: page.sticker.context, height: 69, scale: 1)
                    #expect(page.painter.anchors.head != nil && page.painter.anchors.headRadius > 0, "\(pet.id)")
                    if action == nil { streams.append(Array(drawing.main)) }
                }
            }
            #expect(streams[0] != streams[1], "\(pet.id) styles")
        }
    }

    @Test func looksChangeTheDrawing() throws {
        let engine = try Art.engine()
        func stream(_ look: PetLook) throws -> [Double] {
            Array(try engine.record(pet: "midnight", variant: .original, look: look, pose: .still()).main)
        }
        let plain = try stream(PetLook())
        for look in [PetLook(coatColor: "#000001"), PetLook(eyeColor: "#ff0000"), PetLook(earColor: "#00ff00"),
                     PetLook(eyeSize: 1.2), PetLook(earSize: 0.8)] {
            #expect(try stream(look) != plain)
        }
        #expect(try stream(PetLook()) == plain)
    }

    @Test func wardrobeChangesTheDrawingAndClearsBetweenFrames() throws {
        let engine = try Art.engine()
        func stream(_ look: PetLook) throws -> [Double] {
            Array(try engine.record(pet: "moss", variant: .original, look: look, pose: .still(.wave)).main)
        }
        let plain = try stream(PetLook())
        for outfit in Outfit.allCases {
            let clothed = try stream(PetLook(outfit: outfit))
            if outfit != .none { #expect(clothed != plain) }
            let dressed = try ThreadColor.allCases.map {
                try stream(PetLook(outfit: outfit, mittens: true, thread: $0))
            }
            #expect(Set(dressed).count == ThreadColor.allCases.count)
            #expect(!dressed.contains(clothed))
            #expect(try stream(PetLook()) == plain)
        }
    }

    @Test func inkysExtendedArmsStayInsideTheSticker() throws {
        let engine = try Art.engine(), page = try Page()
        for side in [-1.0, 0.0, 1.0] {
            for step in 0..<24 {
                let angle = Double(step) * .pi / 12
                var motion = Motion(), state = MotionState()
                state.pet = "inky"
                state.dx = 1000 * cos(angle)
                state.dy = 1000 * sin(angle)
                motion.swat(side: side)
                for _ in 0..<45 { motion.step(dt: 1.0 / 120, state: state) }
                #expect(motion.pose.attack == 1)
                let drawing = try engine.record(
                    pet: "inky", variant: .original, look: PetLook(mittens: true), pose: motion.pose)
                try page.painter.paint(drawing.main, in: page.sticker.context, height: 69, scale: 1)
                let tip = try #require(page.painter.anchors.contact)
                #expect(max(abs(tip.x), abs(tip.y)) <= Artboard.units / 2 - 4)
            }
        }
    }

    @Test func reactionsAppearAboveTheDrawing() throws {
        let engine = try Art.engine()
        let cases: [(PetAction?, Bool)] = [
            (nil, false), (.sleep, true), (.speak, true), (.busy, true), (.pat, true), (.dizzy, true), (.jump, false),
        ]
        for (action, shown) in cases {
            let drawing = try engine.record(pet: "pip", variant: .original, look: PetLook(), pose: .still(action))
            #expect((drawing.extra[0] != 0) == shown)
        }
    }

    @Test func eachRendererPlantsItsOwnPaws() throws {
        let engine = try Art.engine()
        var motion = Motion(), state = MotionState()
        state.vx = 160
        state.dx = 80
        let slots = [engine.claimSlot(), engine.claimSlot()]
        var planted = false
        for i in 0..<60 {
            motion.step(dt: 1.0 / 60, state: state)
            func stream(_ slot: Int, _ x: Double) throws -> [Double] {
                Array(try engine.record(
                    pet: "midnight", variant: .original, look: PetLook(), pose: motion.pose,
                    plant: CGPoint(x: x, y: 0), slot: slot, fresh: i == 0).main)
            }
            // The ground passes a little too slowly, so planted paws have to lag.
            let first = try stream(slots[0], Double(i) * 0.6), free = try stream(-1, 0)
            #expect(try stream(slots[1], Double(i) * 0.6) == first)
            if first != free { planted = true }
        }
        #expect(planted)
        slots.forEach(engine.releaseSlot)
        #expect(slots.contains(engine.claimSlot()))
    }

    private static let damaged: [[Double]] = [
        [], [1], [99, 0], [-1, 0], [.nan, 0], [2, 1], [2, .nan, 0, 0], [4, 1, 2, 3, 0], [6], [10, 0],
        [9, 10, 10, 0], [11, 0, 0, 1, 1, 1e9, 0], [11, 0, 0, 1, 1, .infinity, 0], [2, 1e300, 0, 0], [6, .infinity, 0],
    ]

    @Test func rejectsDamagedStreams() throws {
        let page = try Page()
        for data in Self.damaged {
            #expect(throws: ArtError.self, "\(data)") { try page.paint(data) }
        }
        // The first one fails inside a clip that hides everything.
        #expect(throws: ArtError.self) { try page.paint([1, 2, 0, 0, 3, 1, 0, 3, 0, 1, 5, 9, 9, 99]) }
        try page.paint([1, 2, 10, 10, 3, 30, 10, 3, 30, 30, 3, 10, 30, 5, 6, Double(0xffff_0000 as UInt32), 0])
        #expect(try page.pixel(20, 20) == 0xffff_0000)
        #expect(try page.pixel(20, 40) == 0)
    }

    @Test func aFillKeepsItsPathForTheStroke() throws {
        let page = try Page()
        // A half transparent fill can't be combined with the stroke after it.
        try page.paint([
            1, 2, 10, 20, 3, 50, 20, 3, 50, 50, 3, 10, 50, 5,
            6, Double(0x80ff_0000 as UInt32), 7, Double(0xff00_ff00 as UInt32), 4, 0,
        ])
        #expect(try page.pixel(30, 20) == 0xff00_ff00)
        #expect(try page.pixel(30, 35) >> 24 == 0x80)
    }

    @Test func aClosedPointLeavesNoDot() throws {
        let page = try Page()
        try page.paint([1, 2, 30, 30, 5, 7, Double(0xff00_ff00 as UInt32), 8, 0])
        #expect(try page.pixel(30, 30) == 0)
    }

    @Test func scriptErrorsDontStopLaterDrawings() throws {
        let folder = FileManager.default.temporaryDirectory.appending(path: UUID().uuidString)
        try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        defer { try? FileManager.default.removeItem(at: folder) }
        let fault = folder.appending(path: "fault.js")
        // Wave throws, dizzy reports nonsense and jump overflows the buffer.
        try """
        var real = mossFrame;
        mossFrame = function () {
          if (mossInput[2] === 2) throw new Error('wave');
          if (mossInput[2] === 1) return 1e9;
          if (mossInput[2] === 4) { var c = createRecorder(mossBuffer); for (;;) { c.lineTo(1, 1); c.stroke(); } }
          return real();
        };
        """.write(to: fault, atomically: true, encoding: .utf8)
        let engine = try ArtEngine(scripts: Art.scripts + [fault]), renderer = PetRenderer(engine: engine)
        for action in [PetAction.wave, .dizzy, .jump] {
            #expect(throws: ArtError.self) {
                _ = try renderer.image(pet: "moss", variant: .original, pose: .still(action), pixels: 40)
            }
        }
        #expect(try renderer.image(pet: "moss", variant: .original, pixels: 40).width == 40)
        #expect(throws: ArtError.self) { _ = try renderer.image(pet: "nobody", variant: .original, pixels: 40) }
        #expect(throws: ArtError.self) { _ = try renderer.image(pet: "moss", variant: .original, pixels: 0) }
        #expect(throws: ArtError.self) { _ = try ArtEngine(scripts: [folder.appending(path: "none.js")]) }
        #expect(throws: ArtError.self) { _ = try ArtEngine(scripts: [Art.scripts[2]]) }
    }

    @Test func picturesHaveAPaperEdgeAndAShadow() throws {
        let renderer = PetRenderer(engine: try Art.engine())
        let brain = PetBrain(settings: PetSettings(), bounds: CGRect(x: 0, y: 0, width: 500, height: 500))
        let picture = try renderer.render(brain.advance(to: 0), settings: brain.settings, scale: 2)
        #expect(picture.surface.width == 264 && picture.surface.height == 318)
        #expect(picture.size == CGSize(width: 132, height: 159))
        picture.surface.lock(options: .readOnly, seed: nil)
        defer { picture.surface.unlock(options: .readOnly, seed: nil) }
        let pixels = picture.surface.baseAddress.assumingMemoryBound(to: UInt32.self)
        let row = picture.surface.bytesPerRow / 4
        var paper = 0, shadow = 0, invalid = 0
        for y in 0..<picture.surface.height {
            for x in 0..<picture.surface.width {
                let pixel = pixels[y * row + x], alpha = pixel >> 24, red = pixel >> 16 & 255
                if pixel == 0xffff_fcf6 { paper += 1 }
                if alpha > 0 && alpha < 90 && red <= 12 { shadow += 1 }
                // Premultiplied, so no channel can exceed the alpha.
                if max(red, pixel >> 8 & 255, pixel & 255) > alpha { invalid += 1 }
            }
        }
        #expect(paper > 300 && shadow > 300 && invalid == 0)
        #expect(pixels[0] == 0)
        // Consecutive pictures never share a surface.
        let next = try renderer.render(brain.advance(to: 0.02), settings: brain.settings, scale: 2)
        #expect(next.surface !== picture.surface)
    }

    @Test func busyPagesKeepTheLastPictureUntilOneIsFree() throws {
        let renderer = PetRenderer(engine: try Art.engine())
        let brain = PetBrain(settings: PetSettings(), bounds: CGRect(x: 0, y: 0, width: 500, height: 500))
        func draw(_ time: Double) throws -> PetRenderer.Picture {
            try renderer.render(brain.advance(to: time), settings: brain.settings, scale: 2)
        }
        var busy: [IOSurface] = []
        defer { for surface in busy { IOSurfaceDecrementUseCount(surface as IOSurfaceRef) } }
        for i in 0..<4 {
            let picture = try draw(Double(i) / 60)
            #expect(!busy.contains { $0 === picture.surface })
            IOSurfaceIncrementUseCount(picture.surface as IOSurfaceRef)
            busy.append(picture.surface)
        }
        let skipped = try draw(4.0 / 60)
        #expect(skipped.surface === busy[3])
        let free = busy.removeFirst()
        IOSurfaceDecrementUseCount(free as IOSurfaceRef)
        let resumed = try draw(5.0 / 60)
        #expect(resumed.surface === free)
    }

    @Test func purgingDiscardsEveryDrawingSurfaceAndRestartsAtTheSameSize() throws {
        let renderer = PetRenderer(engine: try Art.engine())
        let brain = PetBrain(settings: PetSettings(), bounds: CGRect(x: 0, y: 0, width: 500, height: 500))
        func draw(_ time: Double) throws -> PetRenderer.Picture {
            try renderer.render(brain.advance(to: time), settings: brain.settings, scale: 2)
        }
        let first = try draw(0), second = try draw(0.02)
        renderer.purge()
        renderer.purge()
        let resumed = try draw(10)
        #expect(resumed.surface !== first.surface && resumed.surface !== second.surface)
        #expect(resumed.size == second.size && resumed.anchors.head != nil)
    }
}
