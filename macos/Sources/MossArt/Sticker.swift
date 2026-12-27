import CoreGraphics
import MossCore

/// Memory for one size of drawing, and the finishing from getmoss art/paint.js:
/// a paper edge around the whole silhouette and soft shadows on the ground.
/// The pixels are combined directly, which replaces ten full-size image
/// draws per frame.
@MainActor
final class Sticker {
    let pixels: Int
    let scale: Double
    let context: CGContext
    private let ink: UnsafeMutablePointer<UInt32>
    // Coverage of the drawing, with a margin so every sample is in bounds.
    private let cover: UnsafeMutablePointer<UInt8>
    private let margin: Int, stride: Int
    private let paper: UnsafeMutablePointer<UInt8>
    private let shade: UnsafeMutablePointer<Float>
    private let border: Double

    private struct Shadow { var x, y, rx, ry, opacity: Double }
    private var shadows: [Shadow] = []

    init?(pixels: Int) {
        guard pixels > 0 else { return nil }
        self.pixels = pixels
        scale = Double(pixels) / Artboard.units
        border = scale * 1.05
        margin = Int(border) + 2
        // Whole vectors may read and write a little past the end of a row.
        stride = pixels + 2 * margin + 16
        ink = .allocate(capacity: pixels * pixels)
        cover = .allocate(capacity: stride * (pixels + 2 * margin))
        paper = .allocate(capacity: pixels + 16)
        shade = .allocate(capacity: pixels)
        ink.initialize(repeating: 0, count: pixels * pixels)
        cover.initialize(repeating: 0, count: stride * (pixels + 2 * margin))
        paper.initialize(repeating: 0, count: pixels + 16)
        shade.initialize(repeating: 0, count: pixels)
        guard let context = CGContext(
            data: ink, width: pixels, height: pixels, bitsPerComponent: 8, bytesPerRow: pixels * 4,
            space: artColorSpace, bitmapInfo: artBitmapInfo)
        else {
            ink.deallocate()
            cover.deallocate()
            paper.deallocate()
            shade.deallocate()
            return nil
        }
        self.context = context
    }

    isolated deinit {
        ink.deallocate()
        cover.deallocate()
        paper.deallocate()
        shade.deallocate()
    }

    func clear() { ink.update(repeating: 0, count: pixels * pixels) }

    /// Combine the drawing with its edge and shadows. `rise` is the height
    /// above the ground in drawing units. Every one of the `rows` is replaced.
    func finish(
        into out: UnsafeMutablePointer<UInt32>, rowLength: Int, rows: Int,
        pose: PetPose, feet: [PathPainter.Foot], rise: Double
    ) {
        context.flush()
        castShadows(pose, feet, rise)
        let reach = margin - 1
        var edge = (left: 0, right: 0, top: 0, bottom: 0)
        if let body = measure() {
            edge = (max(0, body.left - reach), min(pixels, body.right + reach),
                    max(0, body.top - reach), min(rows, pixels, body.bottom + reach))
        }
        for y in 0..<rows {
            let row = out + y * rowLength
            row.update(repeating: 0, count: rowLength)
            let shaded = shadeRow(y)
            let papered = y >= edge.top && y < edge.bottom ? edge.left..<edge.right : 0..<0
            if papered.isEmpty && shaded.isEmpty { continue }
            if !papered.isEmpty { cutPaper(y, papered) }
            let left = papered.isEmpty ? shaded.lowerBound :
                shaded.isEmpty ? papered.lowerBound : min(papered.lowerBound, shaded.lowerBound)
            let source = y < pixels ? UnsafePointer(ink + y * pixels) : nil
            for x in left..<max(papered.upperBound, shaded.upperBound) {
                let pixel = source?[x] ?? 0
                if pixel >= 0xff00_0000 {
                    row[x] = pixel
                    continue
                }
                let white = papered.contains(x) ? UInt32(paper[x]) : 0, dark = shade[x]
                if white == 0 && dark == 0 {
                    row[x] = pixel
                    continue
                }
                // Behind the ink, in premultiplied space. #fffcf6 over #151522.
                let free = 255 - pixel >> 24
                let light = Self.scaled(free, white)
                let shadow = UInt32(Float(free - light) * dark + 0.5)
                let red = light + Self.scaled(shadow, 21)
                let green = Self.scaled(light, 252) + Self.scaled(shadow, 21)
                let blue = Self.scaled(light, 246) + Self.scaled(shadow, 34)
                row[x] = pixel + ((light + shadow) << 24 | red << 16 | green << 8 | blue)
            }
            if !shaded.isEmpty { (shade + shaded.lowerBound).update(repeating: 0, count: shaded.count) }
        }
    }

    /// a × b / 255, rounded.
    @inline(__always)
    private static func scaled(_ a: UInt32, _ b: UInt32) -> UInt32 {
        let t = a * b + 128
        return (t + (t >> 8)) >> 8
    }

    // MARK: Paper edge

