import Foundation
import MossArt
import MossCore

/// Exercises the same resource lookup, JavaScript and painter as the desktop
/// app without creating windows or opening an audio device.
@MainActor
enum BundleSmokeTest {
    struct Failure: Error, CustomStringConvertible {
        let description: String
    }

    static func checkService() throws {
        guard let origin = Bundle.main.infoDictionary?["MossServiceOrigin"] as? String,
              origin == "disabled" || MossService.bundled != nil else {
            throw Failure(description: "Missing or invalid service configuration")
        }
    }

    static func run() throws {
        let pets = PetCatalog.all
        guard pets.count == 52, Set(pets.map(\.id)).count == pets.count else {
            throw Failure(description: "Expected 52 unique companions")
        }
        let renderer = PetRenderer(engine: try ArtEngine.load())
        let bounds = CGRect(x: 0, y: 0, width: 500, height: 500)
        for pet in pets {
            var settings = PetSettings()
            settings.pet = pet.id
            settings.sound = false
            for variant in Variant.allCases {
                settings.variant = variant
                let brain = PetBrain(settings: settings, bounds: bounds)
                let picture = try renderer.render(brain.advance(to: 0), settings: settings, scale: 2)
                guard picture.size.width > 0, picture.size.height > 0,
                      picture.anchors.head != nil, picture.anchors.headRadius > 0 else {
                    throw Failure(description: "Invalid \(variant.rawValue) frame for \(pet.id)")
                }
            }
        }
        try checkSounds(locate: ResourceLocator.sound)
    }

    static func checkSounds(locate: (String) -> URL?) throws {
        var checked = Set<String>()
        for pet in PetCatalog.all {
            var selector = SoundCueSelector()
            var time = 0.0
            for cue in SoundCue.allCases {
                // Three consecutive pats cover every cat clip.
                for _ in 0..<(cue == .pat ? 3 : 1) {
                    time += 10
                    guard let clip = selector.select(cue, pet: pet.id, now: time, random: { 0.5 }) else {
                        throw Failure(description: "Missing \(cue.rawValue) cue for \(pet.id)")
                    }
                    guard checked.insert(clip.file).inserted else { continue }
                    guard let url = locate(clip.file), url.isFileURL,
                          let values = try? url.resourceValues(forKeys: [.isRegularFileKey, .fileSizeKey]),
                          values.isRegularFile == true, (values.fileSize ?? 0) > 0,
                          FileManager.default.isReadableFile(atPath: url.path) else {
                        throw Failure(description: "Missing or empty sound \(clip.file).mp3")
                    }
                }
            }
        }
    }
}
