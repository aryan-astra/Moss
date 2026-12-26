package dev.aryanastra.moss;

/** A quarter turn with a dead band around each diagonal. The display can be locked. */
final class TurnGesture {
    private int quadrant = -1;

    int sample(int degrees) {
        if (degrees < 0 || degrees >= 360) {
            quadrant = -1; // Phone lying flat, or monitoring paused.
            return 0;
        }
        int nearest = (degrees + 45) / 90 % 4;
        int offset = (degrees - nearest * 90 + 540) % 360 - 180;
        if (Math.abs(offset) > 30) return 0;
        int previous = quadrant;
        quadrant = nearest;
        if (previous < 0 || previous == nearest) return 0;
        // OrientationEventListener measures clockwise physical rotation.
        // The pet leans back against the turn before finding its balance.
        return (nearest - previous + 4) % 4 == 3 ? 1 : -1;
    }
}
