package dev.aryanastra.moss;

import android.app.Instrumentation;
import android.content.Context;
import android.content.Intent;
import android.net.Uri;
import android.os.SystemClock;
import android.view.View;
import android.view.ViewGroup;
import android.webkit.WebView;

import androidx.test.ext.junit.runners.AndroidJUnit4;
import androidx.test.platform.app.InstrumentationRegistry;
import dev.aryanastra.moss.updates.AppUpdates;
import org.json.JSONObject;
import org.junit.Test;
import org.junit.runner.RunWith;

import java.util.concurrent.ArrayBlockingQueue;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicReference;

import static org.junit.Assert.*;

@RunWith(AndroidJUnit4.class)
public class StudioTest {
    private final Instrumentation device = InstrumentationRegistry.getInstrumentation();
    private final Context context = device.getTargetContext();

    @Test public void studioOnlyLoadsBundledFiles() throws Exception {
        for (String file : new String[] { "/studio/index.html", "/studio/logo.png", "/float/float.js",
                "/pet/moss-pet.js", "/pet/art/sound.js", "/pet/art/companions.js", "/pet/art/look.js",
                "/pet/sounds/duck.mp3" }) {
            var asset = PetWebView.respond(context, Uri.parse(PetWebView.ORIGIN + file));
            assertEquals(file, 200, asset.getStatusCode());
            try (var input = asset.getData()) { assertTrue(input.read() >= 0); }
        }
        for (String link : new String[] { "https://example.org/pet/art/look.js", "file:///pet/moss-pet.js",
                PetWebView.ORIGIN + "/studio/../pet/moss-pet.js", PetWebView.ORIGIN + "/studio/nope.js" })
            assertEquals(404, PetWebView.respond(context, Uri.parse(link)).getStatusCode());
    }

    @Test public void settingsKeepOnlyValidPetOptions() throws Exception {
        var saved = new PetSettings(new JSONObject().put("pet", "axolotl").put("variant", "anime")
                .put("earColor", " #FEE1B4 ").put("eyeColor", "purple").put("eyeSize", .6)
                .put("earSize", 3).put("size", 999).put("roam", false).put("unrelated", true));
        var restored = new PetSettings(new JSONObject(saved.json()));
        assertEquals("axolotl", restored.pet);
        assertEquals("anime", restored.variant);
        assertEquals("#fee1b4", restored.earColor);
        assertNull(restored.eyeColor);
        assertEquals(.75, restored.eyeSize, .0001);
        assertEquals(1.25, restored.earSize, .0001);
        assertEquals(120, restored.size);
        assertFalse(restored.roam);
        assertFalse(restored.toObject().has("unrelated"));
        assertEquals("moss", new PetSettings(new JSONObject()).pet);
        assertEquals("moss", new PetSettings(new JSONObject().put("pet", "unknown")).pet);
        assertEquals("midnight", new PetSettings(new JSONObject().put("pet", "midnight")).pet);
    }

    @Test public void outfitAndReactionSettingsRoundTrip() throws Exception {
        var saved = new PetSettings(new JSONObject().put("pet", "bao").put("outfit", 3)
                .put("thread", 4).put("mittens", true).put("reactToShake", false)
                .put("reactToMusic", false).put("reactToTurns", false));
        var restored = new PetSettings(new JSONObject(saved.json()));
        assertEquals("bao", restored.pet);
        assertEquals(3, restored.outfit);
        assertEquals(4, restored.thread);
        assertTrue(restored.mittens);
        assertFalse(restored.reactToShake);
        assertFalse(restored.reactToMusic);
        assertFalse(restored.reactToTurns);
        var invalid = new PetSettings(new JSONObject().put("outfit", 2.5).put("thread", 5));
        assertEquals(0, invalid.outfit);
        assertEquals(0, invalid.thread);
        assertFalse(invalid.mittens);
    }

