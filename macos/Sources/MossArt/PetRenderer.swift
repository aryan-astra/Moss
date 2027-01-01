import CoreGraphics
import Foundation
import IOSurface
import MossCore

/// Paints one pet. Each live pet needs its own renderer, because it remembers
/// which paws are planted. All of them can share an engine.
@MainActor
public final class PetRenderer {
    public struct Picture {
        /// Ready for CALayer.contents. The renderer draws on it again a few
        /// frames later, so show it straight away.
        public let surface: IOSurface
        /// Points found on the drawing. Pass them to `PetBrain.painted`.
        public let anchors: PaintAnchors
        /// The size to show it at, in points.
        public let size: CGSize
    }

    private let engine: ArtEngine
    private let painter = PathPainter()
    private let slot: Int
    private var fresh = true
    private var live: Sticker?
    private var still: Sticker?
    private let pages = SurfacePool()
    private var previous: Picture?

    public init(engine: ArtEngine) {
        self.engine = engine
        slot = engine.claimSlot()
    }

    isolated deinit { engine.releaseSlot(slot) }

    /// Drop the drawing buffers while the pet is off screen. The next frame
    /// recreates them at the current display scale and plants the paws afresh.
    public func purge() {
        previous = nil
        pages.purge()
        live = nil
        still = nil
        fresh = true
    }

    /// The next frame of a live pet. Show it at the corner `PetBrain.painted`
    /// returns. After an error the previous picture is still good.
    public func render(_ frame: PetFrame, settings: PetSettings, scale: Double) throws -> Picture {
        let side = frame.size * Artboard.extent
        // Like the web component, draw at 2x even for a 1x display.
        let pixels = Int((side * min(max(scale, 2), 3)).rounded())
        if live?.pixels != pixels {
            live = Sticker(pixels: pixels)
            previous = nil
        }
        guard let live else { throw ArtError.damaged("no room") }
        let drawing = try engine.record(
            pet: settings.pet, variant: settings.variant, look: settings.look, pose: frame.pose,
            plant: frame.plant, slot: slot, fresh: fresh)
        fresh = false
        try ink(drawing, on: live)
        var anchors = painter.anchors
        if frame.pose.attack <= 0 { anchors.contact = nil }

        // An even number of rows is a whole number of points at 2x.
        let rows = Int((Double(pixels) * Artboard.aspect / 2).rounded(.up)) * 2
        let surface = try pages.draw(width: pixels, height: rows) { surface, context in
            live.finish(
                into: surface.baseAddress.assumingMemoryBound(to: UInt32.self),
                rowLength: surface.bytesPerRow / 4, rows: rows,
                pose: frame.pose, feet: painter.feet, rise: frame.rise / side * Artboard.units)
            try react(drawing, context, rows, live.scale)
        }
        guard let surface else {
            if let previous { return previous }
            throw ArtError.damaged("no writable surface")
        }
        let picture = Picture(
            surface: surface, anchors: anchors,
            size: CGSize(width: side, height: side * Double(rows) / Double(pixels)))
        previous = picture
        return picture
    }

    /// A square still for pickers and previews.
    public func image(
        pet: String, variant: Variant, look: PetLook = PetLook(), pose: PetPose = .still(), pixels: Int
    ) throws -> CGImage {
        if still?.pixels != pixels { still = Sticker(pixels: pixels) }
        guard let still, let context = CGContext(
            data: nil, width: pixels, height: pixels, bitsPerComponent: 8, bytesPerRow: 0,
            space: artColorSpace, bitmapInfo: artBitmapInfo), let data = context.data
        else { throw ArtError.damaged("no room") }
        let drawing = try engine.record(pet: pet, variant: variant, look: look, pose: pose)
        try ink(drawing, on: still)
        still.finish(
            into: data.assumingMemoryBound(to: UInt32.self), rowLength: context.bytesPerRow / 4, rows: pixels,
            pose: pose, feet: painter.feet, rise: 0)
        try react(drawing, context, pixels, still.scale)
        context.flush()
        guard let image = context.makeImage() else { throw ArtError.damaged("no memory") }
        return image
    }

    private func ink(_ drawing: ArtEngine.Drawing, on sticker: Sticker) throws {
        sticker.clear()
        try painter.paint(drawing.main, in: sticker.context, height: Double(sticker.pixels), scale: sticker.scale)
    }

    /// Zs, hearts and the like go over the edge.
    private func react(_ drawing: ArtEngine.Drawing, _ context: CGContext, _ rows: Int, _ scale: Double) throws {
        if drawing.extra[0] == 0 { return }
        try painter.paint(drawing.extra, in: context, height: Double(rows), scale: scale)
    }
}
