import AVFoundation
import MossCore

/// Plays the pets' short clips, at most one per group. All audio work happens
/// off the main thread, and nothing runs once the last clip has faded.
@MainActor
public final class SoundPlayer {
    private var selector = SoundCueSelector()
    let mixer: SoundMixer

    /// `volume` scales every clip.
    public init(volume: Double = 1, locate: @escaping @Sendable (String) -> URL? = ResourceLocator.sound) {
        mixer = SoundMixer(volume: Float(volume), locate: locate)
    }

    public func play(_ cue: SoundCue, pet: String) {
        guard let clip = selector.select(cue, pet: pet, now: ProcessInfo.processInfo.systemUptime) else { return }
        mixer.play(clip)
    }

    /// Silences everything, for pausing, hiding or turning sound off.
    public func stop() {
        selector.reset()
        mixer.stop()
    }

    func status() async -> SoundMixer.Status { await mixer.status }
}

/// Owns the audio engine on its own serial queue, in the order of the calls.
actor SoundMixer {
    struct Status: Sendable {
        var running = false, played = 0, failed = 0
    }

    /// Opening an output device takes a moment, so it stays open between close clips.
    private static let linger = 1.5
    /// A clip that waited longer than this for a slow device is dropped, not replayed late.
    private static let patience = 1.0

    private let queue = DispatchSerialQueue(label: "moss.sound", qos: .userInitiated)
    nonisolated var unownedExecutor: UnownedSerialExecutor { queue.asUnownedSerialExecutor() }

    private let volume: Float
    private let locate: @Sendable (String) -> URL?
    private var buffers: [String: AVAudioPCMBuffer] = [:]
    private(set) var rig: SoundRig?
    private var quietAt = 0.0
    private var watching = false
    private var played = 0, failed = 0

    init(volume: Float, locate: @escaping @Sendable (String) -> URL?) {
        self.volume = volume
        self.locate = locate
    }

    nonisolated func play(_ clip: SoundClip) {
        let asked = ProcessInfo.processInfo.systemUptime
        queue.async { self.assumeIsolated { $0.start(clip, asked: asked) } }
    }

    nonisolated func stop() {
        queue.async { self.assumeIsolated { $0.rig = nil } }
    }

    var status: Status { Status(running: rig?.engine.isRunning ?? false, played: played, failed: failed) }

    private func start(_ clip: SoundClip, asked: TimeInterval) {
        guard let buffer = buffer(clip.file), let rig = openRig() else {
            failed += 1
            return
        }
        let now = ProcessInfo.processInfo.systemUptime
        if now - asked < Self.patience, rig.play(buffer, clip) { played += 1 } else { failed += 1 }
        let length = Double(buffer.frameLength) / buffer.format.sampleRate / clip.rate
        quietAt = max(quietAt, now + length + Self.linger)
        watch()
    }

    private func buffer(_ name: String) -> AVAudioPCMBuffer? {
        if let known = buffers[name] { return known }
        guard let url = locate(name), let file = try? AVAudioFile(forReading: url), file.length > 0,
              let buffer = AVAudioPCMBuffer(
                  pcmFormat: file.processingFormat, frameCapacity: AVAudioFrameCount(file.length)),
              (try? file.read(into: buffer)) != nil, buffer.frameLength > 0
        else { return nil }
        buffers[name] = buffer
        return buffer
    }

    private func openRig() -> SoundRig? {
        if let rig, rig.engine.isRunning { return rig }
        // A new engine picks up whatever the output device is now.
        rig = nil
        rig = SoundRig(volume: volume) { [weak self] in
            guard let self else { return }
            queue.async { self.assumeIsolated { $0.outputChanged() } }
        }
        return rig
    }

    /// The engine stops itself when the output device changes. It may not be
    /// released inside the notification, which is why this runs on our queue.
    private func outputChanged() {
        if let rig, !rig.engine.isRunning { self.rig = nil }
    }

    /// Checks once, when the last clip should be over. No repeating timer.
    private func watch() {
        guard !watching else { return }
        watching = true
        let wait = max(0, quietAt - ProcessInfo.processInfo.systemUptime)
        queue.asyncAfter(deadline: .now() + wait) { [weak self] in
            self?.assumeIsolated { $0.settle() }
        }
    }

    private func settle() {
        watching = false
        guard rig != nil else { return }
        if ProcessInfo.processInfo.systemUptime < quietAt { watch() } else { rig = nil }
    }
}

/// One running engine: a player and a varispeed unit per group, into the main mixer.
/// Varispeed resamples, so pitch and speed move together as they do on the web.
final class SoundRig {
    let engine = AVAudioEngine()
    private let tracks: [(player: AVAudioPlayerNode, speed: AVAudioUnitVarispeed)]
    private var formats: [AVAudioFormat?]
    private var observer: (any NSObjectProtocol)?

    init?(volume: Float, onChange: @escaping @Sendable () -> Void) {
        tracks = SoundCue.Group.allCases.map { _ in (AVAudioPlayerNode(), AVAudioUnitVarispeed()) }
        formats = tracks.map { _ in nil }
        // Without an output device, connecting nodes raises instead of throwing.
        let output = engine.outputNode.outputFormat(forBus: 0)
        guard output.sampleRate > 0, output.channelCount > 0 else { return nil }
        engine.mainMixerNode.outputVolume = volume
        for track in tracks {
            engine.attach(track.player)
            engine.attach(track.speed)
        }
        observer = NotificationCenter.default.addObserver(
            forName: .AVAudioEngineConfigurationChange, object: engine, queue: nil) { _ in onChange() }
        do { try engine.start() } catch { return nil }
    }

    deinit {
        if let observer { NotificationCenter.default.removeObserver(observer) }
        engine.stop()
    }

    func play(_ buffer: AVAudioPCMBuffer, _ clip: SoundClip) -> Bool {
        let index = clip.group.rawValue, (player, speed) = tracks[index]
        player.stop()
        if formats[index] != buffer.format {
            engine.connect(player, to: speed, format: buffer.format)
            engine.connect(speed, to: engine.mainMixerNode, format: buffer.format)
            formats[index] = buffer.format
        }
        speed.rate = Float(clip.rate)
        player.volume = Float(clip.volume)
        player.scheduleBuffer(buffer, at: nil, options: [])
        // Playing on a stopped engine raises.
        guard engine.isRunning else { return false }
        player.play()
        return true
    }
}
