package dev.aryanastra.moss;

import org.junit.Test;

import static org.junit.Assert.assertEquals;

public class PetAudioPolicyTest {
    @Test public void soundOnlyNeverPollsTheAudioService() {
        for (boolean registered : new boolean[] { false, true }) {
            assertEquals(0, PetAudio.recheckDelay(registered, false, true));
            assertEquals(0, PetAudio.recheckDelay(registered, false, false));
        }
    }

    @Test public void headphonesUseCallbacksUnlessThePlayerOnlyExposesTheMusicFlag() {
        assertEquals(0, PetAudio.recheckDelay(true, true, false));
        assertEquals(1000, PetAudio.recheckDelay(true, true, true));
        assertEquals(3000, PetAudio.recheckDelay(false, true, true));
        assertEquals(3000, PetAudio.recheckDelay(false, true, false));
        assertEquals(0, PetAudio.recheckDelay(false, true, null));
    }
}
