import CryptoKit
import Foundation
import Observation

/// Only fixed events and catalog IDs can become counters. Feedback, errors,
/// paths and input events never enter this object.
@MainActor
@Observable
public final class Insights {
    public enum Category: String, Codable, Sendable { case usage, errors, performance }
    public enum Timing: String { case startup, frame, studioOpen = "studio_open" }
    public enum Feature: String { case renderer, app }

    private struct Consent: Codable {
        let origin: URL
        let enabled: Set<Category>
    }

    private struct Installation: Codable {
        let month: String
        let id: UUID
    }

    private struct Batch: Encodable {
        let schema = 1
        let platform = "macos"
        let id = UUID().compact
        let version: String
        let category: Category
        let counts: [String: Int]
        var installation: String?
        var feature: String?
        var code: String?
        var fingerprint: String?
    }

    private static let consentKey = "insights.consent"
    private static let installationKey = "insights.installation"
    private let defaults: UserDefaults
    private let service: MossService?
    private let send: @MainActor (Data) async -> Bool
    public private(set) var enabled: Set<Category> = []
    public private(set) var paused: Bool
    public var available: Bool { service != nil }

    @ObservationIgnored private var timer: Task<Void, Never>?
    @ObservationIgnored private var usage: [String: Int] = [:]
    @ObservationIgnored private var errors: [Feature: Int] = [:]
    @ObservationIgnored private var timings: [String: Int] = [:]
    @ObservationIgnored private var retry: [Data] = []
    @ObservationIgnored private var retryDay = ""
    @ObservationIgnored private var activeDay = ""
    @ObservationIgnored private var activeSince: SuspendingClock.Instant?

    public convenience init(paused: Bool) {
        self.init(service: .bundled, defaults: .standard, paused: paused)
    }

    init(service: MossService?, defaults: UserDefaults, paused: Bool = false,
         send: (@MainActor (Data) async -> Bool)? = nil) {
        self.service = service
        self.defaults = defaults
        self.paused = paused
        self.send = send ?? { body in await service?.report(body) ?? false }
        if let service, let data = defaults.data(forKey: Self.consentKey),
           let consent = try? JSONDecoder().decode(Consent.self, from: data), consent.origin == service.origin {
            enabled = consent.enabled
        }
        if !enabled.contains(.usage) { defaults.removeObject(forKey: Self.installationKey) }
        if enabled.isEmpty { defaults.removeObject(forKey: Self.consentKey) }
        reschedule()
    }

    isolated deinit { timer?.cancel() }

    public func set(_ category: Category, enabled value: Bool) {
        guard let service, enabled.contains(category) != value else { return }
        if value { enabled.insert(category) } else { enabled.remove(category) }
        let consent = Consent(origin: service.origin, enabled: enabled)
        defaults.set(try? JSONEncoder().encode(consent), forKey: Self.consentKey)
        if !enabled.contains(.usage) { defaults.removeObject(forKey: Self.installationKey) }
        reschedule()
    }

    public func setPaused(_ value: Bool) {
        guard paused != value else { return }
        paused = value
        reschedule()
    }

    public func clear() {
        usage.removeAll()
        errors.removeAll()
        timings.removeAll()
        defaults.removeObject(forKey: Self.installationKey)
        activeSince = nil
        activeDay = ""
        reschedule()
    }

    private func reschedule() {
        timer?.cancel()
        timer = nil
        retry.removeAll()
        if paused || !enabled.contains(.usage) {
            usage.removeAll()
            activeSince = nil
            activeDay = ""
        } else if activeSince == nil {
            activeSince = SuspendingClock().now
        }
        if paused || !enabled.contains(.errors) { errors.removeAll() }
        if paused || !enabled.contains(.performance) { timings.removeAll() }
        guard available, !paused, !enabled.isEmpty else { return }
        timer = Task { [weak self] in
            var delay = Duration.seconds(60)
            while !Task.isCancelled {
                do { try await Task.sleep(for: delay) } catch { return }
                await self?.flush()
                delay = .seconds(900)
            }
        }
    }

    public func launched(pet: String) {
        guard !paused, enabled.contains(.usage) else { return }
        usage.increment("launch")
        usage.increment("illustrated")
        countPet(pet)
    }

    public func studioOpened() {
        guard !paused, enabled.contains(.usage) else { return }
        usage.increment("studio_open")
    }

