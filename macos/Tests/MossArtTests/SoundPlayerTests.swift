import AVFoundation
import MossCore
import os
import Testing
@testable import MossArt

@MainActor
struct SoundPlayerTests {
    nonisolated private static let sounds: URL? = {
        let package = URL(filePath: #filePath).deletingLastPathComponent().deletingLastPathComponent()
            .deletingLastPathComponent()
        let places = [
            ProcessInfo.processInfo.environment["MOSS_SOUND_DIR"].map { URL(filePath: $0) },
            package.appending(path: "node_modules/getmoss/sounds"),
            package.deletingLastPathComponent().deletingLastPathComponent().appending(path: "npm/sounds"),
        ]
        return places.compactMap(\.self).first { FileManager.default.fileExists(atPath: $0.path) }
    }()

    @Test func missingFilesAreQuietlySkipped() async {
        let player = SoundPlayer(volume: 0) { _ in nil }
        player.play(.jump, pet: "midnight")
        player.play(.pat, pet: "dragon")
        let status = await player.status()
        #expect(status.played == 0 && status.failed == 1 && !status.running)
        player.stop()
    }

    @Test func damagedFilesAreQuietlySkipped() async throws {
        let file = FileManager.default.temporaryDirectory.appending(path: "moss-\(UUID().uuidString).mp3")
        try Data("not a sound".utf8).write(to: file)
        defer { try? FileManager.default.removeItem(at: file) }
        let player = SoundPlayer(volume: 0) { _ in file }
        player.play(.jump, pet: "midnight")
        #expect(await player.status().failed == 1)
    }

    @Test(.enabled(if: sounds != nil, "The getmoss clips are not installed."))
    func everyClipDecodes() throws {
        for url in try FileManager.default.contentsOfDirectory(
            at: #require(Self.sounds), includingPropertiesForKeys: nil) where url.pathExtension == "mp3" {
            let file = try AVAudioFile(forReading: url)
            #expect(file.length > 0 && file.processingFormat.channelCount == 1, "\(url.lastPathComponent)")
        }
    }

    /// Needs an output device, so it only runs when MOSS_PLAY_SOUND is set. Near silent.
    @Test(.enabled(if: sounds != nil && ProcessInfo.processInfo.environment["MOSS_PLAY_SOUND"] != nil))
    func playsMixesAndGoesQuiet() async throws {
        let sounds = try #require(Self.sounds)
        let player = SoundPlayer(volume: 0.02) { sounds.appending(path: $0 + ".mp3") }
        let clock = ContinuousClock()
        let blocked = clock.measure { player.play(.speak, pet: "waffle") }
        let ready = await clock.measure { _ = await player.status() }
        print("main thread \(blocked), first clip ready after \(ready)")
        #expect(blocked < .milliseconds(5))
        for cue in [SoundCue.left, .bat, .jump] { player.play(cue, pet: "midnight") }
        // The duck is 44.1 kHz and the cat 24 kHz, on the same track.
        try await Task.sleep(for: .milliseconds(500))
        player.play(.speak, pet: "midnight")
        let status = await player.status()
        #expect(status.running && status.played == 5 && status.failed == 0)

        // A running engine is left alone. A stopped one is replaced by the next clip.
        await player.mixer.changeOutput(stopping: false)
        #expect(await player.status().running)
        await player.mixer.changeOutput(stopping: true)
        #expect(await !player.status().running)
        player.play(.roll, pet: "midnight")
        let peak = await player.mixer.peak(for: .milliseconds(400))
        print("peak level \(peak)")
        #expect(peak > 0.0001 && peak < 0.02)

        try await Task.sleep(for: .seconds(3.5))
        #expect(await !player.status().running)

        player.play(.dance, pet: "midnight")
        #expect(await player.status().running)
        player.stop()
        #expect(await !player.status().running)
    }
}

extension SoundMixer {
    /// What the system does after a device change.
    fileprivate func changeOutput(stopping: Bool) async {
        guard let engine = rig?.engine else { return }
        if stopping { engine.stop() }
        NotificationCenter.default.post(name: .AVAudioEngineConfigurationChange, object: engine)
        try? await Task.sleep(for: .milliseconds(50))
    }

    /// The loudest sample that reaches the output.
    fileprivate func peak(for duration: Duration) async -> Float {
        guard let mixer = rig?.engine.mainMixerNode else { return 0 }
        let box = LevelBox()
        mixer.installTap(onBus: 0, bufferSize: 1024, format: nil) { @Sendable buffer, _ in box.add(buffer) }
        try? await Task.sleep(for: duration)
        mixer.removeTap(onBus: 0)
        return box.peak
    }
}

private final class LevelBox: Sendable {
    private let level = OSAllocatedUnfairLock(initialState: Float(0))
    var peak: Float { level.withLock { $0 } }

    func add(_ buffer: AVAudioPCMBuffer) {
        guard let samples = buffer.floatChannelData?[0] else { return }
        let loudest = (0..<Int(buffer.frameLength)).reduce(Float(0)) { max($0, abs(samples[$1])) }
        level.withLock { $0 = max($0, loudest) }
    }
}
