import CoreGraphics
import MossCore

let artColorSpace = CGColorSpace(name: CGColorSpace.sRGB)!
let artBitmapInfo = CGImageAlphaInfo.premultipliedFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue

/// Paints the flat command lists from commands.js, one operation at a time:
///
///     0 end                1 new path           2 move x y        3 line x y
///     4 curve 3×(x y)      5 close              6 fill argb       7 stroke argb width
///     8 anchor kind x y v  9 clip to the path  10 undo one clip
///    11 gradient x0 y0 x1 y1 count count×(offset argb)
///
/// Coordinates are drawing units on the artboard with y pointing down.
/// Paths use the nonzero winding rule and round pens.
@MainActor
final class PathPainter {
    struct Foot { var x, y, weight: Double }

    private(set) var anchors = PaintAnchors()
    private(set) var feet: [Foot] = []

    private struct Gradient {
        var stops: [Double]
        var gradient: CGGradient
    }

    // Colours repeat from frame to frame. Fading ones would pile up, so
    // each cache starts again when it is full.
    private var colors: [UInt32: CGColor] = [:]
    private var gradients: [Gradient] = []
    /// The path so far ends in a move.
    private var moved = false

    func paint(_ data: UnsafeBufferPointer<Double>, in context: CGContext, height: Double, scale: Double) throws {
        anchors = PaintAnchors()
        feet.removeAll(keepingCapacity: true)
        var clips = 0
        context.saveGState()
        defer {
            for _ in 0...clips { context.restoreGState() }
            context.beginPath()
        }
        context.translateBy(x: 0, y: height)
        context.scaleBy(x: scale, y: -scale)
        context.setLineCap(.round)
        context.setLineJoin(.round)
        context.beginPath()

        var i = 0
        // Core Graphics empties the path when it paints. Drawings often stroke
        // the outline they just filled, so remember where it starts.
        var start = 0, spent = false
        var contact = CGPoint.zero, contacts = 0.0

        while i < data.count {
            let at = i, next = try Self.end(data, at)
            i = next
            switch data[at] {
            case 0:
                if contacts > 0 {
                    anchors.contact = CGPoint(x: contact.x / contacts, y: contact.y / contacts)
                }
                return
            case 1:
                context.beginPath()
                start = at
                spent = false
            case 2, 3, 4, 5:
                if spent {
                    trace(data, start, at, context)
                    spent = false
                }
                segment(data, at, context)
            case 6:
                if spent { trace(data, start, at, context) }
                spent = true
                context.setFillColor(try color(data[at + 1]))
                // Fill and stroke in one go when that looks the same.
                if next < data.count, data[next] == 7, Self.opaque(data[at + 1]) {
                    let after = try Self.end(data, next)
                    if data[next + 2] > 0, Self.opaque(data[next + 1]) {
                        context.setStrokeColor(try color(data[next + 1]))
                        context.setLineWidth(data[next + 2])
                        context.drawPath(using: .fillStroke)
                        i = after
                        break
                    }
                }
                context.fillPath()
            case 7:
                guard data[at + 2] > 0 else { break }
                if spent { trace(data, start, at, context) }
                spent = true
                context.setStrokeColor(try color(data[at + 1]))
                context.setLineWidth(data[at + 2])
                context.strokePath()
            case 8:
                anchor(data, at, &contact, &contacts)
            case 9:
                if spent { trace(data, start, at, context) }
                spent = true
                context.saveGState()
                clips += 1
                context.clip()
            case 10:
                guard clips > 0 else { throw ArtError.damaged("unbalanced clip at \(at)") }
                context.restoreGState()
                clips -= 1
            default:
                if spent { trace(data, start, at, context) }
                spent = true
                try fillGradient(data, at, context)
            }
        }
        throw ArtError.damaged("no end")
    }

    /// Where the next command starts. Everything up to there is a usable number.
    @inline(__always)
    private static func end(_ data: UnsafeBufferPointer<Double>, _ at: Int) throws -> Int {
        var length: Int
        switch data[at] {
        case 0, 1, 5, 9, 10: return at + 1
        case 2, 3, 7: length = 3
        case 4: length = 7
        case 6: length = 2
        case 8: length = 5
        case 11:
            guard at + 5 < data.count, data[at + 5] >= 0, data[at + 5] <= 32 else {
                throw ArtError.damaged("gradient at \(at)")
            }
            length = 6 + 2 * Int(data[at + 5])
        default: throw ArtError.damaged("command \(data[at]) at \(at)")
        }
        length += at
        guard length <= data.count else { throw ArtError.damaged("cut off at \(at)") }
        for i in at..<length where !(abs(data[i]) < 0x1p40) { throw ArtError.damaged("number at \(i)") }
        return length
    }

