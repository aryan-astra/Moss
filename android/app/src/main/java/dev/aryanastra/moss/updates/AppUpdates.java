package dev.aryanastra.moss.updates;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.ActivityNotFoundException;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.content.pm.PackageInstaller;
import android.net.Uri;
import android.os.Handler;
import android.os.Looper;
import android.provider.Settings;

import org.json.JSONException;
import org.json.JSONObject;

import java.io.FileOutputStream;
import java.io.IOException;
import java.lang.ref.WeakReference;
import java.net.URL;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;

/** Only the visible Studio may request a download or open system UI. */
public final class AppUpdates {
    public static final String OPEN_UPDATES = "dev.aryanastra.moss.OPEN_UPDATES";
    static final ExecutorService IO = Executors.newSingleThreadExecutor();
    static final Handler MAIN = new Handler(Looper.getMainLooper());

    private record State(String status, String message, Release release, int progress) {
        boolean busy() {
            return status.equals("checking") || status.equals("downloading") || status.equals("installing");
        }
    }

    // Keep a transfer across Activity changes. getState() runs on the
    // WebView bridge thread and reads a single immutable snapshot.
    private static volatile State state;
    private static WeakReference<AppUpdates> visible = new WeakReference<>(null);
    private static Intent confirmation;
    private final Activity host;
    private final Runnable changed;
    private final String version;
    private boolean awaitingAccess;

    public AppUpdates(Activity host, Runnable changed) {
        this.host = host;
        this.changed = changed;
        var installed = ApkInstaller.installed(host);
        version = installed.versionName;
        if (state == null) {
            state = new State("idle", "", null, 0);
            String cached = storage(host).getString("descriptor", null);
            if (cached != null) {
                try {
                    state = result(host, Release.parse(cached), ApkInstaller.code(installed));
                } catch (JSONException | IllegalArgumentException invalid) {
                    storage(host).edit().remove("descriptor").remove("attempt").apply();
                }
            }
        }
        UpdateJob.schedule(host);
    }

    static SharedPreferences storage(Context context) {
        return context.getSharedPreferences("moss_updates", Context.MODE_PRIVATE);
    }

    public JSONObject state() throws JSONException {
        State view = state;
        Release offer = view.release;
        return new JSONObject().put("currentVersion", version).put("status", view.status)
                .put("message", view.message).put("available", offer != null)
                .put("versionName", offer == null ? "" : offer.name)
                .put("sizeBytes", offer == null ? 0 : offer.bytes).put("progress", view.progress);
    }

    private static void publish(State next) {
        state = next;
        var ui = visible.get();
        if (ui != null) ui.changed.run();
    }

    public void onResume() {
        visible = new WeakReference<>(this);
        if (confirmation != null) {
            showConfirmation();
        } else if (awaitingAccess) {
            awaitingAccess = false;
            if (host.getPackageManager().canRequestPackageInstalls()) install();
            else ready("Install permission is off. Tap Install to try again.");
        } else if (due(host)) {
            check(false);
        } else if (state.release != null && !state.busy()) {
            UpdateJob.notifyAvailable(host, state.release);
        }
    }

    public void onPause() {
        if (visible.get() == this) visible.clear();
    }

    static boolean idle() {
        return state == null || !state.busy();
    }

    static boolean due(Context app) {
        if (!idle()) return false;
        long age = System.currentTimeMillis() - storage(app).getLong("attempt", 0);
        return age < 0 || age >= TimeUnit.HOURS.toMillis(12);
    }

    static void attempted(Context app) {
        storage(app).edit().putLong("attempt", System.currentTimeMillis()).apply();
    }

    public void check() {
        if (visible.get() == this && !state.busy()) check(true);
    }

    private void check(boolean manual) {
        State before = state;
        Context app = host.getApplicationContext();
        attempted(app);
        publish(new State("checking", "Checking GitHub…", before.release, 0));
        IO.execute(() -> {
            try {
                String text = GitHub.descriptor(URL::openConnection);
                Release release = Release.parse(text);
                MAIN.post(() -> checked(app, text, release));
            } catch (IOException | JSONException | RuntimeException failure) {
                MAIN.post(() -> publish(manual
                        ? new State("error", "Couldn’t check for updates. Try again later.", before.release, 0)
                        : before));
            }
        });
    }

