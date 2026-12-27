import CoreGraphics
import Foundation

/// Draws the studio's backdrop: a summer afternoon, or the same place at night.
/// The scene is drawn once per size and appearance, never per frame.
enum MeadowPainter {
    /// Where the grass begins, as a fraction of the height.
    static let horizon = 0.42

    static func image(width: Double, height: Double, scale: Double, night: Bool) -> CGImage? {
        let columns = Int((width * scale).rounded()), rows = Int((height * scale).rounded())
        guard columns > 0, rows > 0, columns <= 16_384, rows <= 16_384,
              let space = CGColorSpace(name: CGColorSpace.sRGB),
              let context = CGContext(
                data: nil, width: columns, height: rows, bitsPerComponent: 8, bytesPerRow: 0, space: space,
                bitmapInfo: CGImageAlphaInfo.noneSkipFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue)
        else { return nil }
        // Work in points with y down, like the rest of Moss.
        context.translateBy(x: 0, y: Double(rows))
        context.scaleBy(x: scale, y: -scale)
        var scene = Scene(context: context, width: width, height: height, colors: night ? .night : .day)
        scene.draw(night: night)
        return context.makeImage()
    }

    private struct Palette {
        let sky: [UInt32], far: UInt32, near: UInt32, trees: UInt32, treeLight: UInt32, trunk: UInt32
        let grass: [UInt32], tuft: UInt32, blade: UInt32, bladeLight: UInt32
        let cloud: UInt32, cloudAlpha: Double, petal: UInt32, buttercup: UInt32, centre: UInt32

        static let day = Palette(
            sky: [0x6dbdf2, 0xa9dcf8, 0xeaf7f3], far: 0x9cc9d6, near: 0x93c98a, trees: 0x5fa35c, treeLight: 0x83bf69,
            trunk: 0x8a6748, grass: [0xb3dc78, 0x93cb62, 0x6fb14f], tuft: 0x78b653, blade: 0x4c9443,
            bladeLight: 0x7dbd52, cloud: 0xffffff, cloudAlpha: 0.9, petal: 0xffffff, buttercup: 0xffd54a,
            centre: 0xf3b234)
        static let night = Palette(
            sky: [0x131a38, 0x26345d, 0x48608a], far: 0x34507a, near: 0x2b5659, trees: 0x1d4245, treeLight: 0x2a5853,
            trunk: 0x2c3340, grass: [0x3b7060, 0x2d5a4e, 0x1f443d], tuft: 0x27514a, blade: 0x16362f,
            bladeLight: 0x2f6150, cloud: 0x7c93c4, cloudAlpha: 0.26, petal: 0xc6d3ee, buttercup: 0xd0b869,
            centre: 0xa98d4c)
    }

    /// A small fixed-seed generator, so the same flowers grow every time.
    private struct Seeded: RandomNumberGenerator {
        var state: UInt64
        mutating func next() -> UInt64 {
            state &+= 0x9e37_79b9_7f4a_7c15
            var z = state
            z = (z ^ (z >> 30)) &* 0xbf58_476d_1ce4_e5b9
            z = (z ^ (z >> 27)) &* 0x94d0_49bb_1331_11eb
            return z ^ (z >> 31)
        }
    }

    private struct Scene {
        let context: CGContext
        let width: Double, height: Double
        let colors: Palette
        var random = Seeded(state: 27)

        private var ground: Double { height * MeadowPainter.horizon }

        mutating func draw(night: Bool) {
            gradient(colors.sky, from: 0, to: ground)
            if night { stars() }
            orb(night: night)
            cloud(x: width * 0.2, y: ground * 0.42, size: 25)
            cloud(x: width * 0.63, y: ground * 0.24, size: 18)
            hills(colors.far, base: ground - 14, rise: 34, wave: 210, shift: 0.6)
            hills(colors.near, base: ground - 3, rise: 20, wave: 290, shift: 2.4)
            for (x, size) in [(0.07, 21.0), (0.14, 15), (0.53, 13), (0.9, 23), (0.97, 16)] {
                tree(x: width * x, size: size)
            }
            gradient(colors.grass, from: ground, to: height)
            tufts()
            edge()
        }

