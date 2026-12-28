package dev.aryanastra.moss;

import android.media.AudioAttributes;
import android.media.AudioFormat;
import android.media.AudioManager;
import android.media.AudioTrack;
import android.net.Uri;

import androidx.test.ext.junit.runners.AndroidJUnit4;
import androidx.test.platform.app.InstrumentationRegistry;
import org.json.JSONObject;
import org.junit.Test;
import org.junit.runner.RunWith;

import java.io.BufferedReader;
import java.io.InputStreamReader;
import java.util.HashSet;
import java.util.concurrent.ArrayBlockingQueue;
import java.util.concurrent.TimeUnit;
import java.util.stream.Collectors;
import static org.junit.Assert.*;
import static org.junit.Assume.assumeTrue;

@RunWith(AndroidJUnit4.class)
public class PetAudioTest {
    /** Opt in with -Pandroid.testInstrumentationRunnerArguments.mossSilentMedia=true.
     * Use silence on an idle test device without requesting focus or changing volume. */
    static AudioTrack silentMedia() {
        assumeTrue("true".equals(InstrumentationRegistry.getArguments().getString("mossSilentMedia")));
        var device = InstrumentationRegistry.getInstrumentation();
        var context = device.getTargetContext();
        var manager = context.getSystemService(AudioManager.class);
        assumeTrue(manager != null && manager.getMode() == AudioManager.MODE_NORMAL
                && !manager.isMusicActive() && manager.getActivePlaybackConfigurations().isEmpty());
        short[] silence = new short[16000];
        var track = new AudioTrack.Builder()
                .setAudioAttributes(new AudioAttributes.Builder().setUsage(AudioAttributes.USAGE_MEDIA)
                        .setContentType(AudioAttributes.CONTENT_TYPE_MUSIC).build())
                .setAudioFormat(new AudioFormat.Builder().setSampleRate(16000)
                        .setEncoding(AudioFormat.ENCODING_PCM_16BIT)
                        .setChannelMask(AudioFormat.CHANNEL_OUT_MONO).build())
                .setTransferMode(AudioTrack.MODE_STATIC).setBufferSizeInBytes(silence.length * 2).build();
        try {
            assertEquals(silence.length, track.write(silence, 0, silence.length));
            assertEquals(AudioTrack.SUCCESS, track.setLoopPoints(0, silence.length, -1));
            return track;
        } catch (Throwable failure) {
            track.release();
            throw failure;
        }
    }

    @Test public void headphonesFollowMediaStartAndStop() throws Exception {
        var device = InstrumentationRegistry.getInstrumentation();
        var changes = new ArrayBlockingQueue<Boolean>(4);
        var pet = new PetAudio(device.getTargetContext(), changes::offer);
        var settings = new PetSettings(new JSONObject().put("reactToMusic", true).put("sound", false));
        var track = silentMedia();
        try {
            device.runOnMainSync(() -> pet.setActive(true, settings));
            assertFalse(pet.music());
            track.play();
            assertEquals(Boolean.TRUE, changes.poll(4, TimeUnit.SECONDS));
            track.stop();
            assertEquals(Boolean.FALSE, changes.poll(4, TimeUnit.SECONDS));
        } finally {
            track.release();
            device.runOnMainSync(pet::close);
        }
    }

    @Test public void localSoundModuleUsesNativeCues() throws Exception {
        var context = InstrumentationRegistry.getInstrumentation().getTargetContext();
        var sound = PetWebView.respond(context, Uri.parse(PetWebView.ORIGIN + "/pet/art/sound.js"));
        assertEquals(200, sound.getStatusCode());
        try (var reader = new BufferedReader(new InputStreamReader(sound.getData()))) {
            String code = reader.lines().collect(Collectors.joining());
            assertTrue(code.contains("MossAndroid?.playSound"));
            assertTrue(code.contains("MossAndroid?.pauseSounds"));
            assertFalse(code.contains("new Audio("));
        }
    }

    @Test public void everyNativeClipIsReadableBySoundPool() throws Exception {
        var assets = InstrumentationRegistry.getInstrumentation().getTargetContext().getAssets();
        var clips = new HashSet<String>();
        for (String pet : PetSettings.IDS.trim().split(" ")) {
            for (String cue : new String[] {"pat", "speak", "wave", "left", "right", "both",
                    "bat", "throw", "jump", "roll", "dance", "dizzy", "shake"}) {
                clips.add(PetVoice.clip(pet, cue, 0));
            }
            clips.add(PetVoice.clip(pet, "pat", 1));
            clips.add(PetVoice.clip(pet, "pat", 2));
        }
        for (String clip : clips) {
            assertNotNull(clip);
            try (var file = assets.openFd("pet/sounds/" + clip + ".mp3")) {
                assertTrue(clip, file.getLength() > 0);
            }
        }
    }
}