    static void checked(Context app, String descriptor, Release release) {
        storage(app).edit().putString("descriptor", descriptor).apply();
        State next = result(app, release, ApkInstaller.code(ApkInstaller.installed(app)));
        publish(next);
        if (next.release != null) UpdateJob.notifyAvailable(app, next.release);
        else UpdateJob.dismiss(app);
    }

    private static State result(Context app, Release release, long installedCode) {
        if (release.code <= installedCode)
            return new State("current", "You have the latest version.", null, 0);
        // A visit to system Settings may recreate the app. The private
        // cache is only a hint. Recheck the file before session commit.
        if (release.sha256.equals(storage(app).getString("downloaded", ""))
                && ApkInstaller.file(app).length() == release.bytes)
            return new State("ready", "Tap Install to continue.", release, 100);
        return new State("available", "Moss " + release.name + " is available.", release, 0);
    }

    public void download() {
        if (visible.get() != this || state.busy() || state.release == null) return;
        if (state.status.equals("ready")) {
            requestInstall();
            return;
        }
        Context app = host.getApplicationContext();
        Release release = state.release;
        storage(app).edit().remove("downloaded").apply();
        UpdateJob.dismiss(app);
        publish(new State("downloading", "Downloading from GitHub…", release, 0));
        IO.execute(() -> {
            var file = ApkInstaller.file(app);
            try {
                try (var out = new FileOutputStream(file)) {
                    GitHub.download(release, out, percent -> MAIN.post(() ->
                            publish(new State("downloading", percent < 100 ? "Downloading…" : "Verifying…",
                                    release, percent))));
                }
                ApkInstaller.verify(app, release);
                storage(app).edit().putString("downloaded", release.sha256).apply();
                MAIN.post(() -> {
                    ready("Verified. Tap Install to continue.");
                    var ui = visible.get();
                    if (ui != null) ui.requestInstall();
                });
            } catch (IOException | RuntimeException failure) {
                file.delete();
                MAIN.post(() -> publish(new State("error",
                        "Couldn’t download or verify this update. Check for updates and try again.", release, 0)));
            }
        });
    }

    private static void ready(String message) {
        publish(new State("ready", message, state.release, 100));
    }

    private void requestInstall() {
        if (host.getPackageManager().canRequestPackageInstalls()) {
            install();
            return;
        }
        new AlertDialog.Builder(host).setTitle("Allow Moss to install updates?")
                .setMessage("In Android Settings, allow installs from Moss. Android will ask you to confirm the update.")
                .setNegativeButton("Not now", null)
                .setPositiveButton("Open Settings", (dialog, which) -> {
                    try {
                        awaitingAccess = true;
                        host.startActivity(new Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES,
                                Uri.parse("package:" + host.getPackageName())));
                    } catch (ActivityNotFoundException | SecurityException unavailable) {
                        awaitingAccess = false;
                        ready("In Settings, open Install unknown apps and choose Moss.");
                    }
                }).show();
    }

    private void install() {
        Release release = state.release;
        if (release == null || !state.status.equals("ready")) return;
        Context app = host.getApplicationContext();
        publish(new State("installing", "Waiting for Android…", release, 100));
        IO.execute(() -> {
            try {
                ApkInstaller.install(app, release);
            } catch (IOException | RuntimeException failure) {
                storage(app).edit().remove("downloaded").apply();
                MAIN.post(() -> publish(new State("error",
                        "Couldn’t prepare this update. Check storage and download again.", release, 0)));
            }
        });
    }

    static void confirm(Context app, Intent intent) {
        confirmation = intent;
        var ui = visible.get();
        if (ui != null) ui.showConfirmation();
        else UpdateJob.notifyConfirmation(app);
    }

    private void showConfirmation() {
        Intent intent = confirmation;
        confirmation = null;
        try {
            host.startActivity(intent);
        } catch (ActivityNotFoundException | SecurityException unavailable) {
            ready("Couldn’t open Android’s installer. Tap Install to try again.");
        }
    }

    static void finished(Context app, int result) {
        confirmation = null;
        if (result == PackageInstaller.STATUS_SUCCESS) {
            storage(app).edit().remove("downloaded").apply();
            ApkInstaller.file(app).delete();
            UpdateJob.dismiss(app);
            publish(new State("current", "Moss was updated.", null, 0));
        } else if (state != null && state.release != null) {
            ready(result == PackageInstaller.STATUS_FAILURE_ABORTED
                    ? "Installation cancelled." : "Android couldn’t install this update.");
        }
    }
}
