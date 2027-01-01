import Foundation

/// The signed build selects the only server. Preferences and launch arguments
/// cannot turn reporting on in an offline build or redirect a private message.
public struct MossService: Sendable {
    public static let bundled: MossService? = {
        let info = Bundle.main.infoDictionary
        guard let origin = info?["MossServiceOrigin"] as? String,
              let version = info?["CFBundleShortVersionString"] as? String else { return nil }
        return MossService(origin: origin, version: version)
    }()

    public let origin: URL
    let version: String

    init?(origin: String, version: String) {
        guard origin.hasPrefix("https://") else { return nil }
        let host = origin.dropFirst(8)
        let labels = host.split(separator: ".", omittingEmptySubsequences: false)
        guard host.utf8.count <= 253, labels.count >= 2, labels.last?.utf8.contains(where: { (97...122).contains($0) }) == true,
              host != "localhost", !host.hasSuffix(".localhost"),
              labels.allSatisfy({ label in
                  (1...63).contains(label.utf8.count) && label.first != "-" && label.last != "-" &&
                  label.utf8.allSatisfy { (97...122).contains($0) || (48...57).contains($0) || $0 == 45 }
              }), let url = URL(string: origin), url.host == String(host), url.absoluteString == origin else { return nil }
        let parts = version.split(separator: ".", omittingEmptySubsequences: false)
        guard parts.count == 3, parts.allSatisfy({ part in
            guard let number = UInt16(part) else { return false }
            return String(number) == part
        }) else { return nil }
        self.origin = url
        self.version = version
    }

    public func submit(_ message: ContactSubmission) async -> Bool {
        guard let (response, data) = await post(.contact, message.body) else { return false }
        return message.confirmed(status: response.statusCode, mimeType: response.mimeType, data: data)
    }

    func report(_ body: Data) async -> Bool {
        guard let (response, data) = await post(.insights, body),
              response.statusCode == 200, response.mimeType == "application/json" else { return false }
        return Self.accepted(data)
    }

    static func accepted(_ data: Data) -> Bool {
        struct Receipt: Decodable { let accepted: Int }
        guard let receipt = try? JSONDecoder().decode(Receipt.self, from: data) else { return false }
        return receipt.accepted == 0 || receipt.accepted == 1
    }

    enum Route: String { case contact, insights }

    func request(_ route: Route, _ body: Data) -> URLRequest {
        let url = origin.appending(path: "v1").appending(path: route.rawValue)
        var request = URLRequest(url: url, cachePolicy: .reloadIgnoringLocalCacheData, timeoutInterval: 15)
        request.httpMethod = "POST"
        request.httpBody = body
        request.httpShouldHandleCookies = false
        request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        request.setValue("application/json", forHTTPHeaderField: "Accept")
        request.setValue("Moss", forHTTPHeaderField: "User-Agent")
        return request
    }

    private func post(_ route: Route, _ body: Data) async -> (HTTPURLResponse, Data)? {
        guard !Task.isCancelled else { return nil }
        let config = URLSessionConfiguration.ephemeral
        config.httpCookieStorage = nil
        config.urlCredentialStorage = nil
        config.urlCache = nil
        config.timeoutIntervalForResource = 15
        let session = URLSession(configuration: config, delegate: NoRedirects(), delegateQueue: nil)
        defer { session.invalidateAndCancel() }
        do {
            let (bytes, response) = try await session.bytes(for: request(route, body))
            guard let http = response as? HTTPURLResponse else { return nil }
            var data = Data()
            for try await byte in bytes {
                guard !Task.isCancelled, data.count < 16_384 else { return nil }
                data.append(byte)
            }
            return (http, data)
        } catch {
            return nil
        }
    }
}

final class NoRedirects: NSObject, URLSessionTaskDelegate {
    func urlSession(_ session: URLSession, task: URLSessionTask, willPerformHTTPRedirection response: HTTPURLResponse,
                    newRequest request: URLRequest) async -> URLRequest? { nil }
}
