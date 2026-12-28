package dev.aryanastra.moss;

import org.junit.Test;
import static org.junit.Assert.*;

public class PetVoiceTest {
    @Test public void gesturesResolveToShortBundledCues() {
        assertEquals("mrow", PetVoice.clip("midnight", "speak", 0));
        assertEquals("cat-pat", PetVoice.clip("midnight", "pat", 0));
        assertEquals("cat-purr", PetVoice.clip("soot", "pat", 1));
        assertEquals("cat-pat-2", PetVoice.clip("fold", "pat", 2));
        assertEquals("cat-pat", PetVoice.clip("fold", "pat", 3));
        assertEquals("pat-dog", PetVoice.clip("pug", "pat", 0));
        assertEquals("paw-both", PetVoice.clip("wolf", "both", 0));
        assertEquals("yarn-throw", PetVoice.clip("moss", "throw", 0));
        assertEquals("duck", PetVoice.clip("ducky", "wave", 0));
        assertEquals("bean", PetVoice.clip("bao", "wave", 0));
        assertEquals("soft-tap", PetVoice.clip("otter", "shake", 0));
        assertTrue(PetVoice.pitch("ducky") > PetVoice.pitch("waffle"));
    }

    @Test public void everySelectedCompanionHasAVoice() {
        for (String pet : PetSettings.IDS.trim().split(" ")) {
            assertNotNull(pet, PetVoice.clip(pet, "pat", 0));
            assertNotNull(pet, PetVoice.clip(pet, "speak", 0));
            assertTrue(pet, PetVoice.pitch(pet) >= .5f && PetVoice.pitch(pet) <= 2f);
        }
    }

    @Test public void bridgeCannotSelectFilesOrStartAmbientSounds() {
        assertNull(PetVoice.clip("../studio", "speak", 0));
        assertNull(PetVoice.clip("lark", "bird.mp3", 0));
        assertNull(PetVoice.clip("midnight", "sleep", 0));
        assertNull(PetVoice.clip("midnight", "busy", 0));
        assertNull(PetVoice.clip("midnight", null, 0));
        assertNull(PetVoice.clip(null, "wave", 0));
    }
}
