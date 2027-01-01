import Foundation
import Testing
@testable import MossCore

struct SettingsTests {
    @Test func catalogMatchesTheSharedRoster() {
        #expect(PetCatalog.all.count == 52)
        #expect(Set(PetCatalog.all.map(\.id)).count == PetCatalog.all.count)
        #expect(PetCatalog.all.dropFirst(40).map(\.id) == [
            "quire", "vesper", "nib", "tamar", "possum", "otter", "bao", "clippy", "dot", "merlin", "rocky", "f1",
        ])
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
        #expect(valid.pet == "moss")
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

    @Test func wardrobeSurvivesSavingAndOlderLooksStillLoad() throws {
        let decoder = JSONDecoder()
        let legacy = ##"{"pet":"midnight","look":{"eyeColor":"#132456","earSize":0.9}}"##
        let saved = try decoder.decode(PetSettings.self, from: Data(legacy.utf8))
        #expect(saved.pet == "midnight")
        #expect(saved.look == PetLook(eyeColor: "#132456", earSize: 0.9))
        let invalid = #"{"pet":"bao","look":{"outfit":99,"mittens":true,"thread":-1}}"#
        let repaired = try decoder.decode(PetSettings.self, from: Data(invalid.utf8))
        #expect(repaired.pet == "bao")
        #expect(repaired.look == PetLook(mittens: true))
        for pet in PetCatalog.all {
            var settings = saved
            settings.pet = pet.id
            settings.look = PetLook(outfit: .sweater, mittens: true, thread: .berry)
            let data = try JSONEncoder().encode(settings)
            #expect(try decoder.decode(PetSettings.self, from: data) == settings)
        }
    }
}

/// Keeps values in memory. A real suite leaves an empty file in Preferences.
final class MemoryDefaults: UserDefaults {
    private var values: [String: Any] = [:]
    override func object(forKey key: String) -> Any? { values[key] }
    override func data(forKey key: String) -> Data? { values[key] as? Data }
    override func set(_ value: Any?, forKey key: String) { values[key] = value }
    override func removeObject(forKey key: String) { values[key] = nil }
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
        #expect(store.settings.pet == "moss")
        store.settings.pet = "midnight"
        store.settings.size = 5
        #expect(store.settings.size == 48)
        store.save()
        let next = SettingsStore(defaults: defaults)
        #expect(!next.isFirstRun)
        #expect(next.settings.pet == "midnight")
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
