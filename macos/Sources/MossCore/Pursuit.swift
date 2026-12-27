import Foundation

public struct Body: Equatable, Sendable {
    public var x = 0.0, y = 0.0, vx = 0.0, vy = 0.0
    public init(x: Double = 0, y: Double = 0, vx: Double = 0, vy: Double = 0) {
        self.x = x
        self.y = y
        self.vx = vx
        self.vy = vy
    }

    /// Run toward a point, a port of pursue() in getmoss art/motion.js. The
    /// spring is solved in points. The result is the ground covered in the
    /// rig's plane, including the path taken through a turn.
    public mutating func pursue(
        stopX: Double, stopY: Double, size: Double, width: Double, height: Double, dt: Double, attacking: Bool
    ) -> Double {
        let left = 0.74 * size, top = 0.68 * size
        let right = width - left, bottom = height - 0.65 * size
        let tx = clamp(stopX, left, right), ty = clamp(stopY, top, bottom)
        let dx = tx - x, dy = ty - y
        let units = Motion.units(size: size), depth = Motion.depth
        let remaining = hypot(dx, dy / depth) * units
        if remaining < 0.05 && hypot(vx, vy) * units < 1 {
            self = Body(x: tx, y: ty)
            return 0
        }

        // Limit the driving force at a gallop. For a large warp, let the lead
        // grow with the gap, so even a tiny pet can catch up on a wide screen.
        let rate = attacking ? 34.0 : 26
        let cruise = attacking ? 480.0 : 238
        let boost = attacking ? 9.0 : 4
        let fastest = cruise + boost * max(0, remaining - 40)
        let nx, ny, speedX, speedY: Double
        if rate * remaining > 2 * fastest {
            // Sample the remaining gap halfway through the step. Integrating the
            // speed response avoids an extra frame of lag on slower displays.
            let mx = dx - vx * dt / 2, my = dy - vy * dt / 2
            let middle = max(0.01, hypot(mx, my / depth) * units)
            let scale = (cruise + boost * max(0, middle - 40)) / middle
            let ux = mx * scale, uy = my * scale
            let decay = exp(-2 * rate * dt)
            let drift = (1 - decay) / (2 * rate)
            nx = x + ux * dt + (vx - ux) * drift
            ny = y + uy * dt + (vy - uy) * drift
            speedX = ux + (vx - ux) * decay
            speedY = uy + (vy - uy) * decay
        } else {
            // Close approaches use an exact critically damped solution.
            let decay = exp(-rate * dt)
            let cx = (vx - rate * dx) * dt, cy = (vy - rate * dy) * dt
            nx = tx + (cx - dx) * decay
            ny = ty + (cy - dy) * decay
            speedX = (vx - rate * cx) * decay
            speedY = (vy - rate * cy) * decay
        }
        let from = self
        x = clamp(nx, left, right)
        y = clamp(ny, top, bottom)
        vx = nx == x ? speedX : 0
        vy = ny == y ? speedY : 0
        return hypot(x - from.x, (y - from.y) / depth) * units
    }
}
