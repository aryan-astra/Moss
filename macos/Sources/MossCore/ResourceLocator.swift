import Foundation

/// Finds the files bundled in Moss.app. Debug builds can run without a bundle
/// by pointing MOSS_ART_DIR and MOSS_SOUND_DIR at a checkout.
public enum ResourceLocator {
    public static var artDirectory: URL? { directory("art", variable: "MOSS_ART_DIR") }
    public static var soundDirectory: URL? { directory("sounds", variable: "MOSS_SOUND_DIR") }

    /// A file from art/, such as "commands.js".
    public static func art(_ name: String) -> URL? { existing(artDirectory, name) }

    /// A clip from sounds/, named without its extension.
    public static func sound(_ name: String) -> URL? { existing(soundDirectory, name + ".mp3") }

    private static func directory(_ name: String, variable: String) -> URL? {
        #if DEBUG
        if let path = ProcessInfo.processInfo.environment[variable], !path.isEmpty {
            return URL(filePath: path, directoryHint: .isDirectory)
        }
        #endif
        return Bundle.main.resourceURL?.appending(path: name, directoryHint: .isDirectory)
    }

    private static func existing(_ directory: URL?, _ name: String) -> URL? {
        guard let file = directory?.appending(path: name, directoryHint: .notDirectory),
              FileManager.default.fileExists(atPath: file.path(percentEncoded: false)) else { return nil }
        return file
    }
}
