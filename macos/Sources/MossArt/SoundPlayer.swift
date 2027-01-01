import AVFoundation
import MossCore

/// Plays the pets' short clips, at most one per group. All audio work happens
/// off the main thread, and nothing runs once the last clip has faded.
@MainActor
public final class SoundPlayer {
    private var selector = SoundCueSelector()
    private let time: @Sendable () -> TimeInterval
    let mixer: SoundMixer
    private var tail: Task<Void, Never>?

    /// `volume` scales every clip.
    public convenience init(volume: Double = 1, locate: @escaping @Sendable (String) -> URL? = ResourceLocator.sound) {
        self.init(volume: volume, time: { ProcessInfo.processInfo.systemUptime }, locate: locate)
    }

    init(volume: Double, time: @escaping @Sendable () -> TimeInterval,
         locate: @escaping @Sendable (String) -> URL?) {
        self.time = time
        mixer = SoundMixer(volume: Float(volume), time: time, locate: locate)
    }

    public func play(_ cue: SoundCue, pet: String) {
        let asked = time()
        guard let clip = selector.select(cue, pet: pet, now: asked) else { return }
        enqueue { await $0.play(clip, asked: asked) }
    }

    /// Silences everything, for pausing, hiding or turning sound off.
    public func stop() {
        selector.reset()
        enqueue { await $0.stop() }
    }

    // Actor jobs alone can run out of order. Chain submissions so stop always
    // follows earlier plays, without blocking a display frame or using GCD
    // callbacks to enter the actor (which can trap on macOS 14).
    private func enqueue(_ command: @escaping @Sendable (SoundMixer) async -> Void) {
        let previous = tail
        // Do not queue each continuation behind slow artwork on the main actor.
        tail = Task.detached(priority: .userInitiated) { [mixer] in
            await previous?.value
            await command(mixer)
        }
    }

    func status() async -> SoundMixer.Status {
        await tail?.value
        return await mixer.status
    }
}

/// Owns the audio engine on its own serial queue, in the order of the calls.
actor SoundMixer {
    struct Status: Sendable {
        var running = false, played = 0, failed = 0, cachedClips = 0
    }

    /// Opening an output device takes a moment, so it stays open between close clips.
    private static let linger = 1.5
    /// A clip that waited longer than this for a slow device is dropped, not replayed late.
    private static let patience = 1.0

    private let queue = DispatchSerialQueue(label: "moss.sound", qos: .userInitiated)
    nonisolated var unownedExecutor: UnownedSerialExecutor { queue.asUnownedSerialExecutor() }

    private let volume: Float
    private let time: @Sendable () -> TimeInterval
    private let locate: @Sendable (String) -> URL?
    private var buffers: [String: AVAudioPCMBuffer] = [:]
    private(set) var rig: SoundRig?
    private var quietAt = 0.0
    private var timer: Task<Void, Never>?
    private var played = 0, failed = 0

    init(volume: Float, time: @escaping @Sendable () -> TimeInterval,
         locate: @escaping @Sendable (String) -> URL?) {
        self.volume = volume
        self.time = time
        self.locate = locate
    }

    func stop() {
        timer?.cancel()
        timer = nil
        quietAt = 0
        rig = nil
        buffers.removeAll()
    }

    var status: Status {
        Status(running: rig?.engine.isRunning ?? false, played: played, failed: failed, cachedClips: buffers.count)
    }

    func play(_ clip: SoundClip, asked: TimeInterval) {
        guard time() - asked < Self.patience,
              let buffer = buffer(clip.file), let rig = openRig() else {
            failed += 1
            return
        }
        let now = time()
        guard now - asked < Self.patience, rig.play(buffer, clip) else {
            failed += 1
            if timer == nil { stop() }
            return
        }
        played += 1
        // Cache only for the lifetime of the active rig. A missing output
        // device must not leave decoded clips behind with no idle timer.
        buffers[clip.file] = buffer
        let length = Double(buffer.frameLength) / buffer.format.sampleRate / clip.rate
        quietAt = max(quietAt, now + length + Self.linger)
        watch()
    }

    private func buffer(_ name: String) -> AVAudioPCMBuffer? {
        if let known = buffers[name] { return known }
        guard let url = locate(name) else { return nil }
        return Self.decode(url)
    }

    /// Only short, mono effects ship with Moss. Bound both the PCM allocation
    /// and the idle deadline, and convert the 64-bit frame count exactly.
    static func decode(_ url: URL) -> AVAudioPCMBuffer? {
        guard let file = try? AVAudioFile(forReading: url),
              let frames = AVAudioFrameCount(exactly: file.length), frames > 0 else { return nil }
        let format = file.processingFormat
        guard format.channelCount == 1, (1.0...192_000).contains(format.sampleRate),
              Double(frames) <= 10 * format.sampleRate,
              let buffer = AVAudioPCMBuffer(pcmFormat: format, frameCapacity: frames),
              (try? file.read(into: buffer)) != nil, buffer.frameLength > 0
        else { return nil }
        return buffer
    }

    private func openRig() -> SoundRig? {
        if let rig, rig.engine.isRunning { return rig }
        // A new engine picks up whatever the output device is now.
        stop()
        rig = SoundRig(volume: volume) { [weak self] in
            Task { [weak self] in await self?.outputChanged() }
        }
        return rig
    }

    /// The engine stops itself when the output device changes. It may not be
    /// released inside the notification, which is why this runs on our queue.
    private func outputChanged() {
        if let rig, !rig.engine.isRunning { stop() }
    }

    /// Checks once, when the last clip should be over. No repeating timer.
    private func watch() {
        guard timer == nil else { return }
        let wait = max(0, quietAt - time())
        timer = Task { [weak self] in
            do { try await Task.sleep(for: .seconds(wait)) } catch { return }
            await self?.settle()
        }
    }

    private func settle() {
        guard !Task.isCancelled else { return }
        timer = nil
        guard rig != nil else { return }
        if time() < quietAt { watch() } else { stop() }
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
