package dev.aryanastra.moss;

import java.util.Random;

/** Top-left of the pet window in safe-area dp. Times are monotonic milliseconds. */
final class Roam {
    private final Random random;
    private double width, height, x, y, vx, vy;
    private double startX, startY, goalX, goalY, started, duration;
    private long nextWalk, lastDrag;
    private boolean placed, enabled, held;

    Roam(Random random) {
        this.random = random;
    }

    double x() { return x; }
    double y() { return y; }
    double vx() { return vx; }
    double vy() { return vy; }
    boolean walking() { return duration > 0; }

    void fit(double maxX, double maxY, long now) {
        double w = Math.max(0, maxX), h = Math.max(0, maxY);
        if (placed && width == w && height == h) return;
        // Change the coordinate system, not the destination. Re-time the
        // remaining arc so a tall route doesn't sprint across a wide screen.
        double progress = walking() ? fraction(now) : 0;
        x = map(x, width, w, .78);
        y = map(y, height, h, .74);
        if (walking()) {
            startX = map(startX, width, w, .78);
            startY = map(startY, height, h, .74);
            goalX = map(goalX, width, w, .78);
            goalY = map(goalY, height, h, .74);
            duration = walkDuration();
            started = now - progress * duration;
            sample(now);
        } else {
            vx = vy = 0;
        }
        width = w;
        height = h;
        placed = true;
    }

    private static double map(double point, double from, double to, double initial) {
        return (from > 0 ? point / from : initial) * to;
    }

    void enable(boolean roam, long now) {
        if (enabled == roam) return;
        enabled = roam;
        stop();
        nextWalk = now + 2400;
    }

    void hold(long now) {
        held = true;
        lastDrag = now;
        stop();
    }

    void dragTo(double left, double top, long now) {
        if (!held) return;
        double px = Math.max(0, Math.min(left, width));
        double py = Math.max(0, Math.min(top, height));
        double dt = Math.max(1, now - lastDrag) * .001;
        // Estimate speed over a short interval instead of forwarding a
        // one-pixel digitizer jump as a full sprint.
        double weight = 1 - Math.exp(-dt * 22);
        vx += ((px - x) / dt - vx) * weight;
        vy += ((py - y) / dt - vy) * weight;
        x = px;
        y = py;
        lastDrag = now;
    }

    void release(long now) {
        held = false;
        // Let a deliberate placement stick, including time for a short nap.
        restUntil(now + 18000);
    }

    void restUntil(long until) {
        stop();
        nextWalk = Math.max(nextWalk, until);
    }

    void advance(long now) {
        if (held) {
            if (now - lastDrag > 90) vx = vy = 0;
            return;
        }
        if (!enabled || !placed) return;
        if (!walking()) {
            if (now < nextWalk) return;
            startX = x;
            startY = y;
            // Prefer short strolls, keeping the route within the usable
            // rectangle. On a narrow display, walk along the longer axis.
            boolean horizontal = width >= 64 && (height < 64 || random.nextInt(3) != 0);
            goalX = destination(x, width, horizontal);
            goalY = destination(y, height, !horizontal);
            duration = walkDuration();
            started = now;
        }
        sample(now);
    }

    private double destination(double at, double limit, boolean along) {
        if (!along) return Math.max(0, Math.min(limit, at + (random.nextDouble() - .5) * 86));
        double room = Math.max(at, limit - at);
        double distance = Math.min(room, 64 + random.nextDouble() * 160);
        return at < limit / 2 ? at + distance : at - distance;
    }

    private double walkDuration() {
        // The cubic's peak is 1.5 times its average speed.
        return Math.max(900, Math.hypot(goalX - startX, goalY - startY) * 12.5);
    }

    private double fraction(long now) {
        return Math.max(0, Math.min(1, (now - started) / duration));
    }

    private void sample(long now) {
        double u = fraction(now);
        double position = u * u * (3 - 2 * u);
        double speed = 6000 * u * (1 - u) / duration;
        x = startX + (goalX - startX) * position;
        y = startY + (goalY - startY) * position;
        vx = (goalX - startX) * speed;
        vy = (goalY - startY) * speed;
        if (u == 1) {
            stop();
            nextWalk = now + 5500 + random.nextInt(16000);
        }
    }

    private void stop() {
        duration = vx = vy = 0;
    }
}
