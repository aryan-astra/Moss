package dev.aryanastra.moss;

import org.junit.Test;
import static org.junit.Assert.assertEquals;

public class PhoneGestureTest {
    private final PhoneGesture gesture = new PhoneGesture();

    @Test public void gravityTracksQuarterTurnsWithRotationLocked() {
        assertEquals(0, gesture.sample(0, 0, 9.8, 0));
        assertEquals(0, gesture.sample(100, -9.8, 0, 0));
        assertEquals(-1, gesture.sample(300, -9.8, 0, 0));
        assertEquals(0, gesture.sample(400, 0, 9.8, 0));
        assertEquals(1, gesture.sample(600, 0, 9.8, 0));
    }

    @Test public void slowRotationDoesNotShake() {
        int turns = 0;
        for (int i = 0; i <= 90; i++) {
            double angle = Math.toRadians(i);
            int event = gesture.sample(i * 50, -9.81 * Math.sin(angle), 9.81 * Math.cos(angle), 0);
            if (event != 0) {
                assertEquals(-1, event);
                turns++;
            }
        }
        assertEquals(1, turns);
    }

    @Test public void singleKnockAndRestingFlatDoNotTrigger() {
        assertEquals(0, gesture.sample(0, 0, 9.8, 0));
        assertEquals(0, gesture.sample(100, 0, 26, 0));
        assertEquals(0, gesture.sample(150, 0, 9.8, 0));
        assertEquals(0, gesture.sample(600, 0, 0, 9.8));
        assertEquals(0, gesture.sample(800, 0, 0, 9.8));
        assertEquals(0, gesture.sample(900, 9.8, 0, 0));
        assertEquals(0, gesture.sample(1100, 9.8, 0, 0));
    }

    @Test public void separatesShakesBySpeedAndForce() {
        assertEquals(PhoneGesture.GENTLE, shake(0, 150, 5));
        assertEquals(PhoneGesture.HARD, shake(2500, 100, 5));
        assertEquals(PhoneGesture.HARD, shake(5000, 150, 9));
    }

    @Test public void repeatedGentleMotionCountsButSmallVibrationsDoNot() {
        for (int phase = 0; phase < 20; phase++) {
            var phone = new PhoneGesture();
            int reactions = 0;
            for (int ms = 0; ms < 1800; ms += 50) {
                double amplitude = ms < 800 ? 2 : 4.5;
                double x = amplitude * Math.sin(2 * Math.PI * (3 * ms / 1000.0 + phase * .05));
                int event = phone.sample(ms, x, 9.81, 0);
                if (ms < 800) assertEquals(0, event);
                if (event != 0) {
                    assertEquals(PhoneGesture.GENTLE, event);
                    reactions++;
                }
            }
            assertEquals(1, reactions);
        }
    }

    private int shake(long start, long interval, double force) {
        assertEquals(0, gesture.sample(start, 0, 0, 9.81));
        assertEquals(0, gesture.sample(start + interval, force, 0, 9.81));
        assertEquals(0, gesture.sample(start + 2 * interval, -force, 0, 9.81));
        return gesture.sample(start + 3 * interval, force, 0, 9.81);
    }

    @Test public void noRepeatedReactionDuringOneBurstOrFromStaleSamples() {
        assertEquals(PhoneGesture.HARD, shake(0, 50, 8));
        for (int i = 4; i < 28; i++)
            assertEquals(0, gesture.sample(i * 50, i % 2 == 0 ? -8 : 8, 0, 9.81));
        assertEquals(0, gesture.sample(5000, 0, 9.81, 0));
        assertEquals(0, gesture.sample(5050, Double.NaN, 0, 0));
        assertEquals(0, gesture.sample(5100, 0, 9.81, 0));
    }
}
