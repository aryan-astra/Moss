import AppKit
import Darwin

// Run before AppKit, preferences, login items, hot keys or event monitors.
if CommandLine.arguments.dropFirst().contains("--smoke-test") {
    do {
        try BundleSmokeTest.checkService()
        try BundleSmokeTest.run()
        print("Moss bundle smoke test passed")
        exit(EXIT_SUCCESS)
    } catch {
        FileHandle.standardError.write(Data("Moss bundle smoke test failed: \(error)\n".utf8))
        exit(EXIT_FAILURE)
    }
}

let app = NSApplication.shared
let delegate = AppDelegate()
app.delegate = delegate
app.setActivationPolicy(.accessory)
app.run()
