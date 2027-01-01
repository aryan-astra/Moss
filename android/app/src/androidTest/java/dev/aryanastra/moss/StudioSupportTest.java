package dev.aryanastra.moss;

import android.app.Instrumentation;
import android.webkit.JavascriptInterface;
import android.webkit.WebView;

import androidx.test.ext.junit.runners.AndroidJUnit4;
import androidx.test.platform.app.InstrumentationRegistry;
import org.junit.Test;
import org.junit.runner.RunWith;

import java.util.concurrent.ArrayBlockingQueue;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicReference;

import static org.junit.Assert.*;

@RunWith(AndroidJUnit4.class)
public class StudioSupportTest {
    private final Instrumentation device = InstrumentationRegistry.getInstrumentation();

    @Test public void reportingConsentDoesNotMoveBetweenDestinations() {
        var prefs = device.getTargetContext().getSharedPreferences("test-reporting-origin", 0);
        try {
            assertTrue(prefs.edit().clear().putBoolean("USAGE", true).commit());
            assertTrue(Reports.prepareDestination(prefs, "https://first.example"));
            assertFalse(prefs.contains("USAGE"));
            assertTrue(prefs.edit().putBoolean("USAGE", true).putString("installation", "old").commit());
            assertTrue(Reports.prepareDestination(prefs, "https://first.example"));
            assertTrue(prefs.getBoolean("USAGE", false));
            assertTrue(Reports.prepareDestination(prefs, "https://second.example"));
            assertFalse(prefs.contains("USAGE"));
            assertFalse(prefs.contains("installation"));
        } finally {
            device.getTargetContext().deleteSharedPreferences("test-reporting-origin");
        }
    }

    @Test public void nativeContactOmitsOptionalDetailsUnlessRequested() throws Exception {
        var minimal = MossService.contact(new Feedback("idea", "Look", "Example", "", 0).submit(null));
        assertEquals(5, minimal.length());
        assertEquals("android", minimal.getString("platform"));
        assertFalse(minimal.has("email"));
        assertFalse(minimal.has("technical"));
        var complete = MossService.contact(new Feedback("bug", "Look", "Example", "a@example.org", 14)
                .submit(null));
        var technical = complete.getJSONObject("technical");
        assertEquals(4, technical.length());
        assertEquals("a@example.org", complete.getString("email"));
        assertEquals("android", technical.getString("platform"));
        assertEquals(BuildConfig.VERSION_NAME, technical.getString("version"));
        assertEquals(14, technical.getInt("osMajor"));
        assertEquals("2d", technical.getString("mode"));
    }

    @Test public void diagnosticsUseOnlyStaticSignaturesWithoutInstallation() throws Exception {
        var counts = new java.util.HashMap<String, Integer>();
        counts.put("handled", 2);
        var batch = new Insights.Batch("0123456789abcdef0123456789abcdef", Insights.Group.RENDERER,
                counts, null, new Insights.Consent(), false);
        var body = MossService.payload(batch);
        assertEquals(9, body.length());
        assertEquals("android", body.getString("platform"));
        assertEquals("errors", body.getString("category"));
        assertEquals("renderer", body.getString("feature"));
        assertEquals("unexpected", body.getString("code"));
        assertTrue(body.getString("fingerprint").matches("[0-9a-f]{16}"));
        assertFalse(body.has("installation"));
    }

    // Exercise both build configurations in the local WebView without starting
    // the updater, changing device preferences or opening a real email draft.
    public static final class Bridge {
        private final boolean available;
        private volatile int feedbackCalls;
        private volatile int consentChanges;
        private volatile boolean diagnostics;

        Bridge(boolean available) { this.available = available; }

        @JavascriptInterface public String getState() { return "{}"; }
        @JavascriptInterface public void studioReady(double elapsedMs) {}
        @JavascriptInterface public String getSupport() {
            return "{\"available\":" + available + ",\"usage\":false,\"diagnostics\":" + diagnostics
                    + ",\"performance\":false,\"version\":\"1.0.0\",\"osMajor\":14}";
        }
        @JavascriptInterface public String setConsent(String key, boolean enabled) {
            consentChanges++;
            if ("diagnostics".equals(key)) diagnostics = enabled;
            return getSupport();
        }
        @JavascriptInterface public void feedback(String action, String kind, String subject,
                String message, String email, boolean includeDetails) {
            feedbackCalls++;
        }
    }

    @Test public void offlineBuildOffersEmailAndCopyWithoutEnablingReports() throws Exception {
        checkSupport(false);
    }

    @Test public void configuredBuildKeepsConsentIndependentAndOptional() throws Exception {
        checkSupport(true);
    }

    private void checkSupport(boolean available) throws Exception {
        var bridge = new Bridge(available);
        var loaded = new CountDownLatch(1);
        var reference = new AtomicReference<WebView>();
        device.runOnMainSync(() -> {
            var web = PetWebView.create(device.getTargetContext(), loaded::countDown, loaded::countDown);
            reference.set(web);
            float density = web.getResources().getDisplayMetrics().density;
            web.layout(0, 0, Math.round(360 * density), Math.round(640 * density));
            web.addJavascriptInterface(bridge, "MossAndroid");
            web.loadUrl(PetWebView.ORIGIN + "/studio/index.html");
        });
        WebView web = reference.get();
        try {
            assertTrue("Bundled Studio did not load", loaded.await(20, TimeUnit.SECONDS));
            assertEquals("true", evaluate(web, """
                    document.querySelector('[data-open=settings]').click();
                    document.querySelector('[data-panel=about]').click();
                    const byId = id => document.getElementById(id);
                    const visible = id => byId(id).getClientRects().length > 0;
                    const categories = ['usage', 'diagnostics', 'performance'];
                    visible('privacy') && visible('feedback') && !byId('feedback-details').checked &&
                      categories.every(id => visible(id) && !byId(id).checked) &&
                      ['subject', 'message', 'email'].every(field => !byId('feedback-' + field).value)
                    """));
            assertEquals("true", evaluate(web, "categories.every(id => byId(id).disabled === " + !available + ")"));
            assertEquals(String.valueOf(available), evaluate(web, "visible('send-feedback')"));
            assertEquals(0, bridge.consentChanges);
            if (available) {
                assertEquals("true", evaluate(web, "byId('diagnostics').click(); byId('diagnostics').checked"
                        + " && !byId('usage').checked && !byId('performance').checked"));
                assertTrue(bridge.diagnostics);
                assertEquals("true", evaluate(web, "byId('diagnostics').click(); categories.every(id => !byId(id).checked)"));
                assertFalse(bridge.diagnostics);
                assertEquals(2, bridge.consentChanges);
            } else {
                assertEquals("true", evaluate(web, "visible('email-feedback') && visible('copy-feedback')"));
                evaluate(web, "categories.forEach(id => byId(id).click())");
                assertEquals(0, bridge.consentChanges);
            }
            String action = available ? "send-feedback" : "email-feedback";
            assertEquals("true", evaluate(web, "const before = byId('feedback-status').textContent;"
                    + "byId('" + action + "').click(); visible('feedback-status')"
                    + " && byId('feedback-status').textContent.trim().length > 0"
                    + " && byId('feedback-status').textContent !== before"));
            assertEquals(0, bridge.feedbackCalls);
        } finally {
            device.runOnMainSync(web::destroy);
        }
    }

    private String evaluate(WebView web, String expression) throws InterruptedException {
        var result = new ArrayBlockingQueue<String>(1);
        device.runOnMainSync(() -> web.evaluateJavascript(expression, value -> result.offer(String.valueOf(value))));
        return result.poll(10, TimeUnit.SECONDS);
    }
}
