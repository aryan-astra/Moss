import CoreGraphics
import Foundation
import ImageIO
import IOSurface
import MossCore
import Testing
import UniformTypeIdentifiers
@testable import MossArt

@MainActor
struct YarnRendererTests {
    private func state(_ yarn: YarnBall) -> YarnState {
        YarnState(position: yarn.position, radius: yarn.radius, roll: yarn.rotation, thread: yarn.thread,
                  active: yarn.active, interactive: true)
    }

    private func ball(size: Double = 80) -> YarnBall {
        var yarn = YarnBall()
        yarn.resize(width: 600, height: 400, size: size)
        return yarn
    }

    /// The pixel at a point of the yarn's coordinates: blue, green, red, alpha.
    private func pixel(_ layer: YarnLayer, _ x: Double, _ y: Double, scale: Double) -> [Int] {
        let column = Int((x - layer.frame.minX) * scale), row = Int((y - layer.frame.minY) * scale)
        layer.surface.lock(options: .readOnly, seed: nil)
        defer { layer.surface.unlock(options: .readOnly, seed: nil) }
        let bytes = layer.surface.baseAddress.advanced(by: row * layer.surface.bytesPerRow + column * 4)
        return (0..<4).map { Int(bytes.load(fromByteOffset: $0, as: UInt8.self)) }
    }

    @Test func drawsTheBallAndThreadWhereTheyAre() throws {
        let renderer = try #require(YarnRenderer()), yarn = state(ball())
        for scale in [1.0, 2.0, 3.0] {
            let ball = try #require(renderer.ball(yarn, scale: scale))
            let thread = try #require(renderer.thread(yarn, scale: scale))
            for layer in [ball, thread] {
                #expect(layer.surface.width == Int((layer.frame.width * scale).rounded()))
                #expect(layer.surface.height == Int((layer.frame.height * scale).rounded()))
                #expect((layer.frame.minX * scale).truncatingRemainder(dividingBy: 1) == 0)
            }
            let (x, y, r) = (yarn.position.x, yarn.position.y, yarn.radius)
            let centre = pixel(ball, x, y, scale: scale)
            #expect(centre[3] == 255 && centre[2] > centre[1] && centre[2] > centre[0])
            // Lit from the upper left.
            let lit = pixel(ball, x - r * 0.42, y - r * 0.54, scale: scale)
            let dark = pixel(ball, x + r * 0.62, y + r * 0.62, scale: scale)
            #expect(lit[0..<3].reduce(0, +) > dark[0..<3].reduce(0, +))
            #expect(pixel(ball, x + r * 0.95, y + r * 0.95, scale: scale)[3] == 0)
            // The curve passes through the middle of each segment.
            let p = yarn.thread[8], q = yarn.thread[9]
            #expect(pixel(thread, (p.x + q.x) / 2, (p.y + q.y) / 2, scale: scale)[3] > 150)
            #expect(pixel(thread, x - r * 2, y - r * 2, scale: scale)[3] == 0)
        }
    }

    @Test func reusesBuffersAndSkipsUnchangedFrames() throws {
        let renderer = try #require(YarnRenderer())
        var yarn = ball()
        let first = try #require(renderer.ball(state(yarn), scale: 2))
        #expect(renderer.ball(state(yarn), scale: 2)?.surface === first.surface)
        yarn.toss()
        var seen = Set<ObjectIdentifier>(), surfaces: [IOSurface] = [], last = first.surface
        for _ in 0..<100 {
            yarn.step(dt: 1 / 60, petX: 0, petY: 0)
            let layer = try #require(renderer.ball(state(yarn), scale: 2))
            _ = renderer.thread(state(yarn), scale: 2)
            #expect(layer.surface !== last)
            #expect(layer.frame.size == first.frame.size)
            last = layer.surface
            if seen.insert(ObjectIdentifier(last)).inserted { surfaces.append(last) }
        }
        #expect(surfaces.count <= 4)
        renderer.purge()
        #expect(renderer.ball(state(yarn), scale: 2) != nil)
    }

    @Test func changesInTheMiddleOfTheThreadInvalidateOnlyTheThread() throws {
        let renderer = try #require(YarnRenderer())
        var yarn = state(ball())
        let first = try #require(renderer.thread(yarn, scale: 2))
        let wool = try #require(renderer.ball(yarn, scale: 2))
        yarn.thread[6].y -= yarn.radius
        let changed = try #require(renderer.thread(yarn, scale: 2))
        #expect(changed.surface !== first.surface)
        #expect(renderer.thread(yarn, scale: 2)?.surface === changed.surface)
        #expect(renderer.ball(yarn, scale: 2)?.surface === wool.surface)
    }

