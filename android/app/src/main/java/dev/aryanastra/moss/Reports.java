package dev.aryanastra.moss;

import android.content.Context;
import android.content.SharedPreferences;

import org.json.JSONException;
import org.json.JSONObject;

import java.time.LocalDate;
import java.time.ZoneOffset;
import java.util.Locale;
import java.util.concurrent.Executors;
import java.util.concurrent.ScheduledFuture;
import java.util.concurrent.TimeUnit;

import static dev.aryanastra.moss.Insights.Category;

/** One consent owner per process, independent of the activity and floating pet. */
final class Reports implements Insights.Store {
    private static Reports instance;
    private final SharedPreferences preferences;
    private final java.util.concurrent.ScheduledExecutorService worker = Executors.newSingleThreadScheduledExecutor();
    final Insights insights;
    private ScheduledFuture<?> timer;
    private boolean saveFailed;

    // Called on the WebView bridge thread. Never block the UI on preference writes.
    static synchronized Reports get(Context context) {
        if (instance == null) instance = new Reports(context.getApplicationContext());
        return instance;
    }

    private Reports(Context context) {
        this(context.getSharedPreferences("privacy", Context.MODE_PRIVATE), BuildConfig.SERVICE_ORIGIN);
    }

    // The preferences file belongs exclusively to reporting. Never carry
    // opt-ins or an installation identifier over to another recipient.
    static boolean prepareDestination(SharedPreferences preferences, String origin) {
        if (origin.isEmpty()) return true; // Offline builds can still revoke previous choices.
        try {
            if (origin.equals(preferences.getString("destination", ""))) return true;
        } catch (ClassCastException invalid) { /* Reset unreadable settings. */ }
        return preferences.edit().clear().putString("destination", origin).commit();
    }

    private Reports(SharedPreferences preferences, String origin) {
        this.preferences = preferences;
        saveFailed = !prepareDestination(preferences, origin);
        insights = new Insights(this, MossService.AVAILABLE && !saveFailed);
        schedule();
    }

    @Override public boolean enabled(Category category) {
        try { return preferences.getBoolean(category.name(), false); }
        catch (ClassCastException invalid) { return false; }
    }

    @Override public boolean save(Category category, boolean on) {
        var editor = preferences.edit().putBoolean(category.name(), on);
        if (!on && category == Category.USAGE) editor.remove("installation");
        return editor.commit();
    }

    @Override public String installation() {
        try { return preferences.getString("installation", ""); }
        catch (ClassCastException invalid) { return ""; }
    }

    @Override public boolean saveInstallation(String monthly) {
        return preferences.edit().putString("installation", monthly).commit();
    }

    synchronized String state() {
        try {
            var state = new JSONObject().put("available", MossService.AVAILABLE)
                    .put("destination", BuildConfig.SERVICE_ORIGIN)
                    .put("saveFailed", saveFailed).put("version", BuildConfig.VERSION_NAME)
                    .put("osMajor", StudioSupport.osMajor());
            for (var category : Category.values())
                state.put(category.name().toLowerCase(Locale.ROOT),
                        MossService.AVAILABLE ? insights.active(category) : enabled(category));
            return state.toString();
        } catch (JSONException impossible) { throw new AssertionError(impossible); }
    }

    synchronized String setConsent(String key, boolean on) {
        if (key == null) return state();
        for (var category : Category.values()) {
            if (key.equals(category.name().toLowerCase(Locale.ROOT))) {
                saveFailed = !insights.set(category, on);
                schedule();
                break;
            }
        }
        return state();
    }

    private void schedule() {
        boolean any = false;
        for (var category : Category.values()) any |= insights.active(category);
        if (any && timer == null)
            timer = worker.scheduleWithFixedDelay(this::flush, 1, 15, TimeUnit.MINUTES);
        if (!any && timer != null) {
            timer.cancel(false);
            timer = null;
        }
    }

    synchronized void leaving() {
        if (timer != null) worker.execute(this::flush);
    }

    private void flush() {
        for (var batch : insights.take(LocalDate.now(ZoneOffset.UTC))) {
            if (!MossService.report(batch)) insights.retry(batch);
        }
    }
}
