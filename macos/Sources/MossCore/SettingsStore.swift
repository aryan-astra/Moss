import Foundation
import Observation

/// The one copy of the user's settings. Assigning always leaves valid values,
/// and a slider drag is written to disk once it settles.
@MainActor
@Observable
public final class SettingsStore {
    private static let key = "settings"

    public var settings: PetSettings {
        get { current }
        set {
            let next = newValue.validated()
            guard next != current else { return }
            let previous = current
            current = next
            onChange?(previous, next)
            saveSoon()
        }
    }

    /// True until something has been saved, so the first launch can say hello.
    public let isFirstRun: Bool

    private var current: PetSettings
    @ObservationIgnored public var onChange: ((PetSettings, PetSettings) -> Void)?
    @ObservationIgnored private let defaults: UserDefaults
    @ObservationIgnored private var pending: Task<Void, Never>?

    public init(defaults: UserDefaults = .standard) {
        self.defaults = defaults
        let data = defaults.data(forKey: Self.key)
        isFirstRun = data == nil
        current = data.flatMap { try? JSONDecoder().decode(PetSettings.self, from: $0) } ?? PetSettings()
    }

    /// Write any pending change now. Call before quitting.
    public func save() {
        pending?.cancel()
        pending = nil
        guard let data = try? JSONEncoder().encode(current) else { return }
        defaults.set(data, forKey: Self.key)
    }

    private func saveSoon() {
        pending?.cancel()
        pending = Task { [weak self] in
            try? await Task.sleep(for: .milliseconds(400))
            if !Task.isCancelled { self?.save() }
        }
    }
}
