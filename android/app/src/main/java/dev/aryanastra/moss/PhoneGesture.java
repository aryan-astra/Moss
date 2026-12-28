package dev.aryanastra.moss;

/** Classifies accelerometer samples (m/s²) locally. Time is monotonic milliseconds. */
final class PhoneGesture {
    static final int GENTLE = 2, HARD = -2;
    private final TurnGesture turn = new TurnGesture();
    private long previous = -1, stableAfter, firstImpulse, lastImpulse, cooldown;
    private double x, y, z, ix, iy, iz, peak;
    private int impulses;

    /** Returns a signed quarter turn (±1), a shake (±2), or zero. */
    int sample(long now, double ax, double ay, double az) {
        if (!Double.isFinite(ax + ay + az)) return 0;
        long dt = now - previous;
        if (previous < 0 || dt > 600 || dt < 0) {
            turn.sample(-1);
            impulses = 0;
            stableAfter = cooldown = now;
            x = ax;
            y = ay;
            z = az;
        } else if (dt < 30) return 0;
        previous = now;
        double dx = ax - x, dy = ay - y, dz = az - z;
        x = ax;
        y = ay;
        z = az;
        double change = dx * dx + dy * dy + dz * dz;
        if (change >= 3.2 * 3.2) {
            // A pickup, bump or turn can be forceful. Require two reversals
            // along the same axis before responding, including on a flat phone.
            stableAfter = now + 140;
            if (now < cooldown) return 0;
            if (now - lastImpulse > 260) impulses = 0;
            if (impulses == 0) {
                firstImpulse = now;
                peak = change;
            } else {
                double dot = dx * ix + dy * iy + dz * iz;
                double lastChange = ix * ix + iy * iy + iz * iz;
                if (dot >= 0 || 4 * dot * dot < lastChange * change || now - lastImpulse < 45) return 0;
            }
            ix = dx;
            iy = dy;
            iz = dz;
            peak = Math.max(peak, change);
            lastImpulse = now;
            if (++impulses < 3) return 0;
            impulses = 0;
            boolean hard = peak >= 13 * 13 || (now - firstImpulse <= 220 && peak >= 8 * 8);
            cooldown = now + (hard ? 2600 : 1500);
            return hard ? HARD : GENTLE;
        }
        if (now < stableAfter) return 0;
        // Android axes stay in the device's natural orientation when rotation
        // is locked. Ignore near-horizontal poses with no reliable heading.
        double horizontal = x * x + y * y;
        if (horizontal * 4 < z * z || horizontal < 1) return turn.sample(-1);
        double gravity = horizontal + z * z;
        if (gravity < 7 * 7 || gravity > 12 * 12) return 0;
        return turn.sample((int) Math.round(Math.toDegrees(Math.atan2(-x, y)) + 360) % 360);
    }
}
