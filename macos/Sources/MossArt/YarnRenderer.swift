import CoreGraphics
import Foundation
import IOSurface
import MossCore

/// One drawn piece of the yarn, ready for `CALayer.contents`.
public struct YarnLayer {
    /// BGRA, premultiplied, sRGB, top row first. It stays untouched until the
    /// renderer has moved on to newer frames and the window server let go of it.
    public let surface: IOSurface
    /// Where it goes, in the coordinates of the yarn's own position (points, y down). The edges sit on
    /// whole pixels, and the size only changes with the ball's size or the scale.
    public let frame: CGRect
}

/// Paints the ball and its loose thread as getmoss art/yarn.js does. The thread
/// carries the ground shadow, so it belongs in a panel below the ball.
@MainActor
public final class YarnRenderer {
    private struct Key: Equatable {
        var position: CGPoint, radius: Double, rotation: Double, scale: Double, end: CGPoint
    }

    private let wool: CGImage
    private let light: CGGradient
    private let shade: CGGradient
    private let balls = SurfacePool(), threads = SurfacePool()
    private var ballCache: (key: Key, layer: YarnLayer)?
    private var threadCache: (key: Key, layer: YarnLayer)?

    public init?() {
        guard let wool = Self.wind(),
              let light = gradient([
                  (0, 0xfff1d5a1), (0.43, 0xffac8b12), (0.8, 0xae124732), (0.94, 0x65053191), (1, 0xffadb050),
              ]),
              let shade = gradient([(0, 0x37152966), (1, 0x37152900)])
        else { return nil }
        self.wool = wool
        self.light = light
        self.shade = shade
    }

    /// Just the ball. Nil while it has no size.
    public func ball(_ yarn: YarnState, scale: Double) -> YarnLayer? {
        guard yarn.radius > 0, scale > 0 else { return nil }
        let key = Key(
            position: yarn.position, radius: yarn.radius, rotation: yarn.roll, scale: scale, end: .zero)
        if let ballCache, ballCache.key == key { return ballCache.layer }
        let area = CGRect(x: -1.01, y: -1.01, width: 2.02, height: 2.02)
        guard let layer = balls.draw(yarn, area: area, scale: scale, paint: { paintBall($0, yarn.roll) })
        else { return nil }
        ballCache = (key, layer)
        return layer
    }

    /// The loose thread and the shadow under the ball.
    public func thread(_ yarn: YarnState, scale: Double) -> YarnLayer? {
        guard yarn.radius > 0, scale > 0, let end = yarn.thread.last else { return nil }
        let key = Key(position: yarn.position, radius: yarn.radius, rotation: 0, scale: scale, end: end)
        if let threadCache, threadCache.key == key { return threadCache.layer }
        // Twelve taut segments reach 3.36 radii from the bottom half of the ball.
        let area = CGRect(x: -3.5, y: -3, width: 7, height: 7)
        guard let layer = threads.draw(yarn, area: area, scale: scale, paint: { paintThread($0, yarn) })
        else { return nil }
        threadCache = (key, layer)
        return layer
    }

    /// Frees the buffers, for when the yarn is put away.
    public func purge() {
        ballCache = nil
        threadCache = nil
        balls.purge()
        threads.purge()
    }

    // Both painters work in units of one radius around the ball's centre.

    private func paintThread(_ c: CGContext, _ yarn: YarnState) {
        c.saveGState()
        c.translateBy(x: 0, y: 0.92)
        c.scaleBy(x: 1.23, y: 0.3)
        c.drawRadialGradient(shade, startCenter: .zero, startRadius: 0, endCenter: .zero, endRadius: 1, options: [])
        c.restoreGState()

        let r = yarn.radius, x = yarn.position.x, y = yarn.position.y
        func local(_ p: CGPoint) -> CGPoint { CGPoint(x: (p.x - x) / r, y: (p.y - y) / r) }
        let path = CGMutablePath()
        var last = CGPoint(x: 0, y: 0.5)
        path.move(to: last)
        for point in yarn.thread.dropFirst() {
            let next = local(point)
            path.addQuadCurve(to: CGPoint(x: (last.x + next.x) / 2, y: (last.y + next.y) / 2), control: last)
            last = next
        }
        path.addLine(to: last)
        c.setLineCap(.round)
        for (width, color) in [(0.15, 0xb23c60ff), (0.09, 0xff8592ff)] as [(Double, UInt32)] {
            c.addPath(path)
            c.setLineWidth(width)
            c.setStrokeColor(rgba(color))
            c.strokePath()
        }
    }

    private func paintBall(_ c: CGContext, _ rotation: Double) {
        let circle = CGRect(x: -0.98, y: -0.98, width: 1.96, height: 1.96)
        c.saveGState()
        c.addEllipse(in: circle)
        c.clip()
        c.saveGState()
        c.rotate(by: rotation)
        c.scaleBy(x: 1, y: -1)
        c.interpolationQuality = .medium
        c.draw(wool, in: CGRect(x: -1, y: -1, width: 2, height: 2))
        c.restoreGState()
        // The wool turns under a stationary pool of light.
        c.drawRadialGradient(
            light, startCenter: CGPoint(x: -0.42, y: -0.54), startRadius: 0.02,
            endCenter: CGPoint(x: -0.1, y: -0.11), endRadius: 1.15,
            options: [.drawsBeforeStartLocation, .drawsAfterEndLocation])
        c.restoreGState()
        c.setStrokeColor(rgba(0xa62b4cc9))
        c.setLineWidth(0.043)
        c.strokeEllipse(in: circle)
    }

