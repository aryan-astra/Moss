package dev.aryanastra.moss;

import org.junit.Test;

import java.time.LocalDate;
import java.util.EnumSet;
import java.util.concurrent.atomic.AtomicBoolean;

import static dev.aryanastra.moss.Insights.Category.*;
import static org.junit.Assert.*;

public class SupportTest {
    private static final LocalDate TODAY = LocalDate.of(2026, 12, 31);

    private static final class Memory implements Insights.Store {
        final EnumSet<Insights.Category> enabled = EnumSet.noneOf(Insights.Category.class);
        String monthly = "";
        boolean writable = true;

        @Override public boolean enabled(Insights.Category category) { return enabled.contains(category); }
        @Override public boolean save(Insights.Category category, boolean on) {
            if (!writable) return false;
            if (on) enabled.add(category);
            else enabled.remove(category);
            if (!on && category == USAGE) monthly = "";
            return true;
        }
        @Override public String installation() { return monthly; }
        @Override public boolean saveInstallation(String value) {
            if (!writable) return false;
            monthly = value;
            return true;
        }
    }

    @Test public void contactRetriesPreserveOnlyTheSameDraft() {
        var draft = new Feedback("bug", "  Sound  ", "  First line\nSecond 🐾  ", "a+b@example.com", 0);
        assertEquals("Sound", draft.subject());
        assertEquals("First line\nSecond 🐾\n\nReply to a+b@example.com", draft.body("1.0.0"));
        var first = draft.submit(null);
        assertTrue(first.id().matches("[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}"));
        assertSame(first, draft.submit(first));
        var technical = new Feedback(draft.kind(), draft.subject(), draft.message(), draft.email(), 14);
        assertNotEquals(first.id(), technical.submit(first).id());
        assertTrue(technical.body("1.0.0").endsWith("Moss 1.0.0 · Android 14 · 2D"));
        assertEquals("Hello", new Feedback("idea", "App", "Hello", "", 0).body("1.0.0"));
    }

    @Test public void invalidContactsNeverReachTransport() {
        for (var value : new String[]{"", " \n ", "\u00a0", "\u0001", "\ud800", "x".repeat(4001)})
            assertThrows(IllegalArgumentException.class, () -> new Feedback("bug", "x", value, "", 0));
        for (var value : new String[]{"x\nBcc: abc", "x\u2028x", "x".repeat(121)})
            assertThrows(IllegalArgumentException.class, () -> new Feedback("bug", value, "x", "", 0));
        for (var value : new String[]{"bad@", "a@b", "a@b.1", "a@b-.com", "a..b@c.de", "a@b.c\nCc: abc"})
            assertThrows(IllegalArgumentException.class, () -> new Feedback("bug", "x", "x", value, 0));
        assertThrows(IllegalArgumentException.class, () -> new Feedback("other2", "x", "x", "", 0));
    }

    @Test public void optInRequiresAnOriginAndDurableConsent() {
        var memory = new Memory();
        var reports = new Insights(memory, true);
        reports.studioReady(12);
        reports.yarnThrown();
        reports.handled(Insights.Group.SETTINGS);
        assertTrue(reports.take(TODAY).isEmpty());
        assertEquals("", memory.monthly);
        memory.writable = false;
        assertFalse(reports.set(USAGE, true));
        assertFalse(reports.active(USAGE));
        memory.writable = true;
        memory.save(USAGE, true);
        var offline = new Insights(memory, false);
        assertFalse(offline.set(DIAGNOSTICS, true));
        offline.studioReady(200);
        assertTrue(offline.take(TODAY).isEmpty());
        assertTrue(offline.set(USAGE, false));
        assertFalse(memory.enabled(USAGE));
    }

    @Test public void categoriesAreIndependentAndDoNotShareIdentifiers() {
        var memory = new Memory();
        var reports = new Insights(memory, true);
        reports.set(PERFORMANCE, true);
        reports.studioReady(Double.NaN);
        reports.studioReady(500);
        reports.handled(Insights.Group.RENDERER);
        var first = reports.take(TODAY);
        assertEquals(1, first.size());
        assertEquals(Integer.valueOf(1), first.get(0).counts().get("studio_open_le_500ms"));
        assertNull(first.get(0).installation());
        reports.set(DIAGNOSTICS, true);
        reports.handled(Insights.Group.RENDERER);
        reports.handled(Insights.Group.RENDERER);
        var error = reports.take(TODAY).get(0);
        assertEquals(Insights.Group.RENDERER, error.group());
        assertEquals(Integer.valueOf(2), error.counts().get("handled"));
        assertNull(error.installation());
        assertEquals("", memory.monthly);
    }

    @Test public void usageRotatesMonthlyAndRevocationCancelsPendingWork() {
        var memory = new Memory();
        var reports = new Insights(memory, true);
        reports.set(USAGE, true);
        reports.studioReady(10);
        reports.companionChanged();
        reports.yarnThrown();
        var usage = reports.take(TODAY.minusDays(1)).get(0);
        assertTrue(usage.installation().matches("[0-9a-f]{32}"));
        assertEquals(Integer.valueOf(1), usage.counts().get("companion_change"));
        assertEquals(Integer.valueOf(1), usage.counts().get("toy_yarn"));
        assertEquals(Integer.valueOf(1), usage.counts().get("active"));
        var reopened = new Insights(memory, true);
        reopened.studioReady(0);
        assertEquals(usage.installation(), reopened.take(TODAY).get(0).installation());
        reopened.studioReady(0);
        var next = reopened.take(TODAY.plusDays(1)).get(0);
        assertNotEquals(usage.installation(), next.installation());
        var cancelled = new AtomicBoolean();
        assertTrue(next.consent().attach(() -> cancelled.set(true)));
        reopened.retry(next);
        reopened.yarnThrown();
        reopened.set(USAGE, false);
        assertTrue(cancelled.get());
        assertFalse(next.consent().active());
        assertEquals("", memory.monthly);
        assertTrue(reopened.take(TODAY.plusDays(1)).isEmpty());
        reopened.set(USAGE, true);
        assertFalse(next.consent().attach(() -> fail("revoked request")));
        assertNotEquals(next.installation(), reopened.take(TODAY.plusDays(1)).get(0).installation());
    }

    @Test public void retryIsBoundedAndStopsAtUtcMidnight() {
        var reports = new Insights(new Memory(), true);
        reports.set(USAGE, true);
        var first = reports.take(TODAY).get(0);
        reports.retry(first);
        var retry = reports.take(TODAY).get(0);
        assertEquals(first.id(), retry.id());
        reports.retry(retry);
        assertTrue(reports.take(TODAY).isEmpty());
        reports.yarnThrown();
        reports.retry(reports.take(TODAY).get(0));
        assertTrue(reports.take(TODAY.plusDays(1)).isEmpty());
    }
}
