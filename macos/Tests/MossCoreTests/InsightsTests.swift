import Foundation
import Testing
@testable import MossCore

@MainActor
struct InsightsTests {
    private let defaults: MemoryDefaults
    private let service: MossService
    private let day = Date(timeIntervalSince1970: 0)

    init() throws {
        defaults = try #require(MemoryDefaults(suiteName: "moss-report-tests"))
        service = try #require(MossService(origin: "https://moss.example.org", version: "2.7.1"))
    }

    private func fields(_ data: Data) throws -> [String: Any] {
        try #require(try JSONSerialization.jsonObject(with: data) as? [String: Any])
    }

    @Test func disabledOrUnconfiguredNeverCollects() async {
        var sent: [Data] = []
        for origin in [nil, service] {
            let reports = Insights(service: origin, defaults: defaults) { sent.append($0); return true }
            if origin == nil {
                reports.set(.usage, enabled: true)
                reports.set(.errors, enabled: true)
                reports.set(.performance, enabled: true)
            }
            #expect(reports.enabled.isEmpty)
            reports.launched(pet: "moss")
            reports.handled(.renderer)
            #expect(reports.startTiming() == nil)
            await reports.flush()
            #expect(sent.isEmpty)
            #expect(defaults.data(forKey: "insights.installation") == nil)
        }
    }

    @Test func usageIDsRotateMonthlyAndAreRemovedOnRevocation() async throws {
        var sent: [Data] = []
        let reports = Insights(service: service, defaults: defaults) { sent.append($0); return true }
        reports.studioOpened()
        reports.set(.usage, enabled: true)
        reports.launched(pet: "moss")
        reports.companionChanged(to: "private text")
        reports.companionChanged(to: "bao")
        reports.yarnStarted()
        reports.handled(.app)
        await reports.flush(on: day)
        await reports.flush(on: day.addingTimeInterval(86_400))
        await reports.flush(on: day.addingTimeInterval(31 * 86_400))
        try #require(sent.count == 3)
        let first = try fields(sent[0])
        #expect(Set(first.keys) == ["schema", "id", "version", "platform", "category", "counts", "installation"])
        #expect(first["platform"] as? String == "macos")
        #expect(first["category"] as? String == "usage")
        #expect(first["version"] as? String == "2.7.1")
        let counts = try #require(first["counts"] as? [String: Int])
        #expect(counts["launch"] == 1 && counts["active"] == 1 && counts["illustrated"] == 1)
        #expect(counts["pet_moss"] == 1 && counts["pet_bao"] == 1 && counts["companion_change"] == 1)
        #expect(counts["toy_start"] == 1 && counts["toy_yarn"] == 1)
        #expect(counts["studio_open"] == nil && counts["pet_private text"] == nil)
        let ids = try sent.map { body in
            let batch = try fields(body)
            return try #require(batch["installation"] as? String)
        }
        #expect(ids[0].count == 32 && ids[0] == ids[1] && ids[1] != ids[2])
        reports.set(.usage, enabled: false)
        #expect(defaults.data(forKey: "insights.installation") == nil)
        reports.set(.usage, enabled: true)
        await reports.flush(on: day)
        try #require(sent.count == 4)
        #expect(try fields(sent[3])["installation"] as? String != ids[0])
        reports.clear()
        #expect(defaults.data(forKey: "insights.installation") == nil)
        #expect(reports.enabled == [.usage])
    }

    @Test func diagnosticsAndTimingsAreIndependentAndExcludeUsageID() async throws {
        var sent: [Data] = []
        let reports = Insights(service: service, defaults: defaults) { sent.append($0); return true }
        reports.set(.errors, enabled: true)
        reports.handled(.renderer)
        reports.record(.frame, elapsed: .milliseconds(16))
        reports.set(.performance, enabled: true)
        reports.record(.frame, elapsed: .milliseconds(17))
        reports.record(.frame, elapsed: .milliseconds(33))
        reports.record(.studioOpen, elapsed: .milliseconds(100))
        reports.record(.startup, elapsed: .milliseconds(2001))
        reports.launched(pet: "moss")
        await reports.flush()
        try #require(sent.count == 2)
        let error = try fields(sent[0]), timing = try fields(sent[1])
        #expect(Set(error.keys) == ["schema", "id", "version", "platform", "category", "counts", "feature", "code", "fingerprint"])
        #expect(error["category"] as? String == "errors")
        #expect(error["feature"] as? String == "renderer")
        #expect(error["code"] as? String == "unexpected")
        #expect((error["fingerprint"] as? String)?.count == 16)
        #expect(error["counts"] as? [String: Int] == ["handled": 1])
        #expect(Set(timing.keys) == ["schema", "id", "version", "platform", "category", "counts"])
        #expect(timing["category"] as? String == "performance")
        #expect(timing["counts"] as? [String: Int] == [
            "frame_le_33ms": 2, "studio_open_le_100ms": 1, "startup_gt_2000ms": 1,
        ])
        #expect(defaults.data(forKey: "insights.installation") == nil)
        reports.handled(.app)
        reports.set(.errors, enabled: false)
        reports.record(.frame, elapsed: .milliseconds(9))
        reports.setPaused(true)
        #expect(reports.startTiming() == nil)
        reports.setPaused(false)
        await reports.flush()
        #expect(sent.count == 2)
        let reopened = Insights(service: service, defaults: defaults, paused: true)
        #expect(reopened.enabled == [.performance])
        let changed = MossService(origin: "https://other.example.org", version: "2.7.1")
        #expect(Insights(service: changed, defaults: defaults).enabled.isEmpty)
    }

    @Test func retriesOnceUsingIdenticalBytesAndDropsOldReports() async {
        var sent: [Data] = []
        let reports = Insights(service: service, defaults: defaults) { sent.append($0); return false }
        reports.set(.errors, enabled: true)
        reports.handled(.app)
        await reports.flush(on: day)
        await reports.flush(on: day)
        await reports.flush(on: day)
        #expect(sent.count == 2 && sent.first == sent.last)
        reports.handled(.app)
        await reports.flush(on: day)
        await reports.flush(on: day.addingTimeInterval(86_400))
        #expect(sent.count == 3)
        reports.handled(.app)
        await reports.flush(on: day)
        reports.set(.errors, enabled: false)
        reports.set(.errors, enabled: true)
        await reports.flush(on: day)
        #expect(sent.count == 4)
    }
}
