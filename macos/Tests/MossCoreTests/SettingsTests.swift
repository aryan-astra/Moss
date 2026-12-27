import Foundation
import Testing
@testable import MossCore

struct SettingsTests {
    @Test func catalogMatchesTheSharedRoster() {
        #expect(PetCatalog.all.count == 40)
        #expect(Set(PetCatalog.all.map(\.id)).count == 40)
        #expect(PetCatalog.info("hermit")?.label == "Hermit Crab")
        #expect(PetCatalog.info("midnight")?.label == "Midnight")
        #expect(PetCatalog.info("dragon") == nil)
    }

    @Test func validationClampsAndRepairs() {
        var settings = PetSettings()
        settings.pet = "dragon"
        settings.size = 1000
        settings.speed = .nan
        settings.look = PetLook(coatColor: "#AbCdEf", eyeColor: "red", earColor: "#12345g", eyeSize: 9, earSize: -1)
        let valid = settings.validated()
        #expect(valid.pet == "midnight")
        #expect(valid.size == 160)
        #expect(valid.speed == 1)
        #expect(valid.look == PetLook(coatColor: "#abcdef", eyeSize: 1.25, earSize: 0.75))
        #expect(valid.validated() == valid)
    }

    @Test func looksMatchTheSharedNormalization() throws {
        let cases = Traces.objects(try Traces.load("look")["cases"])
        #expect(cases.count >= 11)
        for (index, item) in cases.enumerated() {
            let input = try #require(item["input"])
            let data = try JSONSerialization.data(withJSONObject: ["look": input])
            let actual = try JSONDecoder().decode(PetSettings.self, from: data).look
            let output = try #require(item["output"] as? Traces.Object)
            let expected = PetLook(
                coatColor: output["coatColor"] as? String, eyeColor: output["eyeColor"] as? String,
                earColor: output["earColor"] as? String, eyeSize: try #require(output["eyeSize"] as? Double),
                earSize: try #require(output["earSize"] as? Double))
            #expect(actual == expected, "look case \(index)")
        }
    }

    @Test func damagedFieldsDoNotLoseTheRest() throws {
        let json = #"{"pet":"frog","size":"big","variant":"3d","yarn":true,"look":{"eyeSize":5,"coatColor":7}}"#
        let settings = try JSONDecoder().decode(PetSettings.self, from: Data(json.utf8))
        #expect(settings.pet == "frog")
        #expect(settings.size == 80)
        #expect(settings.variant == .original)
        #expect(settings.yarn)
        #expect(settings.look == PetLook(eyeSize: 1.25))
    }
}

/// Keeps values in memory. A real suite leaves an empty file in Preferences.
private final class MemoryDefaults: UserDefaults {
    private var values: [String: Any] = [:]
    override func object(forKey key: String) -> Any? { values[key] }
    override func data(forKey key: String) -> Data? { values[key] as? Data }
    override func set(_ value: Any?, forKey key: String) { values[key] = value }
}

@MainActor
struct SettingsStoreTests {
    private let defaults: UserDefaults

    init() throws {
        defaults = try #require(MemoryDefaults(suiteName: "moss-tests"))
    }

    @Test func roundTrip() {
        let store = SettingsStore(defaults: defaults)
        #expect(store.isFirstRun)
        store.settings.pet = "wolf"
        store.settings.size = 5
        #expect(store.settings.size == 48)
        store.save()
        let next = SettingsStore(defaults: defaults)
        #expect(!next.isFirstRun)
        #expect(next.settings == store.settings)
    }

    @Test func savesAfterTheLastChange() async throws {
        let store = SettingsStore(defaults: defaults)
        for size in 50...90 { store.settings.size = Double(size) }
        #expect(defaults.data(forKey: "settings") == nil)
        for _ in 0..<50 where defaults.data(forKey: "settings") == nil {
            try await Task.sleep(for: .milliseconds(100))
        }
        #expect(SettingsStore(defaults: defaults).settings.size == 90)
    }

    @Test func ignoresDamagedData() {
        defaults.set(Data("nonsense".utf8), forKey: "settings")
        #expect(SettingsStore(defaults: defaults).settings == PetSettings())
    }
}