    /// Paints the windings once.
    private static func wind() -> CGImage? {
        guard let c = CGContext(
            data: nil, width: 256, height: 256, bitsPerComponent: 8, bytesPerRow: 0, space: sRGB, bitmapInfo: bgra)
        else { return nil }
        c.translateBy(x: 0, y: 256)
        c.scaleBy(x: 2.56, y: -2.56)
        c.setFillColor(rgba(0xb83f61ff))
        c.fill(CGRect(x: 0, y: 0, width: 100, height: 100))

        func strand(_ points: [Double]) {
            func curve(_ shift: Double, _ width: Double, _ color: UInt32) {
                let p = stride(from: 0, to: 8, by: 2).map { CGPoint(x: points[$0] - shift, y: points[$0 + 1] - shift) }
                c.move(to: p[0])
                c.addCurve(to: p[3], control1: p[1], control2: p[2])
                c.setLineWidth(width)
                c.setStrokeColor(rgba(color))
                c.strokePath()
            }
            curve(0, 13, 0x82244477)
            curve(0, 9, 0xff7586ff)
            curve(1.6, 2.7, 0xffb19dff)
            c.setLineDash(phase: 0, lengths: [2, 5])
            curve(1.6, 1.3, 0xffe0bdff)
            c.setLineDash(phase: 0, lengths: [])
        }
        for y in stride(from: 4.0, through: 120, by: 10) { strand([-8, y + 6, 18, y - 24, 69, y - 21, 108, y + 9]) }
        for x in stride(from: 0.0, through: 50, by: 10) { strand([44 + x, -8, 29 + x, 23, 42 + x, 43, -12 + x, 85]) }
        for y in stride(from: 0.0, through: 36, by: 12) { strand([-8, 23 + y, 36, 26 + y, 35, 80 + y, 105, 74 + y]) }
        return c.makeImage()
    }
}

/// A few surfaces of one size, drawn in turn so a frame on screen is never touched.
@MainActor
private final class SurfacePool {
    private struct Buffer {
        let surface: IOSurface, context: CGContext
    }

    private var buffers: [Buffer] = []
    private var width = 0, height = 0, latest = 0

    /// `area` is what to show around the ball, in radii.
    func draw(_ yarn: YarnState, area: CGRect, scale: Double, paint: (CGContext) -> Void) -> YarnLayer? {
        let unit = yarn.radius * scale
        // One spare pixel each way for the fraction left by snapping the origin.
        let width = Int((area.width * unit).rounded(.up)) + 1, height = Int((area.height * unit).rounded(.up)) + 1
        let left = ((yarn.position.x + area.minX * yarn.radius) * scale).rounded(.down)
        let top = ((yarn.position.y + area.minY * yarn.radius) * scale).rounded(.down)
        guard let buffer = next(width, height), buffer.surface.lock(options: [], seed: nil) == 0 else { return nil }
        defer { buffer.surface.unlock(options: [], seed: nil) }
        let c = buffer.context
        c.clear(CGRect(x: 0, y: 0, width: width, height: height))
        c.saveGState()
        c.translateBy(x: yarn.position.x * scale - left, y: Double(height) - (yarn.position.y * scale - top))
        c.scaleBy(x: unit, y: -unit)
        paint(c)
        c.restoreGState()
        return YarnLayer(
            surface: buffer.surface,
            frame: CGRect(
                x: left / scale, y: top / scale, width: Double(width) / scale, height: Double(height) / scale))
    }

    func purge() {
        buffers = []
        width = 0
        height = 0
        latest = 0
    }

    private func next(_ width: Int, _ height: Int) -> Buffer? {
        if width != self.width || height != self.height {
            purge()
            self.width = width
            self.height = height
        }
        let order = (1...max(1, buffers.count)).map { (latest + $0) % max(1, buffers.count) }
        if buffers.count > 1, let free = order.dropLast().first(where: { !buffers[$0].surface.isInUse }) {
            latest = free
        } else if buffers.count < 4 {
            guard let buffer = make(width, height) else { return nil }
            buffers.append(buffer)
            latest = buffers.count - 1
        } else {
            latest = order[0]
        }
        return buffers[latest]
    }

    private func make(_ width: Int, _ height: Int) -> Buffer? {
        guard let surface = IOSurface(properties: [
            .width: width, .height: height, .bytesPerElement: 4, .pixelFormat: 0x4247_5241 as UInt32, // BGRA
        ]) else { return nil }
        if let profile = sRGB.copyPropertyList() {
            IOSurfaceSetValue(surface as IOSurfaceRef, kIOSurfaceColorSpace, profile)
        }
        guard let context = CGContext(
            data: surface.baseAddress, width: width, height: height, bitsPerComponent: 8,
            bytesPerRow: surface.bytesPerRow, space: sRGB, bitmapInfo: bgra)
        else { return nil }
        return Buffer(surface: surface, context: context)
    }
}

private let sRGB = CGColorSpace(name: CGColorSpace.sRGB) ?? CGColorSpaceCreateDeviceRGB()
private let bgra = CGImageAlphaInfo.premultipliedFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue

private func rgba(_ hex: UInt32) -> CGColor {
    CGColor(
        srgbRed: Double(hex >> 24) / 255, green: Double(hex >> 16 & 255) / 255, blue: Double(hex >> 8 & 255) / 255,
        alpha: Double(hex & 255) / 255)
}

private func gradient(_ stops: [(Double, UInt32)]) -> CGGradient? {
    CGGradient(colorsSpace: sRGB, colors: stops.map { rgba($0.1) } as CFArray, locations: stops.map { CGFloat($0.0) })
}