    @Test public void meadowTracksPlaybackAcrossPauseAndResume() throws Exception {
        String before = PetSettings.read(context).json();
        var track = PetAudioTest.silentMedia();
        try {
            PetSettings.save(context, new JSONObject(before).put("reactToMusic", true)
                    .put("sound", false).toString());
            var intent = new Intent(context, MainActivity.class)
                    .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TASK);
            var activity = (MainActivity)device.startActivitySync(intent);
            try {
                var reference = new AtomicReference<WebView>();
                device.runOnMainSync(() -> reference.set(findWebView(activity.findViewById(android.R.id.content))));
                var web = reference.get();
                assertNotNull(web);
                await(web, "!!customElements.get('moss-pet') && !document.getElementById('arrival')");
                String wearing = "document.querySelector('moss-pet').music";
                assertEquals("false", evaluate(web, wearing));
                track.play();
                await(web, wearing);
                evaluate(web, "document.getElementById('motion').click()");
                await(web, "!" + wearing);
                evaluate(web, "document.getElementById('motion').click()");
                await(web, wearing);
                assertEquals(android.media.AudioTrack.PLAYSTATE_PLAYING, track.getPlayState());
                track.stop();
                await(web, "!" + wearing);
            } finally {
                device.runOnMainSync(activity::finish);
                device.waitForIdleSync();
            }
        } finally {
            track.release();
            PetSettings.save(context, before);
        }
    }

    @Test public void notificationOpensUpdatesAndAppearanceRoundTripsThroughWebView() throws Exception {
        String before = PetSettings.read(context).json();
        var intent = new Intent(context, MainActivity.class).setAction(AppUpdates.OPEN_UPDATES)
                .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TASK);
        var activity = (MainActivity)device.startActivitySync(intent);
        try {
            var reference = new AtomicReference<WebView>();
            device.runOnMainSync(() -> reference.set(findWebView(activity.findViewById(android.R.id.content))));
            WebView web = reference.get();
            assertNotNull(web);
            await(web, "typeof window.mossOpenUpdates === 'function' && document.querySelector('#settings').open"
                    + " && document.querySelector('#updates').getClientRects().length > 0");
            assertEquals("true", evaluate(web, "window.mossBack()"));
            await(web, "!document.getElementById('arrival') && document.querySelectorAll('#quick canvas').length > 0");
            assertEquals("true", evaluate(web, "Array.from(document.querySelectorAll('#quick button')).every(b => {"
                    + "const r=b.getBoundingClientRect(), rail=b.parentElement.getBoundingClientRect();"
                    + "return r.right <= rail.left || r.left >= rail.right || !!b.querySelector('canvas'); })"
                    + " && document.querySelectorAll('#quick canvas').length < 52"));
            assertEquals("true", evaluate(web, "!!customElements.get('moss-pet') && !document.querySelector('#github').hidden"
                    + " && !document.querySelector('#support').hidden && !!JSON.parse(MossAndroid.getState()).update"));
            evaluate(web, "document.querySelector('[data-open=gallery]').click()");
            await(web, "document.querySelectorAll('#roster [data-pet]').length === 52");
            assertEquals("true", evaluate(web, "Array.from(document.querySelectorAll('#roster [data-pet]')).every(b => {"
                    + "MossAndroid.save(JSON.stringify({pet:b.dataset.pet}));"
                    + "return JSON.parse(MossAndroid.getState()).pet === b.dataset.pet; })"));
            evaluate(web, "document.querySelector('[data-group=office]').click()");
            assertEquals("\"clippy,dot,merlin,rocky,f1\"", evaluate(web,
                    "Array.from(document.querySelectorAll('#roster button:not([hidden])'),b=>b.dataset.pet).join(',')"));
            evaluate(web, "document.querySelector('[data-group=visitors]').click()");
            assertEquals("\"quire,vesper,nib,tamar,possum,otter,bao\"", evaluate(web,
                    "Array.from(document.querySelectorAll('#roster button:not([hidden])'),b=>b.dataset.pet).join(',')"));
            evaluate(web, "const search=document.querySelector('#query'); search.value='burger';"
                    + "search.dispatchEvent(new Event('input'))");
            assertEquals("\"bao\"", evaluate(web, "document.querySelector('#roster button:not([hidden])').dataset.pet"));
            evaluate(web, "document.querySelector('#query').value='paper crane';"
                    + "document.querySelector('#query').dispatchEvent(new Event('input'))");
            assertEquals("1", evaluate(web, "document.querySelectorAll('#roster button:not([hidden])').length"));
            evaluate(web, "document.querySelector('#roster button:not([hidden])').click();"
                    + "document.querySelector('[data-open=settings]').click();"
                    + "document.querySelector('[data-style=anime]').click();"
                    + "document.querySelector('[data-feature=eye]').click();"
                    + "const slider=document.querySelector('#feature-size'); slider.value='1.21';"
                    + "slider.dispatchEvent(new Event('input',{bubbles:true}));"
                    + "slider.dispatchEvent(new Event('change',{bubbles:true}))");
            await(web, "JSON.parse(MossAndroid.getState()).eyeSize === 1.21");
            assertEquals("\"Crest\"", evaluate(web, "document.querySelector('[data-feature=ear]').textContent"));
            evaluate(web, "document.querySelector('[data-feature=ear]').click()");
            assertEquals("\"Crest size\"", evaluate(web, "document.querySelector('#scale-name').textContent"));
            PetSettings style = PetSettings.read(context);
            assertEquals("anime", style.variant);
            assertEquals(1.21, style.eyeSize, .0001);
            evaluate(web, "document.querySelector('[data-panel=wardrobe]').click();"
                    + "document.querySelector('#reset-outfit').click();"
                    + "document.querySelector('[data-outfit=\"2\"]').click();"
                    + "document.querySelector('#threads [aria-label=Plum]').click();"
                    + "document.querySelector('#mittens').click()");
            await(web, "!!document.querySelector('moss-pet[pet=quire][outfit=tee][thread=plum][mittens]')");
            var outfit = PetSettings.read(context);
            assertEquals("quire", outfit.pet);
            assertEquals(2, outfit.outfit);
            assertEquals(4, outfit.thread);
            assertTrue(outfit.mittens);
            assertEquals(1.21, outfit.eyeSize, .0001);
            evaluate(web, "document.querySelector('[data-panel=behavior]').click();"
                    + "document.querySelector('#music').click();"
                    + "if(!document.querySelector('#reduced').checked) document.querySelector('#reduced').click()");
            assertEquals(!outfit.reactToMusic, PetSettings.read(context).reactToMusic);
            assertEquals("true", evaluate(web, "['shake','turns','roam'].every(id => document.getElementById(id).disabled)"));
        } finally {
            device.runOnMainSync(activity::finish);
            device.waitForIdleSync();
            PetSettings.save(context, before);
        }
    }

    private static WebView findWebView(View v) {
        if (v instanceof WebView browser) return browser;
        if (v instanceof ViewGroup group) for (int i = 0; i < group.getChildCount(); i++) {
            WebView result = findWebView(group.getChildAt(i));
            if (result != null) return result;
        }
        return null;
    }

    private String evaluate(WebView web, String expression) throws InterruptedException {
        var response = new ArrayBlockingQueue<String>(1);
        device.runOnMainSync(() -> web.evaluateJavascript(expression, value -> response.offer(String.valueOf(value))));
        return response.poll(10, TimeUnit.SECONDS);
    }

    private void await(WebView web, String condition) throws InterruptedException {
        long until = SystemClock.uptimeMillis() + 20000;
        do {
            if ("true".equals(evaluate(web, condition))) return;
            SystemClock.sleep(100);
        } while (SystemClock.uptimeMillis() < until);
        fail("Studio condition timed out: " + condition);
    }
}
