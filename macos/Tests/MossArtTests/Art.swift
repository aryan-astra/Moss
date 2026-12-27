import Foundation
@testable import MossArt

/// The scripts from the checkout, as the build bundles them.
@MainActor
enum Art {
    static let root = URL(filePath: #filePath).deletingLastPathComponent().deletingLastPathComponent()
        .deletingLastPathComponent().deletingLastPathComponent()

    static let scripts = [
        "src/Moss.Windows/Art/Live/commands.js", "src/Moss.Windows/Art/Live/companions.js", "macos/Art/frame.js",
    ].map { root.appending(path: $0) }

    static func engine() throws -> ArtEngine { try ArtEngine(scripts: scripts) }
}