    @Test func aBusyPoolRetriesTheSkippedFrame() throws {
        let renderer = try #require(YarnRenderer())
        var yarn = state(ball()), busy: [IOSurface] = []
        defer { for surface in busy { IOSurfaceDecrementUseCount(surface as IOSurfaceRef) } }
        for _ in 0..<4 {
            let layer = try #require(renderer.ball(yarn, scale: 2))
            #expect(!busy.contains { $0 === layer.surface })
            IOSurfaceIncrementUseCount(layer.surface as IOSurfaceRef)
            busy.append(layer.surface)
            yarn.roll += 0.1
        }
        #expect(renderer.ball(yarn, scale: 2)?.surface === busy[3])
        let free = busy.removeFirst()
        IOSurfaceDecrementUseCount(free as IOSurfaceRef)
        #expect(renderer.ball(yarn, scale: 2)?.surface === free)
    }

    @Test func keepsTheThreadInsideItsPanel() throws {
        let renderer = try #require(YarnRenderer())
        var yarn = ball(size: 160)
        for turn in 0..<4 {
            yarn.toss()
            for _ in 0..<60 {
                yarn.step(dt: 1 / 60, petX: 0, petY: 0)
                let frame = try #require(renderer.thread(state(yarn), scale: 2)).frame
                let margin = yarn.radius * 0.075
                #expect(yarn.thread.allSatisfy { frame.insetBy(dx: margin, dy: margin).contains($0) }, "\(turn)")
            }
        }
    }

    @Test func drawsNothingWithoutASize() throws {
        let renderer = try #require(YarnRenderer())
        #expect(renderer.ball(state(YarnBall()), scale: 2) == nil)
        #expect(renderer.thread(state(YarnBall()), scale: 2) == nil)
    }

    /// Set MOSS_YARN_PNG to a file to look at the result.
    @Test(.enabled(if: ProcessInfo.processInfo.environment["MOSS_YARN_PNG"] != nil))
    func snapshot() throws {
        let path = try #require(ProcessInfo.processInfo.environment["MOSS_YARN_PNG"])
        let renderer = try #require(YarnRenderer())
        let scale = 6.0, cell = 150.0
        let context = try #require(CGContext(
            data: nil, width: Int(cell * scale) * 3, height: Int(cell * scale), bitsPerComponent: 8, bytesPerRow: 0,
            space: CGColorSpaceCreateDeviceRGB(), bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
        context.setFillColor(gray: 0.96, alpha: 1)
        context.fill(CGRect(x: 0, y: 0, width: context.width, height: context.height))
        var yarn = ball()
        for column in 0..<3 {
            if column == 1 { yarn.toss() }
            if column > 0 { for _ in 0..<15 { yarn.step(dt: 1 / 60, petX: 0, petY: 0) } }
            for layer in [renderer.thread(state(yarn), scale: scale), renderer.ball(state(yarn), scale: scale)] {
                let layer = try #require(layer)
                layer.surface.lock(options: .readOnly, seed: nil)
                defer { layer.surface.unlock(options: .readOnly, seed: nil) }
                let image = try #require(CGContext(
                    data: layer.surface.baseAddress, width: layer.surface.width, height: layer.surface.height,
                    bitsPerComponent: 8, bytesPerRow: layer.surface.bytesPerRow, space: CGColorSpaceCreateDeviceRGB(),
                    bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue
                )?.makeImage())
                let x = (Double(column) + 0.5) * cell + layer.frame.minX - yarn.position.x
                let y = cell / 2 - (layer.frame.maxY - yarn.position.y)
                context.draw(image, in: CGRect(
                    x: x * scale, y: y * scale, width: layer.frame.width * scale, height: layer.frame.height * scale))
            }
        }
        let file = try #require(CGImageDestinationCreateWithURL(
            URL(filePath: path) as CFURL, UTType.png.identifier as CFString, 1, nil))
        CGImageDestinationAddImage(file, try #require(context.makeImage()), nil)
        #expect(CGImageDestinationFinalize(file))
    }

    /// Set MOSS_BENCH to print timings. Only meaningful in a release build on a quiet machine.
    @Test(.enabled(if: ProcessInfo.processInfo.environment["MOSS_BENCH"] != nil))
    func timing() throws {
        let renderer = try #require(YarnRenderer())
        for size in [80.0, 160] {
            var yarn = ball(size: size), ballTime = Duration.zero, threadTime = Duration.zero
            let clock = ContinuousClock()
            for frame in 0..<1000 {
                if frame % 60 == 0 { yarn.toss() }
                yarn.step(dt: 1 / 60, petX: 0, petY: 0)
                ballTime += clock.measure { _ = renderer.ball(state(yarn), scale: 2) }
                threadTime += clock.measure { _ = renderer.thread(state(yarn), scale: 2) }
            }
            print("yarn at \(size): ball \(ballTime / 1000), thread \(threadTime / 1000) per frame")
        }
    }
}