    /// Copy the coverage and find the pixels in use.
    private func measure() -> (left: Int, right: Int, top: Int, bottom: Int)? {
        var left = pixels, right = 0, top = pixels, bottom = 0
        for y in 0..<pixels {
            let source = ink + y * pixels, target = cover + (y + margin) * stride + margin
            var any: UInt32 = 0
            for x in 0..<pixels {
                any |= source[x]
                target[x] = UInt8(truncatingIfNeeded: source[x] >> 24)
            }
            if any >> 24 == 0 { continue }
            top = min(top, y)
            bottom = y + 1
            var x = 0
            while x < left && target[x] == 0 { x += 1 }
            left = x
            x = pixels
            while x > right && target[x - 1] == 0 { x -= 1 }
            right = x
        }
        return bottom == 0 ? nil : (left, right, top, bottom)
    }

    /// The union of eight copies of the silhouette, moved outwards by the
    /// width of the edge. Each copy is sampled between pixels, because the
    /// width is rarely a whole number.
    private func cutPaper(_ y: Int, _ range: Range<Int>) {
        typealias Wide = SIMD16<UInt16>
        let (b, fb) = Self.split(border), (d, fd) = Self.split(border * 0.5.squareRoot())
        let near = Wide(repeating: 256 - fb), far = Wide(repeating: fb)
        // Four weights for each diagonal, adding up to exactly 256.
        let ff = UInt16((UInt32(fd) * UInt32(fd) + 128) >> 8), nf = fd - ff, nn = 256 - ff - 2 * nf
        let inner = Wide(repeating: nn), mixed = Wide(repeating: nf), outer = Wide(repeating: ff)
        let half = Wide(repeating: 128), full = Wide(repeating: 255)
        let origin = UnsafeRawPointer(cover + (y + margin) * stride + margin)
        let (up, up1, down, down1) = (-b * stride, -(b + 1) * stride, b * stride, (b + 1) * stride)
        let (upD, upD1, downD, downD1) = (-d * stride, -(d + 1) * stride, d * stride, (d + 1) * stride)

        @inline(__always) func load(_ offset: Int) -> Wide {
            Wide(truncatingIfNeeded: origin.loadUnaligned(fromByteOffset: offset, as: SIMD16<UInt8>.self))
        }
        @inline(__always) func straight(_ a: Int, _ b: Int) -> Wide {
            (load(a) &* near &+ load(b) &* far &+ half) &>> 8
        }
        @inline(__always) func slanted(_ row: Int, _ row1: Int, _ x: Int, _ x1: Int) -> Wide {
            (load(row + x) &* inner &+ (load(row + x1) &+ load(row1 + x)) &* mixed
                &+ load(row1 + x1) &* outer &+ half) &>> 8
        }
        @inline(__always) func cut(_ rest: Wide, _ a: Wide) -> Wide {
            let t = rest &* (full &- a) &+ half
            return (t &+ (t &>> 8)) &>> 8
        }

        var x = range.lowerBound
        while x < range.upperBound {
            var rest = full &- straight(x - b, x - b - 1)
            rest = cut(rest, straight(x + b, x + b + 1))
            rest = cut(rest, straight(up + x, up1 + x))
            rest = cut(rest, straight(down + x, down1 + x))
            rest = cut(rest, slanted(upD, upD1, x - d, x - d - 1))
            rest = cut(rest, slanted(upD, upD1, x + d, x + d + 1))
            rest = cut(rest, slanted(downD, downD1, x - d, x - d - 1))
            rest = cut(rest, slanted(downD, downD1, x + d, x + d + 1))
            UnsafeMutableRawPointer(paper + x).storeBytes(
                of: SIMD16<UInt8>(truncatingIfNeeded: full &- rest), as: SIMD16<UInt8>.self)
            x += 16
        }
    }

    private static func split(_ length: Double) -> (Int, UInt16) {
        let whole = Int(length)
        return (whole, UInt16((length - Double(whole)) * 256))
    }

    // MARK: Shadows

    private func castShadows(_ pose: PetPose, _ feet: [PathPainter.Foot], _ rise: Double) {
        shadows.removeAll(keepingCapacity: true)
        let ground = Artboard.units * 0.8, air = pose.jump
        shadows.append(Shadow(
            x: Artboard.units / 2, y: ground + 1 + rise, rx: 17 - 4 * air, ry: 4 - air, opacity: 0.33 - 0.18 * air))
        if pose.spin == 0 && pose.dizzy == 0 && rise == 0 {
            for foot in feet {
                shadows.append(Shadow(x: foot.x, y: foot.y, rx: 4.4, ry: 1.3, opacity: 0.24 * foot.weight))
            }
        }
    }

    /// Fills `shade` for one row. Each shadow fades evenly to its rim.
    private func shadeRow(_ y: Int) -> Range<Int> {
        var low = pixels, high = 0
        for shadow in shadows {
            let dy = (Double(y) + 0.5 - shadow.y * scale) / (shadow.ry * scale)
            if abs(dy) >= 1 { continue }
            let half = shadow.rx * scale * (1 - dy * dy).squareRoot(), middle = shadow.x * scale
            let left = max(0, Int(middle - half)), right = min(pixels, Int(middle + half) + 1)
            if left >= right { continue }
            low = min(low, left)
            high = max(high, right)
            let step = Float(1 / (shadow.rx * scale)), opacity = Float(shadow.opacity)
            let start = Float((0.5 - middle) / (shadow.rx * scale)), dy2 = Float(dy * dy)
            for x in left..<right {
                let dx = start + Float(x) * step
                shade[x] += (1 - shade[x]) * opacity * max(0, 1 - (dx * dx + dy2).squareRoot())
            }
        }
        return low < high ? low..<high : 0..<0
    }
}
