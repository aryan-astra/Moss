import Foundation

public enum Variant: String, Codable, CaseIterable, Sendable {
    case original, anime
}

/// These numbers are also the garment and thread selectors in the shared artists.
public enum Outfit: Int, Codable, CaseIterable, Sendable {
    case none = 0, sweater = 1, tee = 2, scarf = 3
}

public enum ThreadColor: Int, Codable, CaseIterable, Sendable {
    case pine = 0, berry = 1, honey = 2, sky = 3, plum = 4
}

/// Colours are #rrggbb, or nil for the pet's own. Sizes are multipliers.
public struct PetLook: Codable, Equatable, Hashable, Sendable {
    public static let sizes = 0.75...1.25

    public var coatColor: String?
    public var eyeColor: String?
    public var earColor: String?
    public var eyeSize = 1.0
    public var earSize = 1.0
    public var outfit = Outfit.none
    public var mittens = false
    public var thread = ThreadColor.pine

    public init(
        coatColor: String? = nil, eyeColor: String? = nil, earColor: String? = nil,
        eyeSize: Double = 1, earSize: Double = 1,
        outfit: Outfit = .none, mittens: Bool = false, thread: ThreadColor = .pine
    ) {
        self.coatColor = coatColor
        self.eyeColor = eyeColor
        self.earColor = earColor
        self.eyeSize = eyeSize
        self.earSize = earSize
        self.outfit = outfit
        self.mittens = mittens
        self.thread = thread
    }

    public init(from decoder: any Decoder) throws {
        let values = try decoder.container(keyedBy: CodingKeys.self)
        // The shared look format also accepts sizes supplied as text.
        func size(_ key: CodingKeys) -> Double {
            if let number: Double = values.lenient(key) { return number }
            guard let text: String = values.lenient(key),
                  let number = Double(text.trimmingCharacters(in: .whitespacesAndNewlines)),
                  number.isFinite else { return 1 }
            return number
        }
        coatColor = values.lenient(.coatColor)
        eyeColor = values.lenient(.eyeColor)
        earColor = values.lenient(.earColor)
        eyeSize = size(.eyeSize)
        earSize = size(.earSize)
        outfit = values.lenient(.outfit) ?? outfit
        mittens = values.lenient(.mittens) ?? mittens
        thread = values.lenient(.thread) ?? thread
    }

    public func validated() -> PetLook {
        PetLook(
            coatColor: Self.color(coatColor), eyeColor: Self.color(eyeColor), earColor: Self.color(earColor),
            eyeSize: eyeSize.clamped(to: Self.sizes, fallback: 1),
            earSize: earSize.clamped(to: Self.sizes, fallback: 1),
            outfit: outfit, mittens: mittens, thread: thread)
    }

    private static func color(_ value: String?) -> String? {
        guard let value = value?.trimmingCharacters(in: .whitespacesAndNewlines).lowercased(),
              value.utf8.count == 7, value.hasPrefix("#"),
              value.utf8.dropFirst().allSatisfy({ (48...57).contains($0) || (97...102).contains($0) })
        else { return nil }
        return value
    }
}

public struct PetSettings: Codable, Equatable, Sendable {
    public static let sizes = 48.0...160.0
    public static let speeds = 0.4...2.0

    public var visible = true
    public var paused = false
    public var pet = PetCatalog.defaultPet
    public var variant = Variant.original
    public var look = PetLook()
    public var size = 80.0
    public var speed = 1.0
    public var yarn = false
    public var sound = true
    public var reducedMotion = false
    public var showOverFullScreen = false

    public init() {}

    /// A missing or damaged field falls back to its default. The rest survive.
    public init(from decoder: any Decoder) throws {
        let values = try decoder.container(keyedBy: CodingKeys.self)
        visible = values.lenient(.visible) ?? visible
        paused = values.lenient(.paused) ?? paused
        pet = values.lenient(.pet) ?? pet
        variant = values.lenient(.variant) ?? variant
        look = values.lenient(.look) ?? look
        size = values.lenient(.size) ?? size
        speed = values.lenient(.speed) ?? speed
        yarn = values.lenient(.yarn) ?? yarn
        sound = values.lenient(.sound) ?? sound
        reducedMotion = values.lenient(.reducedMotion) ?? reducedMotion
        showOverFullScreen = values.lenient(.showOverFullScreen) ?? showOverFullScreen
        self = validated()
    }

    public func validated() -> PetSettings {
        var result = self
        if PetCatalog.info(pet) == nil { result.pet = PetCatalog.defaultPet }
        result.look = look.validated()
        result.size = size.clamped(to: Self.sizes, fallback: 80)
        result.speed = speed.clamped(to: Self.speeds, fallback: 1)
        return result
    }
}

private extension KeyedDecodingContainer {
    func lenient<T: Decodable>(_ key: Key) -> T? {
        (try? decodeIfPresent(T.self, forKey: key)) ?? nil
    }
}

private extension Double {
    func clamped(to range: ClosedRange<Double>, fallback: Double) -> Double {
        isFinite ? Swift.min(Swift.max(self, range.lowerBound), range.upperBound) : fallback
    }
}
