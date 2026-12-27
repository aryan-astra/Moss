import Foundation

/// Recorded behaviour of the web component. See Fixtures/README.md.
enum Traces {
    typealias Object = [String: Any]

    static func load(_ name: String) throws -> Object {
        let url = URL(filePath: #filePath).deletingLastPathComponent().deletingLastPathComponent()
            .appending(path: "Fixtures/\(name).json")
        return try JSONSerialization.jsonObject(with: Data(contentsOf: url)) as? Object ?? [:]
    }

    static func objects(_ value: Any?) -> [Object] { value as? [Object] ?? [] }
    static func number(_ value: Any?) -> Double { (value as? NSNumber)?.doubleValue ?? 0 }
    static func numbers(_ value: Any?) -> [Double] { (value as? [Any] ?? []).map(number) }
    static func bool(_ value: Any?) -> Bool { (value as? NSNumber)?.boolValue ?? false }

    /// Each sample by column name, with the constant columns filled in.
    static func rows(_ item: Object) -> [Object] {
        let fields = item["fields"] as? [String] ?? [], constant = item["constant"] as? Object ?? [:]
        return (item["samples"] as? [[Any]] ?? []).map { sample in
            constant.merging(zip(fields, sample).map { ($0, $1) }) { $1 }
        }
    }
}