        private func gradient(_ stops: [UInt32], from top: Double, to bottom: Double) {
            let list = stops.map { color($0) } as CFArray
            guard let gradient = CGGradient(colorsSpace: context.colorSpace, colors: list, locations: nil) else { return }
            context.saveGState()
            context.clip(to: CGRect(x: 0, y: top, width: width, height: bottom - top))
            context.drawLinearGradient(gradient, start: CGPoint(x: 0, y: top), end: CGPoint(x: 0, y: bottom), options: [])
            context.restoreGState()
        }

        private mutating func stars() {
            for _ in 0..<Int(width * ground / 2600) {
                let size = Double.random(in: 0.8...2, using: &random)
                let x = Double.random(in: 0...width, using: &random)
                let y = Double.random(in: 0...(ground * 0.8), using: &random)
                context.setFillColor(color(0xffffff, Double.random(in: 0.35...0.9, using: &random)))
                context.fillEllipse(in: CGRect(x: x, y: y, width: size, height: size))
            }
        }

        private func orb(night: Bool) {
            let centre = CGPoint(x: width * 0.84, y: ground * 0.3)
            for (radius, alpha) in [(44.0, 0.12), (31, 0.2)] { disc(centre, radius, color(0xfff3c4, alpha)) }
            disc(centre, 19, color(night ? 0xf4efd4 : 0xffe48a))
            guard night else { return }
            for (x, y, radius) in [(-6.0, -4.0, 4.0), (5, 4, 3), (4, -8, 2)] {
                disc(CGPoint(x: centre.x + x, y: centre.y + y), radius, color(0xd9d3b4))
            }
        }

        private func cloud(x: Double, y: Double, size: Double) {
            let path = CGMutablePath()
            for (dx, dy, radius) in [(-1.5, 0.25, 0.55), (-0.7, -0.15, 0.85), (0.4, -0.3, 1), (1.4, 0.1, 0.7)] {
                let r = radius * size
                path.addEllipse(in: CGRect(x: x + dx * size - r, y: y + dy * size - r, width: 2 * r, height: 2 * r))
            }
            context.saveGState()
            // A flat base, and one transparency for the whole puff.
            context.clip(to: CGRect(x: x - 3 * size, y: y - 3 * size, width: 6 * size, height: 3.55 * size))
            path.addRect(CGRect(x: x - 1.8 * size, y: y, width: 3.6 * size, height: size))
            context.setFillColor(color(colors.cloud, colors.cloudAlpha))
            context.addPath(path)
            context.fillPath(using: .winding)
            context.restoreGState()
        }

        private func hills(_ hex: UInt32, base: Double, rise: Double, wave: Double, shift: Double) {
            context.move(to: CGPoint(x: 0, y: ground + 1))
            for x in stride(from: 0, through: width + 6, by: 6) {
                let lift = 0.5 + 0.32 * sin(x / wave * 6.283 + shift) + 0.18 * sin(x / wave * 14.1 + shift * 3)
                context.addLine(to: CGPoint(x: x, y: base - rise * lift))
            }
            context.addLine(to: CGPoint(x: width, y: ground + 1))
            context.setFillColor(color(hex))
            context.fillPath()
        }

        private func tree(x: Double, size: Double) {
            context.setFillColor(color(colors.trunk))
            context.fill(CGRect(x: x - size * 0.09, y: ground - size * 0.9, width: size * 0.18, height: size))
            let crown = CGPoint(x: x, y: ground - size * 1.35)
            for (dx, dy, radius) in [(-0.45, 0.2, 0.55), (0.45, 0.2, 0.55), (0, -0.2, 0.7)] {
                disc(CGPoint(x: crown.x + dx * size, y: crown.y + dy * size), radius * size, color(colors.trees))
            }
            disc(CGPoint(x: x - size * 0.16, y: crown.y - size * 0.32), size * 0.42, color(colors.treeLight))
        }

