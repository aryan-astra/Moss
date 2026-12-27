import Foundation
import Testing
@testable import MossCore

struct SoundCueTests {
    /// The getmoss clips: from the environment, the npm install, or a copy beside the repo.
    static let sounds: URL? = {
        let package = URL(filePath: #filePath).deletingLastPathComponent().deletingLastPathComponent()
            .deletingLastPathComponent()
        let places = [
            ProcessInfo.processInfo.environment["MOSS_SOUND_DIR"].map { URL(filePath: $0) },
            package.appending(path: "node_modules/getmoss/sounds"),
            package.deletingLastPathComponent().deletingLastPathComponent().appending(path: "npm/sounds"),
        ]
        return places.compactMap(\.self).first { FileManager.default.fileExists(atPath: $0.path) }
    }()

    @Test func everyPetHasAVoice() {
        #expect(Set(SoundCueSelector.profiles.keys) == Set(PetCatalog.all.map(\.id)))
    }

    @Test(.enabled(if: sounds != nil, "The getmoss clips are not installed."))
    func everyClipExists() throws {
        let sounds = try #require(Self.sounds)
        for pet in PetCatalog.all {
            for cue in SoundCue.allCases {
                var selector = SoundCueSelector()
                // Three pats walk through the cats' whole cycle.
                for turn in 0..<3 {
                    let chosen = selector.select(cue, pet: pet.id, now: Double(turn) * 10)
                    let clip = try #require(chosen)
                    let file = sounds.appending(path: clip.file + ".mp3")
                    #expect(FileManager.default.fileExists(atPath: file.path), "\(pet.id) \(cue) \(clip.file)")
                    #expect(clip.group == cue.group)
                }
            }
        }
    }

    @Test func choosesFilesPitchAndVolume() throws {
        func clip(_ cue: SoundCue, _ pet: String, _ random: Double = 0.5) -> SoundClip? {
            var selector = SoundCueSelector()
            return selector.select(cue, pet: pet, now: 0, random: { random })
        }
        #expect(clip(.wave, "tiger")?.file == "cat-trill")
        #expect(clip(.wave, "wolf")?.file == "fox")
        #expect(clip(.speak, "hamster")?.file == "mouse")
        #expect(clip(.pat, "waffle")?.file == "pat-duck")
        #expect(clip(.dizzy, "lion")?.file == "cat-dizzy")
        #expect(clip(.dizzy, "frog")?.file == "dizzy")
        #expect(clip(.throwing, "frog")?.file == "yarn-throw")
        #expect(clip(.pat, "dragon") == nil)
        // Voices and paws carry the pet's pitch. Toys and movement don't.
        #expect(abs(try #require(clip(.left, "lion")).rate - 0.79) < 1e-12)
        #expect(abs(try #require(clip(.jump, "lion")).rate - 1) < 1e-12)
        #expect(abs(try #require(clip(.jump, "lion", 0)).rate - 0.97) < 1e-12)
        #expect(abs(try #require(clip(.wave, "tiger")).volume - 0.455) < 1e-12)
        #expect(abs(try #require(clip(.wave, "wolf")).volume - 0.455 * 0.72) < 1e-12)
    }

    @Test func throttlesLikeTheOriginal() {
        var selector = SoundCueSelector()
        func plays(_ cue: SoundCue, _ now: Double) -> Bool { selector.select(cue, pet: "midnight", now: now) != nil }
        #expect(plays(.left, 0))
        #expect(!plays(.right, 0.09)) // any paw blocks the next
        #expect(plays(.right, 0.1))
        #expect(plays(.pat, 0.1)) // other groups are free
        #expect(!plays(.speak, 0.5))
        #expect(plays(.speak, 0.6))
        #expect(plays(.dizzy, 0))
        #expect(!plays(.dizzy, 1.1))
        #expect(plays(.jump, 1.1)) // a new movement replaces the old one
        #expect(!plays(.jump, 1.2))
        #expect(plays(.dizzy, 1.2))
        #expect(plays(.throwing, 2))
        #expect(plays(.bat, 2.01))
    }

    @Test func patsCycleOnlyWhenHeard() {
        var selector = SoundCueSelector()
        func pat(_ now: Double) -> String? { selector.select(.pat, pet: "mew", now: now)?.file }
        #expect(pat(0) == nil)
        func purr(_ now: Double) -> String? { selector.select(.pat, pet: "soot", now: now)?.file }
        #expect(purr(0) == "cat-pat")
        #expect(purr(0.1) == nil)
        #expect(purr(1) == "cat-purr")
        #expect(purr(2) == "cat-pat-2")
        #expect(purr(3) == "cat-pat")
        selector.reset()
        #expect(purr(3) == "cat-pat")
    }
}
