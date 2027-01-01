import Foundation

public struct ContactDraft: Equatable, Sendable {
    public static let address = "aryan.connectit@gmail.com"
    public var kind = "bug"
    public var subject = ""
    public var message = ""
    public var email = ""

    public init() {}

    public var validationError: String? {
        guard ["bug", "idea", "question", "praise", "other"].contains(kind) else {
            return "Choose a topic."
        }
        // The service measures lengths in UTF-16 code units.
        guard subject.validContactText(), (1...120).contains(subject.trimmedContactText.utf16.count) else {
            return "Write a one-line subject of up to 120 characters."
        }
        guard message.validContactText(multiline: true), (1...4000).contains(message.trimmedContactText.utf16.count) else {
            return "Write a message of up to 4,000 characters."
        }
        guard email.validContactText(), Self.validEmail(email.trimmedContactText) else {
            return "Enter one email address or leave it blank."
        }
        return nil
    }

    private static func validEmail(_ value: String) -> Bool {
        if value.isEmpty { return true }
        guard value.utf8.count <= 254, value.utf8.allSatisfy({ (33...126).contains($0) }) else { return false }
        let parts = value.split(separator: "@", omittingEmptySubsequences: false)
        guard parts.count == 2 else { return false }
        let local = parts[0]
        guard (1...64).contains(local.count), !local.hasPrefix("."), !local.hasSuffix("."), !local.contains(".."),
              local.allSatisfy({ $0.isLetter || $0.isNumber || "!#$%&'*+/=?^_`{|}~.-".contains($0) }) else { return false }
        let labels = parts[1].split(separator: ".", omittingEmptySubsequences: false)
        guard labels.count >= 2, labels.last?.contains(where: { $0.isLetter }) == true else { return false }
        return labels.allSatisfy { label in
            (1...63).contains(label.count) && !label.hasPrefix("-") && !label.hasSuffix("-") &&
                label.allSatisfy { $0.isLetter || $0.isNumber || $0 == "-" }
        }
    }

    private var mailSubject: String { "[Moss \(kind)] \(subject.trimmedContactText)" }

    private var mailBody: String {
        let body = message.trimmedContactText
            .replacingOccurrences(of: "\r\n", with: "\n")
            .replacingOccurrences(of: "\r", with: "\n")
            .replacingOccurrences(of: "\n", with: "\r\n")
        let reply = email.trimmedContactText
        return reply.isEmpty ? body : "\(body)\r\n\r\nReply to: \(reply)"
    }

    public var copyText: String {
        "To: \(Self.address)\r\nSubject: \(mailSubject)\r\n\r\n\(mailBody)"
    }

    public var emailURL: URL? {
        let unreserved = CharacterSet(charactersIn: "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._~")
        guard validationError == nil,
              let title = mailSubject.addingPercentEncoding(withAllowedCharacters: unreserved),
              let body = mailBody.addingPercentEncoding(withAllowedCharacters: unreserved) else { return nil }
        let url = "mailto:\(Self.address)?subject=\(title)&body=\(body)"
        return url.utf8.count <= 2000 ? URL(string: url) : nil
    }
}

private extension String {
    var trimmedContactText: String {
        trimmingCharacters(in: .whitespacesAndNewlines.union(CharacterSet(charactersIn: "\u{FEFF}")))
    }

    func validContactText(multiline: Bool = false) -> Bool {
        unicodeScalars.allSatisfy { scalar in
            if multiline && (scalar == "\t" || scalar == "\n" || scalar == "\r") { return true }
            return scalar.properties.generalCategory != .control &&
                (multiline || (scalar != "\u{2028}" && scalar != "\u{2029}"))
        }
    }
}

/// Keep this in memory for an unconfirmed draft. Retrying sends the same bytes and ID.
public struct ContactSubmission: Sendable {
    public let draft: ContactDraft
    public let body: Data
    private let id: String

    public init?(draft: ContactDraft) {
        guard draft.validationError == nil else { return nil }
        let id = UUID().uuidString.lowercased()
        var fields = [
            "id": id, "platform": "macos", "kind": draft.kind,
            "subject": draft.subject.trimmedContactText, "message": draft.message.trimmedContactText
        ]
        let email = draft.email.trimmedContactText
        if !email.isEmpty { fields["email"] = email }
        guard let data = try? JSONEncoder().encode(fields) else { return nil }
        self.draft = draft
        self.id = id
        body = data
    }

    public func confirmed(status: Int, mimeType: String?, data: Data) -> Bool {
        struct Receipt: Decodable {
            let saved: Bool
            let id: String
            let duplicate: Bool
        }
        guard mimeType?.lowercased() == "application/json",
              let receipt = try? JSONDecoder().decode(Receipt.self, from: data),
              receipt.saved, receipt.id == id else { return false }
        return status == (receipt.duplicate ? 200 : 201)
    }
}