        /// Short strokes that get larger towards the viewer.
        private mutating func tufts() {
            context.setLineCap(.round)
            context.setStrokeColor(color(colors.tuft, 0.75))
            for _ in 0..<Int(width * (height - ground) / 1900) {
                let depth = Double.random(in: 0.04...1, using: &random)
                let x = Double.random(in: 0...width, using: &random), y = ground + depth * (height - ground)
                let size = 2 + 5 * depth
                context.setLineWidth(0.8 + 0.8 * depth)
                for lean in [-0.7, 0, 0.7] {
                    context.move(to: CGPoint(x: x + lean * size * 0.4, y: y))
                    context.addLine(to: CGPoint(x: x + lean * size, y: y - size * (lean == 0 ? 1.2 : 0.9)))
                }
                context.strokePath()
            }
        }

        /// Taller grass and flowers along the bottom, thickest in the corners.
        private mutating func edge() {
            let reach = min(width * 0.34, 170)
            for corner in [0.0, width] {
                let inward = corner == 0 ? 1.0 : -1.0
                for index in 0..<34 {
                    let along = Double.random(in: 0...1, using: &random)
                    let tall = (1 - along) * 40 + Double.random(in: 10...24, using: &random)
                    let x = corner + inward * along * reach
                    blade(x: x, tall: tall, lean: Double.random(in: -9...9, using: &random) + inward * 4,
                          color: color(index.isMultiple(of: 3) ? colors.bladeLight : colors.blade))
                }
                for (along, lift, size, daisy) in
                    [(0.1, 47.0, 6.5, true), (0.24, 34, 5, false), (0.4, 27, 5.6, true), (0.62, 17, 4.2, false)] {
                    flower(x: corner + inward * along * reach, y: height - lift, size: size, daisy: daisy)
                }
            }
        }

        private func blade(x: Double, tall: Double, lean: Double, color: CGColor) {
            let tip = CGPoint(x: x + lean, y: height - tall)
            context.move(to: CGPoint(x: x - 2.4, y: height + 2))
            context.addQuadCurve(to: tip, control: CGPoint(x: x - 1.5, y: height - tall * 0.55))
            context.addQuadCurve(to: CGPoint(x: x + 2.4, y: height + 2), control: CGPoint(x: x + 2.4, y: height - tall * 0.5))
            context.setFillColor(color)
            context.fillPath()
        }

        private func flower(x: Double, y: Double, size: Double, daisy: Bool) {
            context.setStrokeColor(color(colors.blade))
            context.setLineWidth(1.6)
            context.move(to: CGPoint(x: x, y: y))
            context.addQuadCurve(to: CGPoint(x: x + 3, y: height + 2), control: CGPoint(x: x - 3, y: (y + height) / 2))
            context.strokePath()
            let count = daisy ? 9 : 5
            for index in 0..<count {
                context.saveGState()
                context.translateBy(x: x, y: y)
                context.rotate(by: Double(index) / Double(count) * 6.283)
                context.setFillColor(color(daisy ? colors.petal : colors.buttercup))
                let petal = daisy ? size * 0.44 : size * 0.8
                context.fillEllipse(in: CGRect(x: -petal / 2, y: -size, width: petal, height: size * 0.9))
                context.restoreGState()
            }
            disc(CGPoint(x: x, y: y), size * 0.34, color(colors.centre))
        }

        private func disc(_ centre: CGPoint, _ radius: Double, _ color: CGColor) {
            context.setFillColor(color)
            context.fillEllipse(in: CGRect(x: centre.x - radius, y: centre.y - radius, width: 2 * radius, height: 2 * radius))
        }

        private func color(_ hex: UInt32, _ alpha: Double = 1) -> CGColor {
            CGColor(srgbRed: Double(hex >> 16 & 255) / 255, green: Double(hex >> 8 & 255) / 255,
                    blue: Double(hex & 255) / 255, alpha: alpha)
        }
    }
}
