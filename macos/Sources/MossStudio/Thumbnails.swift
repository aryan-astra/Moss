import CoreGraphics
import Foundation
import MossArt
import MossCore

/// Paints the picker's stills one at a time, so typing and the preview stay
/// smooth, and keeps the latest one for each pet and style.
@MainActor
final class Thumbnails {
    struct Key: Hashable {
        var pet: String
        var variant: Variant
        var look: PetLook
        var pixels: Int
    }

    typealias Paint = @MainActor (Key) throws -> CGImage

    private struct Slot: Hashable {
        var pet: String
        var variant: Variant
    }

    private let paint: Paint
    private var images: [Slot: (key: Key, image: CGImage)] = [:]
    private var tail: Task<CGImage?, Never>?

    init(paint: @escaping Paint) { self.paint = paint }

    convenience init(engine: ArtEngine) {
        let renderer = PetRenderer(engine: engine)
        self.init { key in
            try renderer.image(pet: key.pet, variant: key.variant, look: key.look, pixels: key.pixels)
        }
    }

    func cached(_ key: Key) -> CGImage? {
        guard let slot = images[Slot(pet: key.pet, variant: key.variant)], slot.key == key else { return nil }
        return slot.image
    }

    /// Nil if the request was cancelled or the pet couldn't be drawn.
    func image(_ key: Key) async -> CGImage? {
        if let image = cached(key) { return image }
        // Let the look settle before repainting everything in view.
        if images[Slot(pet: key.pet, variant: key.variant)] != nil {
            try? await Task.sleep(for: .milliseconds(200))
        }
        guard !Task.isCancelled else { return nil }
        let previous = tail
        let turn = Task { () -> CGImage? in
            _ = await previous?.value
            // Give input and the display a turn between drawings.
            await Task.yield()
            return Task.isCancelled ? nil : make(key)
        }
        tail = turn
        return await withTaskCancellationHandler { await turn.value } onCancel: { turn.cancel() }
    }

    private func make(_ key: Key) -> CGImage? {
        if let image = cached(key) { return image }
        guard let image = try? paint(key) else { return nil }
        images[Slot(pet: key.pet, variant: key.variant)] = (key, image)
        return image
    }
}
