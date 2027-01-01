import Foundation

public enum SoundCue: String, CaseIterable, Sendable {
    case left, right, both, bat, throwing = "throw", jump, roll, dance, dizzy, pat, wave, speak

    /// Each group plays one clip at a time.
    public enum Group: Int, CaseIterable, Sendable {
        case voice, paw, toy, movement
    }

    public var group: Group {
        switch self {
        case .pat, .wave, .speak: .voice
        case .left, .right, .both: .paw
        case .throwing, .bat: .toy
        case .jump, .roll, .dance, .dizzy: .movement
        }
    }
}

/// One clip to play. The rate shifts the pitch with the speed.
public struct SoundClip: Equatable, Sendable {
    public var file: String
    public var group: SoundCue.Group
    public var rate: Double
    public var volume: Double

    public init(file: String, group: SoundCue.Group, rate: Double, volume: Double) {
        self.file = file
        self.group = group
        self.rate = rate
        self.volume = volume
    }
}

/// Chooses clips as getmoss art/sound.js does. Related pets share a voice,
/// with a small pitch difference for their size and temperament.
public struct SoundCueSelector: Sendable {
    private struct Track: Sendable {
        var cue: SoundCue, next: TimeInterval
    }

    private var tracks = [Track?](repeating: nil, count: SoundCue.Group.allCases.count)
    private var stroke = 0

    public init() {}

    /// Nil when the pet is unknown or the cue comes too soon after the last one.
    /// `now` is in seconds on any steady clock, `random` returns 0..<1.
    public mutating func select(
        _ cue: SoundCue, pet: String, now: TimeInterval, random: () -> Double = { .random(in: 0..<1) }
    ) -> SoundClip? {
        guard let (voice, pitch) = Self.profiles[pet] else { return nil }
        let cat = voice == "mew" || voice == "mrow"
        let group = cue.group
        let repeats = group == .paw || group == .voice
        if let last = tracks[group.rawValue], repeats || last.cue == cue, now < last.next { return nil }

        let file: String
        switch cue {
        case .pat:
            file = cat ? ["cat-pat", "cat-purr", "cat-pat-2"][stroke % 3] : "pat-" + voice
            if cat { stroke += 1 }
        case .wave: file = cat ? "cat-trill" : voice
        case .speak: file = voice
        case .dizzy: file = cat ? "cat-dizzy" : "dizzy"
        case .left: file = "paw-left"
        case .right: file = "paw-right"
        case .both: file = "paw-both"
        case .bat: file = "yarn-bat"
        case .throwing: file = "yarn-throw"
        case .jump, .roll, .dance: file = cue.rawValue
        }

        let gap = switch group {
        case .paw: 0.095
        case .voice: 0.48
        case .toy, .movement: cue == .dizzy ? 1.15 : 0.17
        }
        tracks[group.rawValue] = Track(cue: cue, next: now + gap)
        return SoundClip(
            file: file, group: group,
            rate: (repeats ? pitch : 1) * (0.97 + 0.06 * random()),
            volume: (0.43 + 0.05 * random()) * (cue == .wave && !cat ? 0.72 : 1))
    }

    public mutating func reset() {
        self = Self()
    }

    static let profiles: [String: (voice: String, pitch: Double)] = [
        "midnight": ("mrow", 1), "soot": ("mrow", 1.06), "snorlax": ("mew", 1),
        "tiger": ("mrow", 0.86), "lion": ("mrow", 0.79), "persian": ("mew", 0.92),
        "sphynx": ("mew", 1.08), "bengal": ("mew", 1.04), "ragdoll": ("mew", 0.89),
        "munchkin": ("mew", 1.14), "shorthair": ("mew", 0.97), "bobtail": ("mew", 1.02), "fold": ("mew", 0.95),
        "pip": ("dog", 1), "spitz": ("dog", 1.1), "collie": ("dog", 0.94), "terrier": ("dog", 1.14),
        "pug": ("dog", 0.91), "dachshund": ("dog", 1.06), "retriever": ("dog", 0.86),
        "wolf": ("fox", 0.79), "ember": ("fox", 1), "bramble": ("hedgehog", 1), "clover": ("rabbit", 1),
        "pipkin": ("mouse", 1), "hamster": ("mouse", 0.87), "boba": ("panda", 1), "maple": ("bear", 1),
        "moss": ("bean", 1), "lark": ("bird", 1), "ayush": ("finch", 1), "puck": ("penguin", 1),
        "ducky": ("duck", 1.06), "waffle": ("duck", 1), "skipper": ("aviator", 1),
        "inky": ("octopus", 1), "axolotl": ("octopus", 1.16), "capybara": ("capybara", 1),
        "frog": ("frog", 1), "hermit": ("shell", 1),
        "quire": ("finch", 0.93), "vesper": ("bird", 0.71), "nib": ("mouse", 1.18),
        "tamar": ("hedgehog", 0.93), "possum": ("rabbit", 0.86), "otter": ("fox", 1.22), "bao": ("bean", 0.88),
        "clippy": ("bean", 1.12), "dot": ("bean", 1.24), "merlin": ("bear", 0.9),
        "rocky": ("dog", 1.16), "f1": ("bean", 0.78),
    ]
}
