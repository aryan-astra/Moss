import Foundation
import Testing
@testable import MossCore

struct MossServiceTests {
    @Test func acceptsOnlyBareHTTPSOriginsAndCanonicalVersions() {
        for origin in [
            "disabled", "", "http://example.com", "https://example.com/", "https://example.com:443",
            "https://example.com?", "https://example.com#test", "https://user@example.com", "https://a.b/c",
            "https://localhost", "https://x.localhost", "https://127.0.0.1", "https://[::1]", "https://a.123",
            "https://é.com", "https://Host.com", "https://abc...com", "https://a-.com", "https://-a.com",
            "https://a.com\n", "https://a.b.", "https://\(String(repeating: "a", count: 64)).org",
            "https://\(String(repeating: "abc.", count: 64))org",
        ] {
            #expect(MossService(origin: origin, version: "2.7.1") == nil)
        }
        for version in ["1", "2.7", "2.7.-1", "2.7.01", "2.7.65536", "2.7.1-beta"] {
            #expect(MossService(origin: "https://moss.example.org", version: version) == nil)
        }
        #expect(MossService(origin: "https://a-b.api.example.org", version: "2.7.65535") != nil)
    }

    @Test func onlyPostsJSONAndRefusesRedirects() async throws {
        let service = try #require(MossService(origin: "https://moss.example.org", version: "2.7.1"))
        let body = Data("{}".utf8)
        for route in [MossService.Route.contact, .insights] {
            let request = service.request(route, body)
            let url = try #require(request.url)
            #expect(url.absoluteString == "https://moss.example.org/v1/\(route.rawValue)")
            #expect(request.httpMethod == "POST")
            #expect(request.httpBody == body)
            #expect(request.value(forHTTPHeaderField: "Content-Type") == "application/json")
            #expect(!request.httpShouldHandleCookies)
            let response = try #require(HTTPURLResponse(url: url, statusCode: 307, httpVersion: nil, headerFields: nil))
            let session = URLSession(configuration: .ephemeral)
            defer { session.invalidateAndCancel() }
            // Never resume this task. Exercise the delegate without using the network.
            let destination = await NoRedirects().urlSession(
                session, task: session.dataTask(with: request), willPerformHTTPRedirection: response,
                newRequest: URLRequest(url: url.appending(path: "other")))
            #expect(destination == nil)
        }
    }

    @Test func acceptsOnlyNewOrDuplicateInsightReceipts() {
        for count in ["0", "1"] {
            #expect(MossService.accepted(Data("{\"accepted\":\(count)}".utf8)))
        }
        for body in ["", "{}", "{\"accepted\":\"1\"}", "{\"accepted\":true}", "{\"accepted\":2}"] {
            #expect(!MossService.accepted(Data(body.utf8)))
        }
    }
}
