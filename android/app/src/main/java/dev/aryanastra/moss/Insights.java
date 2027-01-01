package dev.aryanastra.moss;

import java.time.LocalDate;
import java.time.YearMonth;
import java.util.ArrayList;
import java.util.EnumMap;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import java.util.UUID;

/** Only these groups and counters can reach the reporting endpoint. */
final class Insights {
    enum Category { USAGE, DIAGNOSTICS, PERFORMANCE }

    enum Group {
        USAGE(Category.USAGE, "usage", null, null),
        PERFORMANCE(Category.PERFORMANCE, "performance", null, null),
        OVERLAY(Category.DIAGNOSTICS, "errors", "app", "state"),
        RENDERER(Category.DIAGNOSTICS, "errors", "renderer", "unexpected"),
        SETTINGS(Category.DIAGNOSTICS, "errors", "storage", "argument");

        final Category category;
        final String wire, feature, code;

        Group(Category category, String wire, String feature, String code) {
            this.category = category;
            this.wire = wire;
            this.feature = feature;
            this.code = code;
        }
    }

    interface Store {
        boolean enabled(Category category);
        // Withdrawing usage must also erase its installation ID.
        boolean save(Category category, boolean enabled);
        String installation();
        boolean saveInstallation(String monthly);
    }

    // Consent has identity so an old request cannot resume after re-enabling.
    static final class Consent {
        private volatile boolean revoked;
        private Runnable disconnect;

        boolean active() { return !revoked; }

        synchronized boolean attach(Runnable cancel) {
            if (revoked) return false;
            disconnect = cancel;
            return true;
        }

        synchronized void detach() { disconnect = null; }

        synchronized void revoke() {
            revoked = true;
            if (disconnect != null) disconnect.run();
            disconnect = null;
        }
    }

    record Batch(String id, Group group, Map<String, Integer> counts, String installation,
                 Consent consent, boolean retried) {}

    private final Store store;
    private final boolean available;
    private final Map<Category, Consent> enabled = new EnumMap<>(Category.class);
    private final Map<Group, Map<String, Integer>> counts = new EnumMap<>(Group.class);
    private final List<Batch> retry = new ArrayList<>();
    private LocalDate day;

    Insights(Store store, boolean available) {
        this.store = store;
        this.available = available;
        for (Category category : Category.values()) {
            if (available && store.enabled(category)) enabled.put(category, new Consent());
        }
    }

    synchronized boolean active(Category category) { return enabled.containsKey(category); }

    synchronized boolean set(Category category, boolean on) {
        if (on && !available) return false;
        if (!on) {
            Consent previous = enabled.remove(category);
            if (previous != null) previous.revoke();
            counts.keySet().removeIf(group -> group.category == category);
            retry.removeIf(batch -> batch.group.category == category);
        }
        if (!store.save(category, on)) return false;
        if (on && !active(category)) {
            enabled.put(category, new Consent());
            if (category == Category.USAGE) add(Group.USAGE, "active");
        }
        return true;
    }

    synchronized void studioReady(double elapsedMs) {
        if (active(Category.USAGE)) {
            add(Group.USAGE, "active");
            add(Group.USAGE, "launch");
            add(Group.USAGE, "studio_open");
        }
        if (active(Category.PERFORMANCE) && Double.isFinite(elapsedMs) && elapsedMs >= 0) {
            String range = elapsedMs <= 16 ? "le_16ms" : elapsedMs <= 33 ? "le_33ms" :
                    elapsedMs <= 100 ? "le_100ms" : elapsedMs <= 500 ? "le_500ms" :
                    elapsedMs <= 2000 ? "le_2000ms" : "gt_2000ms";
            add(Group.PERFORMANCE, "studio_open_" + range);
        }
    }

    synchronized void companionChanged() {
        if (active(Category.USAGE)) add(Group.USAGE, "companion_change");
    }

    synchronized void yarnThrown() {
        if (!active(Category.USAGE)) return;
        add(Group.USAGE, "toy_start");
        add(Group.USAGE, "toy_yarn");
    }

    synchronized void handled(Group group) {
        if (group.category == Category.DIAGNOSTICS && active(Category.DIAGNOSTICS)) add(group, "handled");
    }

    private void add(Group group, String key) {
        counts.computeIfAbsent(group, ignored -> new HashMap<>())
                .merge(key, 1, (current, delta) -> Math.min(1_000_000, current + delta));
    }

    private static String id() { return UUID.randomUUID().toString().replace("-", ""); }

    private String installation(LocalDate today) {
        String prefix = YearMonth.from(today) + ":";
        String value = store.installation();
        if (value.startsWith(prefix) && value.substring(prefix.length()).matches("[0-9a-f]{32}"))
            return value.substring(prefix.length());
        String next = id();
        return store.saveInstallation(prefix + next) ? next : null;
    }

    // Network I/O stays outside the lock. Keep only one retry, in memory, on the same UTC day.
    synchronized List<Batch> take(LocalDate today) {
        var batches = new ArrayList<Batch>();
        if (today.equals(day)) batches.addAll(retry);
        retry.clear();
        day = today;
        for (var entry : counts.entrySet()) {
            Group group = entry.getKey();
            String installation = null;
            if (group == Group.USAGE) {
                installation = installation(today);
                if (installation == null) continue;
                entry.getValue().put("active", 1);
            }
            batches.add(new Batch(id(), group, entry.getValue(), installation, enabled.get(group.category), false));
        }
        counts.clear();
        return batches;
    }

    synchronized void retry(Batch batch) {
        if (!batch.retried && batch.consent.active())
            retry.add(new Batch(batch.id, batch.group, batch.counts, batch.installation, batch.consent, true));
    }
}
