import AppKit
import IOSurface
import MossArt
import MossCore
import SwiftUI
import Testing
@testable import MossStudio

/// Set MOSS_STUDIO_PNG when running macos/scripts/build.sh --test to export a README preview.
@MainActor
struct StudioPreviewTests {
    @Test(.enabled(if: ProcessInfo.processInfo.environment["MOSS_STUDIO_PNG"]?.isEmpty == false))
    func exportStudio() async throws {
        let path = try #require(ProcessInfo.processInfo.environment["MOSS_STUDIO_PNG"])
        let suite = "moss-preview-\(UUID().uuidString)"
        let defaults = try #require(UserDefaults(suiteName: suite))
        defer { defaults.removePersistentDomain(forName: suite) }
        let store = SettingsStore(defaults: defaults)
        store.settings.sound = false
        store.settings.pet = "clover"
        store.settings.size = 150
        store.settings.yarn = true
        store.save()

        _ = NSApplication.shared
        let actions = StudioActions(
            play: { _ in }, follow: {}, home: {}, toss: {}, open: { _ in },
            launchAtLogin: { false }, setLaunchAtLogin: { _ in })
        let studio = StudioView(store: store, engine: try ArtEngine.load(), actions: actions)
        let host = NSHostingView(rootView: studio)
        host.sizingOptions = []
        let rect = NSRect(x: 0, y: 0, width: 960, height: 680)
        // Never order this window on screen. AppKit draws just our host and its descendants.
        let window = NSWindow(contentRect: rect, styleMask: .borderless, backing: .buffered, defer: false)
        window.isReleasedWhenClosed = false
        window.appearance = NSAppearance(named: .aqua)
        window.contentView = host
        defer {
            window.contentView = nil
            window.close()
        }
        host.frame = rect
        // Let the lazy grid scroll to Clover and its serial thumbnail tasks finish.
        for _ in 0..<20 {
            host.layoutSubtreeIfNeeded()
            host.displayIfNeeded()
            try await Task.sleep(for: .milliseconds(50))
        }
        host.layoutSubtreeIfNeeded()
        let stage = try #require(meadow(in: host))
        let bitmap = try #require(host.bitmapImageRepForCachingDisplay(in: host.bounds))
        host.cacheDisplay(in: host.bounds, to: bitmap)
        let controls = try #require(bitmap.cgImage)
        let space = try #require(CGColorSpace(name: CGColorSpace.sRGB))
        let canvas = try #require(CGContext(
            data: nil, width: 960, height: 680, bitsPerComponent: 8, bytesPerRow: 0, space: space,
            bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
        canvas.setFillColor(gray: 0.95, alpha: 1)
        canvas.fill(rect)
        canvas.draw(controls, in: rect)
        try drawMeadow(stage, in: canvas, space: space)

        let image = try #require(canvas.makeImage())
        let png = try #require(NSBitmapImageRep(cgImage: image).representation(using: .png, properties: [:]))
        try png.write(to: URL(filePath: path), options: .atomic)
    }

    private func meadow(in view: NSView) -> MeadowStage? {
        if let stage = view as? MeadowStage { return stage }
        for child in view.subviews {
            if let stage = meadow(in: child) { return stage }
        }
        return nil
    }

    // A hidden view receives no display-link ticks. Advance its own preview to a fixed
    // pose and composite the production renderers' surfaces in the stage's layer order.
    private func drawMeadow(_ stage: MeadowStage, in canvas: CGContext, space: CGColorSpace) throws {
        let area = stage.convert(stage.bounds, to: nil)
        try #require(area.width > 0 && area.height > 0)
        let backdrop = try #require(MeadowPainter.image(width: area.width, height: area.height, scale: 2, night: false))
        canvas.clip(to: area)
        canvas.draw(backdrop, in: area)
        stage.placeBounds()
        let preview = stage.preview
        preview.brain.suspended = false
        defer { preview.brain.suspended = true }
        preview.play(.wave, quietly: true)
        _ = preview.advance(to: 0)
        let frame = preview.advance(to: 0.5)
        try #require(frame.size > 0)
        let picture = try preview.renderer.render(frame, settings: preview.brain.settings, scale: 2)
        let pet = CGRect(origin: preview.brain.painted(picture.anchors), size: picture.size)
        let yarn = try #require(frame.yarn)
        let thread = try #require(preview.yarnRenderer?.thread(yarn, scale: 2))
        let ball = try #require(preview.yarnRenderer?.ball(yarn, scale: 2))
        for (surface, bounds) in [(thread.surface, thread.frame), (picture.surface, pet), (ball.surface, ball.frame)] {
            try #require(surface.lock(options: .readOnly, seed: nil) == 0)
            defer { surface.unlock(options: .readOnly, seed: nil) }
            let bytes = Data(bytes: surface.baseAddress, count: surface.bytesPerRow * surface.height)
            let provider = try #require(CGDataProvider(data: bytes as CFData))
            let image = try #require(CGImage(
                width: surface.width, height: surface.height, bitsPerComponent: 8, bitsPerPixel: 32,
                bytesPerRow: surface.bytesPerRow, space: space,
                bitmapInfo: [.byteOrder32Little, CGBitmapInfo(rawValue: CGImageAlphaInfo.premultipliedFirst.rawValue)],
                provider: provider, decode: nil, shouldInterpolate: true, intent: .defaultIntent))
            // The stage uses y-down points. Window coordinates and the bitmap both use y up.
            canvas.draw(image, in: stage.convert(bounds, to: nil))
        }
    }
}
