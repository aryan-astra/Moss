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

    private struct Page {
        let surface: IOSurface
        let context: CGContext
    }

    private let engine: ArtEngine
    private let painter = PathPainter()
    private let slot: Int
    private var fresh = true
    private var live: Sticker?
    private var still: Sticker?
    private var pages: [Page] = []
    private var latest = 0

    public init(engine: ArtEngine) {
        self.engine = engine
        slot = engine.claimSlot()
    }

    isolated deinit { engine.releaseSlot(slot) }

    /// The next frame of a live pet. Show it at the corner `PetBrain.painted`
    /// returns. After an error the previous picture is still good.
    public func render(_ frame: PetFrame, settings: PetSettings, scale: Double) throws -> Picture {
        let side = frame.size * Artboard.extent
        // Like the web component, draw at 2x even for a 1x display.
        let pixels = Int((side * min(max(scale, 2), 3)).rounded())
        if live?.pixels != pixels {
            live = Sticker(pixels: pixels)
            pages.removeAll()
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
        let page = try nextPage(pixels, rows)
        page.surface.lock(options: [], seed: nil)
        defer { page.surface.unlock(options: [], seed: nil) }
        live.finish(
            into: page.surface.baseAddress.assumingMemoryBound(to: UInt32.self),
            rowLength: page.surface.bytesPerRow / 4, rows: rows,
            pose: frame.pose, feet: painter.feet, rise: frame.rise / side * Artboard.units)
        try react(drawing, page.context, rows, live.scale)
        return Picture(
            surface: page.surface, anchors: anchors,
            size: CGSize(width: side, height: side * Double(rows) / Double(pixels)))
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
        context.flush()
    }

    /// Setting the same surface again wouldn't redraw a layer, and one still
    /// on screen must not change. Two or three pages usually go round.
    private func nextPage(_ width: Int, _ height: Int) throws -> Page {
        for step in 1..<max(2, pages.count) where pages.count > 1 {
            let index = (latest + step) % pages.count
            if !pages[index].surface.isInUse {
                latest = index
                return pages[index]
            }
        }
        if pages.count == 4 {
            latest = (latest + 1) % pages.count
            return pages[latest]
        }
        guard let surface = IOSurface(properties: [
            .width: width, .height: height, .bytesPerElement: 4, .pixelFormat: 0x4247_5241 as UInt32, // BGRA
        ]), let context = CGContext(
            data: surface.baseAddress, width: width, height: height, bitsPerComponent: 8,
            bytesPerRow: surface.bytesPerRow, space: artColorSpace, bitmapInfo: artBitmapInfo)
        else { throw ArtError.damaged("no memory") }
        if let profile = artColorSpace.copyPropertyList() {
            IOSurfaceSetValue(surface as IOSurfaceRef, kIOSurfaceColorSpace, profile)
        }
        pages.append(Page(surface: surface, context: context))
        latest = pages.count - 1
        return pages[latest]
    }
}
