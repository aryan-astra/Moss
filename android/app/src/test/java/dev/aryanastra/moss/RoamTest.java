package dev.aryanastra.moss;

import org.junit.Test;
import java.util.Random;
import static org.junit.Assert.*;

public class RoamTest {
    private static Roam journey() {
        Roam pet = new Roam(new Random(14));
        pet.fit(220, 610, 0);
        pet.enable(true, 0);
        pet.advance(2400);
        return pet;
    }

    @Test public void routeHasNoFrameRateDependency() {
        Roam sparse = journey(), smooth = journey();
        assertEquals(0, sparse.vx(), 0);
        for (int t = 2401; t <= 3200; t++) smooth.advance(t);
        sparse.advance(3200);
        assertEquals(sparse.x(), smooth.x(), 1e-6);
        assertEquals(sparse.y(), smooth.y(), 1e-6);
        assertTrue(Math.hypot(sparse.vx(), sparse.vy()) > 0);
        sparse.advance(6000);
        assertFalse(sparse.walking());
        assertEquals(0, sparse.vx(), 0);
        assertEquals(0, sparse.vy(), 0);
    }

    @Test public void rotatesInFlightWithoutTeleportingOrReversing() {
        Roam pet = journey();
        pet.advance(2850);
        double x = pet.x(), y = pet.y(), vx = pet.vx(), vy = pet.vy();
        pet.fit(590, 180, 2850);
        assertTrue(pet.walking());
        assertEquals(x / 220, pet.x() / 590, 1e-6);
        assertEquals(y / 610, pet.y() / 180, 1e-6);
        assertEquals(Math.signum(vx), Math.signum(pet.vx()), 0);
        assertEquals(Math.signum(vy), Math.signum(pet.vy()), 0);
        assertBounded(pet, 590, 180);
        double rotated = pet.x();
        pet.advance(2860);
        assertTrue(Math.abs(pet.x() - rotated) <= 1.21);
    }

    @Test public void dragInterruptsAndParksUntilNextWalk() {
        Roam pet = journey();
        pet.hold(2700);
        pet.dragTo(-90, 900, 2720);
        assertEquals(0, pet.x(), 0);
        assertEquals(610, pet.y(), 0);
        assertTrue(pet.vx() < 0 && pet.vy() > 0);
        pet.advance(35000);
        assertEquals(0, pet.vy(), 0);
        pet.dragTo(100, 255, 35020);
        pet.release(35045);
        pet.advance(52900);
        assertEquals(100, pet.x(), 0);
        assertEquals(255, pet.y(), 0);
        assertFalse(pet.walking());
        pet.advance(53200);
        assertTrue(pet.walking());
        pet.enable(false, 53700);
        pet.advance(86400000);
        assertFalse(pet.walking());
        assertEquals(100, pet.x(), 0);
        assertEquals(255, pet.y(), 0);
    }

    @Test public void staysInsideChangingInsetsDuringLongSessions() {
        Roam pet = journey();
        int width = 220, height = 610;
        for (int i = 0; i < 18000; i++) {
            long now = 2400L + i * 33L;
            if (i % 251 == 0) {
                width = i % 2 == 0 ? 0 : 360;
                height = i % 3 == 0 ? 0 : 580;
                pet.fit(width, height, now);
            }
            pet.advance(now);
            assertBounded(pet, width, height);
        }
    }

    @Test public void shakeKeepsPawsPlantedAndHonorsManualParking() {
        Roam pet = journey();
        pet.advance(2900);
        assertTrue(pet.walking());
        double x = pet.x(), y = pet.y();
        pet.restUntil(5400);
        pet.advance(5399);
        assertFalse(pet.walking());
        assertEquals(x, pet.x(), 0);
        assertEquals(y, pet.y(), 0);
        assertEquals(0, Math.hypot(pet.vx(), pet.vy()), 0);
        pet.advance(5400);
        assertTrue(pet.walking());
        pet.hold(5500);
        pet.release(5600);
        pet.restUntil(8000);
        pet.advance(8100);
        assertFalse(pet.walking());
    }

    private static void assertBounded(Roam pet, int width, int height) {
        assertTrue(pet.x() >= 0 && pet.x() <= width);
        assertTrue(pet.y() >= 0 && pet.y() <= height);
        assertTrue(Math.hypot(pet.vx(), pet.vy()) <= 120.0001);
    }
}
