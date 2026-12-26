package dev.aryanastra.moss;

import org.junit.Test;
import static org.junit.Assert.assertEquals;

public class TurnGestureTest {
    @Test public void lockedPhoneTurnsInBothDirectionsAcrossZero() {
        var turn = new TurnGesture();
        assertEquals(0, turn.sample(355));
        for (int angle : new int[] {90, 180, 270, 0}) assertEquals(-1, turn.sample(angle));
        for (int angle : new int[] {270, 180, 90, 359}) assertEquals(1, turn.sample(angle));
    }

    @Test public void noReactionOnNoiseFlatOrWake() {
        var turn = new TurnGesture();
        for (int angle : new int[] {2, 359, 8, 29, 49, 43, 47, 59}) assertEquals(0, turn.sample(angle));
        assertEquals(-1, turn.sample(61));
        for (int angle : new int[] {54, 34, 50, 75, -1, 180, 190}) assertEquals(0, turn.sample(angle));
        assertEquals(-1, turn.sample(0));
    }
}
