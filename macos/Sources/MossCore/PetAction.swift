/// The gestures a pet can be asked for. Sleep, busy and idle last until
/// something else happens. The rest play once.
public enum PetAction: String, CaseIterable, Codable, Sendable {
    case pat, dizzy, wave, dance, jump, speak, roll, sleep, busy, idle

    /// Length of the gesture in seconds.
    public var duration: Double {
        switch self {
        case .roll: 0.65
        case .pat: 1.2
        case .wave: 1.45
        case .dizzy: 2.5
        case .dance: 3.15
        case .jump: 0.58
        case .speak: 1
        case .sleep, .busy, .idle: .infinity
        }
    }
}