    public func companionChanged(to pet: String) {
        guard !paused, enabled.contains(.usage), PetCatalog.info(pet) != nil else { return }
        usage.increment("companion_change")
        countPet(pet)
    }

    private func countPet(_ pet: String) {
        if let info = PetCatalog.info(pet) { usage.increment("pet_" + info.id) }
    }

    public func yarnStarted() {
        guard !paused, enabled.contains(.usage) else { return }
        usage.increment("toy_start")
        usage.increment("toy_yarn")
    }

    public func handled(_ feature: Feature) {
        guard !paused, enabled.contains(.errors) else { return }
        errors.increment(feature)
    }

    public func startTiming() -> ContinuousClock.Instant? {
        !paused && enabled.contains(.performance) ? ContinuousClock().now : nil
    }

    public func record(_ metric: Timing, since start: ContinuousClock.Instant) {
        guard let now = startTiming() else { return }
        record(metric, elapsed: start.duration(to: now))
    }

    func record(_ metric: Timing, elapsed: Duration) {
        guard !paused, enabled.contains(.performance), elapsed >= .zero else { return }
        let bucket: String
        switch elapsed {
        case ...Duration.milliseconds(16): bucket = "_le_16ms"
        case ...Duration.milliseconds(33): bucket = "_le_33ms"
        case ...Duration.milliseconds(100): bucket = "_le_100ms"
        case ...Duration.milliseconds(500): bucket = "_le_500ms"
        case ...Duration.milliseconds(2000): bucket = "_le_2000ms"
        default: bucket = "_gt_2000ms"
        }
        timings.increment(metric.rawValue + bucket)
    }

    private func installation(month: String) -> String {
        if let data = defaults.data(forKey: Self.installationKey),
           let saved = try? JSONDecoder().decode(Installation.self, from: data), saved.month == month {
            return saved.id.compact
        }
        let new = Installation(month: month, id: UUID())
        defaults.set(try? JSONEncoder().encode(new), forKey: Self.installationKey)
        return new.id.compact
    }

    /// Snapshot and reset before suspending. Revoking a permission or pausing
    /// cancels this task, including a pending URLSession request.
    func flush(on date: Date = Date()) async {
        guard let service, let timer, !timer.isCancelled, !Task.isCancelled else { return }
        let day = String(date.ISO8601Format().prefix(10))
        var batches: [Batch] = []
        if let activeSince {
            let now = SuspendingClock().now
            let seconds = min(900, Int(activeSince.duration(to: now).components.seconds))
            if seconds > 0 { usage.increment("active_seconds", by: seconds) }
            self.activeSince = now
            if activeDay != day { usage.increment("active") }
            if !usage.isEmpty {
                batches.append(Batch(version: service.version, category: .usage, counts: usage,
                                     installation: installation(month: String(day.prefix(7)))))
                usage.removeAll()
            }
        }
        for (feature, count) in errors {
            // The same built-in feature and code group together on every Mac.
            let key = Data("macos:\(feature.rawValue):unexpected".utf8)
            let fingerprint = SHA256.hash(data: key).prefix(8).map { String(format: "%02x", $0) }.joined()
            batches.append(Batch(version: service.version, category: .errors, counts: ["handled": count],
                                 feature: feature.rawValue, code: "unexpected", fingerprint: fingerprint))
        }
        errors.removeAll()
        if !timings.isEmpty {
            batches.append(Batch(version: service.version, category: .performance, counts: timings))
            timings.removeAll()
        }
        // Retry a failed batch only once, without crossing a UTC day or changing its ID.
        let previous = retryDay == day ? retry : []
        retry.removeAll()
        retryDay = day
        for body in previous {
            guard !timer.isCancelled, !Task.isCancelled else { return }
            _ = await send(body)
        }
        for batch in batches {
            guard !timer.isCancelled, !Task.isCancelled, let body = try? JSONEncoder().encode(batch) else { return }
            let accepted = await send(body)
            guard !timer.isCancelled, !Task.isCancelled else { return }
            if !accepted { retry.append(body) }
            else if batch.category == .usage { activeDay = day }
        }
    }
}

private extension Dictionary where Value == Int {
    mutating func increment(_ key: Key, by delta: Int = 1) {
        self[key] = Swift.min(1_000_000, self[key, default: 0] + delta)
    }
}

private extension UUID {
    var compact: String { uuidString.lowercased().replacingOccurrences(of: "-", with: "") }
}
