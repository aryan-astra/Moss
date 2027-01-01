import Foundation
import Testing
@testable import MossCore

struct ContactTests {
    private var example: ContactDraft {
        var draft = ContactDraft()
        draft.subject = "  A question  "
        draft.message = "  One\nTwo\tThree  "
        return draft
    }

    @Test func matchesServiceTextLimits() {
        #expect(ContactSubmission(draft: ContactDraft()) == nil)
        var draft = example
        draft.subject = String(repeating: "🐾", count: 60)
        draft.message = String(repeating: "🐾", count: 2000)
        #expect(draft.validationError == nil)
        draft.message += "!"
        #expect(draft.validationError != nil)
        draft.message = "OK"
        draft.subject += "!"
        #expect(draft.validationError != nil)
        for bad in [" ", "\u{feff}", "a\nb", "a\rb", "a\tb", "a\u{2028}b", "a\u{2029}b", "a\0b"] {
            draft.subject = bad
            #expect(ContactSubmission(draft: draft) == nil)
            #expect(draft.emailURL == nil)
        }
        draft = example
        draft.message = "No\u{7f}controls"
        #expect(draft.validationError != nil)
        draft = example
        draft.kind = "unknown"
        #expect(draft.validationError != nil)
    }

    @Test func replyAddressIsOptionalAndValidated() throws {
        var draft = example
        for bad in ["a..b@c.com", "a@-host.com", "two@@host.com", "a@b.123", "a@b", "a@b.co\n", "a@é.com"] {
            draft.email = bad
            #expect(draft.validationError != nil)
        }
        draft.email = "  a+reply@my-site.org "
        let submission = try #require(ContactSubmission(draft: draft))
        let fields = try JSONDecoder().decode([String: String].self, from: submission.body)
        #expect(fields["email"] == "a+reply@my-site.org")
        #expect(draft.copyText.contains("Reply to: a+reply@my-site.org"))
    }

    @Test func sendsOnlyExplicitFieldsAndRequiresMatchingReceipt() throws {
        var draft = example
        draft.email = "  "
        let submission = try #require(ContactSubmission(draft: draft))
        #expect(submission.draft == draft)
        let fields = try JSONDecoder().decode([String: String].self, from: submission.body)
        let id = try #require(fields["id"])
        #expect(UUID(uuidString: id)?.uuidString.lowercased() == id)
        #expect(fields == [
            "id": id, "kind": "bug", "platform": "macos", "subject": "A question", "message": "One\nTwo\tThree"
        ])
        let saved = Data(#"{"saved":true,"duplicate":false,"id":"\#(id)"}"#.utf8)
        let replay = Data(#"{"saved":true,"duplicate":true,"id":"\#(id)"}"#.utf8)
        #expect(submission.confirmed(status: 201, mimeType: "application/json", data: saved))
        #expect(submission.confirmed(status: 200, mimeType: "Application/JSON", data: replay))
        #expect(!submission.confirmed(status: 201, mimeType: "text/html", data: saved))
        #expect(!submission.confirmed(status: 503, mimeType: "application/json", data: saved))
        #expect(!submission.confirmed(status: 201, mimeType: "application/json", data: replay))
        for invalid in ["{}", "not JSON", #"{"saved":false,"duplicate":false,"id":"\#(id)"}"#,
                        #"{"saved":true,"id":"\#(id)"}"#, #"{"saved":1,"duplicate":false,"id":"\#(id)"}"#] {
            #expect(!submission.confirmed(status: 201, mimeType: "application/json", data: Data(invalid.utf8)))
        }
        draft.message = "An edit"
        let edited = try #require(ContactSubmission(draft: draft))
        #expect(!edited.confirmed(status: 201, mimeType: "application/json", data: saved))
    }

    @Test func mailDraftPreservesContentAndDoesNotAddRecipients() throws {
        var draft = example
        draft.subject = "A &bcc=x@y.com? # +"
        draft.message = "Hello\r\nWorld &cc=test@example.org"
        let url = try #require(draft.emailURL)
        let components = try #require(URLComponents(url: url, resolvingAgainstBaseURL: false))
        #expect(components.scheme == "mailto")
        #expect(components.path == "aryan.connectit@gmail.com")
        #expect(components.queryItems == [
            URLQueryItem(name: "subject", value: "[Moss bug] \(draft.subject)"),
            URLQueryItem(name: "body", value: draft.message)
        ])
        draft.message = String(repeating: "🐾", count: 1000)
        #expect(draft.emailURL == nil)
        #expect(draft.copyText.hasPrefix("To: aryan.connectit@gmail.com"))
        #expect(draft.copyText.hasSuffix(draft.message))
    }
}
