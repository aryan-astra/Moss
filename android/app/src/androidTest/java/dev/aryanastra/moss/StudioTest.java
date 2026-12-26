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
        for (String file : new String[] { "/studio/index.html", "/float/float.js", "/pet/moss-pet.js",
                "/pet/art/companions.js", "/pet/art/look.js", "/pet/sounds/duck.mp3" }) {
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
        assertEquals("midnight", new PetSettings(new JSONObject().put("pet", "unknown")).pet);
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
                    + " && !document.querySelector('#updates').hidden");
            assertEquals("true", evaluate(web, "window.mossBack()"));
            await(web, "!document.getElementById('arrival') && document.querySelectorAll('#quick canvas').length > 0");
            assertEquals("true", evaluate(web, "Array.from(document.querySelectorAll('#quick button')).every(b => {"
                    + "const r=b.getBoundingClientRect(), rail=b.parentElement.getBoundingClientRect();"
                    + "return r.right <= rail.left || r.left >= rail.right || !!b.querySelector('canvas'); })"
                    + " && document.querySelectorAll('#quick canvas').length < 40"));
            assertEquals("true", evaluate(web, "!!customElements.get('moss-pet') && !document.querySelector('#github').hidden"
                    + " && !document.querySelector('#support').hidden && !!JSON.parse(MossAndroid.getState()).update"));
            evaluate(web, "document.querySelector('[data-open=gallery]').click()");
            await(web, "document.querySelectorAll('#roster [data-pet]').length === 40");
            assertEquals("true", evaluate(web, "Array.from(document.querySelectorAll('#roster [data-pet]')).every(b => {"
                    + "MossAndroid.save(JSON.stringify({pet:b.dataset.pet}));"
                    + "return JSON.parse(MossAndroid.getState()).pet === b.dataset.pet; })"));
            evaluate(web, "window.mossBack(); document.querySelector('[data-open=settings]').click();"
                    + "document.querySelector('[data-style=anime]').click();"
                    + "document.querySelector('[data-feature=eye]').click();"
                    + "const slider=document.querySelector('#feature-size'); slider.value='1.21';"
                    + "slider.dispatchEvent(new Event('input',{bubbles:true}));"
                    + "slider.dispatchEvent(new Event('change',{bubbles:true}))");
            await(web, "JSON.parse(MossAndroid.getState()).eyeSize === 1.21");
            PetSettings style = PetSettings.read(context);
            assertEquals("anime", style.variant);
            assertEquals(1.21, style.eyeSize, .0001);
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
