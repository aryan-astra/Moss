import CoreGraphics
import MossCore
import Testing
@testable import MossStudio

@MainActor
struct ThumbnailsTests {
    private struct Broken: Error {}

    private func key(_ pet: String, _ look: PetLook = PetLook()) -> Thumbnails.Key {
        Thumbnails.Key(pet: pet, variant: .original, look: look, pixels: 8)
    }

    private func dot() -> CGImage {
        CGContext(
            data: nil, width: 1, height: 1, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpaceCreateDeviceRGB(),
            bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!.makeImage()!
    }

    @Test func paintsEachPetOnce() async {
        var painted: [String] = []
        let thumbnails = Thumbnails { painted.append($0.pet); return dot() }
        let (moss, pip) = (key("moss"), key("pip"))
        #expect(thumbnails.cached(moss) == nil)
        for wanted in [moss, pip, moss] { #expect(await thumbnails.image(wanted) != nil) }
        #expect(painted == ["moss", "pip"])
        #expect(thumbnails.cached(moss) != nil)
    }

    @Test func keepsOnlyTheLatestLook() async {
        let thumbnails = Thumbnails { _ in dot() }
        let blue = key("moss", PetLook(coatColor: "#0000ff"))
        _ = await thumbnails.image(key("moss"))
        _ = await thumbnails.image(blue)
        #expect(thumbnails.cached(blue) != nil)
        #expect(thumbnails.cached(key("moss")) == nil)
    }

    @Test func skipsCancelledRequests() async {
        var painted = 0
        let thumbnails = Thumbnails { _ in painted += 1; return dot() }
        let request = Task { await thumbnails.image(key("moss")) }
        request.cancel()
        #expect(await request.value == nil)
        #expect(painted == 0)
    }

    @Test func survivesAPetThatCannotBeDrawn() async {
        let thumbnails = Thumbnails { if $0.pet == "moss" { throw Broken() }; return dot() }
        #expect(await thumbnails.image(key("moss")) == nil)
        #expect(await thumbnails.image(key("pip")) != nil)
    }
}