    private func anchor(
        _ data: UnsafeBufferPointer<Double>, _ at: Int, _ contact: inout CGPoint, _ contacts: inout Double
    ) {
        // Measured from the centre of the artboard, except for the feet.
        let x = data[at + 2] - Artboard.units / 2, y = data[at + 3] - Artboard.units / 2
        let value = data[at + 4]
        switch data[at + 1] {
        case 1:
            anchors.head = CGPoint(x: x, y: y)
            anchors.headRadius = value
        case 2:
            contact.x += x
            contact.y += y
            contacts += 1
        case 3 where value > 0:
            feet.append(Foot(x: data[at + 2], y: data[at + 3], weight: min(1, value)))
        default: break
        }
    }

    @inline(__always)
    private func segment(_ data: UnsafeBufferPointer<Double>, _ i: Int, _ context: CGContext) {
        let code = data[i]
        if code == 5 {
            // Closing a lone point would leave a dot under a round pen.
            if !moved && !context.isPathEmpty { context.closePath() }
            return
        }
        moved = code == 2
        let point = CGPoint(x: data[i + 1], y: data[i + 2])
        if code == 2 {
            context.move(to: point)
        } else if code == 3 {
            if context.isPathEmpty { context.move(to: point) } else { context.addLine(to: point) }
        } else {
            if context.isPathEmpty { context.move(to: point) }
            context.addCurve(
                to: CGPoint(x: data[i + 5], y: data[i + 6]), control1: point,
                control2: CGPoint(x: data[i + 3], y: data[i + 4]))
        }
    }

    /// Lay an already checked path again.
    private func trace(_ data: UnsafeBufferPointer<Double>, _ from: Int, _ to: Int, _ context: CGContext) {
        var i = from
        while i < to {
            switch data[i] {
            case 2, 3:
                segment(data, i, context)
                i += 3
            case 4:
                segment(data, i, context)
                i += 7
            case 5:
                segment(data, i, context)
                i += 1
            case 7: i += 3
            case 6: i += 2
            case 8: i += 5
            case 11: i += 6 + 2 * Int(data[i + 5])
            default: i += 1
            }
        }
    }

    private static func argb(_ value: Double) -> UInt32 { UInt32(truncatingIfNeeded: Int64(value)) }
    private static func opaque(_ value: Double) -> Bool { argb(value) >> 24 == 255 }

    private func color(_ value: Double) throws -> CGColor {
        let argb = Self.argb(value)
        if let known = colors[argb] { return known }
        if colors.count >= 1024 { colors.removeAll(keepingCapacity: true) }
        let components = [16, 8, 0, 24].map { CGFloat(argb >> UInt32($0) & 255) / 255 }
        guard let made = CGColor(colorSpace: artColorSpace, components: components) else {
            throw ArtError.damaged("colour \(value)")
        }
        colors[argb] = made
        return made
    }

    private func fillGradient(_ data: UnsafeBufferPointer<Double>, _ at: Int, _ context: CGContext) throws {
        let from = CGPoint(x: data[at + 1], y: data[at + 2]), to = CGPoint(x: data[at + 3], y: data[at + 4])
        let stops = data[(at + 6)..<(at + 6 + 2 * Int(data[at + 5]))]
        if from == to || stops.isEmpty { return context.beginPath() }
        let gradient: CGGradient
        if let known = gradients.first(where: { $0.stops.elementsEqual(stops) }) {
            gradient = known.gradient
        } else {
            let list = Array(stops)
            let shades = try stride(from: 1, to: list.count, by: 2).map { try color(list[$0]) }
            let offsets = stride(from: 0, to: list.count, by: 2).map { CGFloat(list[$0]) }
            guard let made = CGGradient(colorsSpace: artColorSpace, colors: shades as CFArray, locations: offsets)
            else { throw ArtError.damaged("gradient at \(at)") }
            if gradients.count >= 64 { gradients.removeAll(keepingCapacity: true) }
            gradients.append(Gradient(stops: list, gradient: made))
            gradient = made
        }
        context.saveGState()
        context.clip()
        context.drawLinearGradient(
            gradient, start: from, end: to, options: [.drawsBeforeStartLocation, .drawsAfterEndLocation])
        context.restoreGState()
    }
}
