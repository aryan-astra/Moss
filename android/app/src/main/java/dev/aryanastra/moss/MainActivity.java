package dev.aryanastra.moss;

import android.Manifest;
import android.annotation.SuppressLint;
import android.app.Activity;
import android.app.NotificationManager;
import android.content.ActivityNotFoundException;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.content.res.Configuration;
import android.graphics.Insets;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.provider.Settings;
import android.view.ViewGroup;
import android.view.WindowInsets;
import android.webkit.JavascriptInterface;
import android.webkit.WebView;
import android.widget.FrameLayout;
import android.widget.Toast;
import android.window.OnBackInvokedDispatcher;

import org.json.JSONException;
import dev.aryanastra.moss.updates.AppUpdates;

/** The playground is fully usable without any special access. */
public final class MainActivity extends Activity {
    private static final int NOTIFICATIONS = 11;
    private static final int UPDATES_ONLY = 12;
    private WebView studio;
    private AppUpdates updates;
    private PetAudio audio;
    private PetMotion motion;
    private boolean playing = true;
    private boolean ready, openUpdates;
    private volatile float statusTop;
    private boolean resumed;
    private boolean awaitOverlay;
    private boolean startOnResume;

    @Override @SuppressLint("AddJavascriptInterface")
    protected void onCreate(Bundle state) {
        super.onCreate(state);
        awaitOverlay = state != null && state.getBoolean("awaitOverlay");
        startOnResume = state != null && state.getBoolean("startOnResume");
        updates = new AppUpdates(this, this::showState);
        audio = new PetAudio(this, music -> sendToStudio("mossMusic", Boolean.toString(music)));
        motion = new PetMotion(this, (turn, shake) -> sendToStudio("mossGesture", turn + "," + shake));
        openUpdates = state == null ? AppUpdates.OPEN_UPDATES.equals(getIntent().getAction())
                : state.getBoolean("openUpdates");
        var frame = new FrameLayout(this);
        frame.setBackgroundColor(getColor(R.color.paper));
        if (Build.VERSION.SDK_INT >= 30) {
            getWindow().setDecorFitsSystemWindows(false);
            frame.setOnApplyWindowInsetsListener((v, w) -> {
                Insets safe = w.getInsets(WindowInsets.Type.systemBars()
                        | WindowInsets.Type.displayCutout() | WindowInsets.Type.ime());
                boolean portrait = getResources().getConfiguration().orientation == Configuration.ORIENTATION_PORTRAIT;
                v.setPadding(safe.left, portrait ? 0 : safe.top, safe.right, safe.bottom);
                float top = portrait ? safe.top / getResources().getDisplayMetrics().density : 0;
                if (statusTop != top) {
                    statusTop = top;
                    showState();
                }
                return WindowInsets.CONSUMED;
            });
        }
        if (Build.VERSION.SDK_INT >= 33) {
            getOnBackInvokedDispatcher().registerOnBackInvokedCallback(
                    OnBackInvokedDispatcher.PRIORITY_DEFAULT, this::back);
        }
        studio = PetWebView.create(this, () -> {
            ready = true;
            showState();
        });
        studio.setBackgroundColor(getColor(R.color.paper));
        studio.addJavascriptInterface(new StudioControls(), "MossAndroid");
        frame.addView(studio, new FrameLayout.LayoutParams(-1, -1));
        setContentView(frame);
        studio.loadUrl(PetWebView.ORIGIN + "/studio/index.html");
    }

    @Override protected void onSaveInstanceState(Bundle out) {
        super.onSaveInstanceState(out);
        out.putBoolean("awaitOverlay", awaitOverlay);
        out.putBoolean("startOnResume", startOnResume);
        out.putBoolean("openUpdates", openUpdates);
    }

    @Override protected void onNewIntent(Intent intent) {
        super.onNewIntent(intent);
        if (AppUpdates.OPEN_UPDATES.equals(intent.getAction())) {
            openUpdates = true;
            showState();
        }
    }

    @Override protected void onStart() {
        super.onStart();
        PetService.setStateListener(this::showState);
    }

    @Override protected void onResume() {
        super.onResume();
        resumed = true;
        studio.onResume();
        syncReactions();
        updates.onResume();
        showState();
        if (awaitOverlay) {
            awaitOverlay = false;
            if (Settings.canDrawOverlays(this)) startWithAccess();
            else notice("Floating mode is off. You can still play here.");
        } else if (startOnResume) {
            startOnResume = false;
            startPet();
        }
    }

    @Override protected void onPause() {
        resumed = false;
        syncReactions();
        updates.onPause();
        // pauseTimers() would also freeze the independent floating WebView.
        studio.onPause();
        super.onPause();
    }

    @Override protected void onStop() {
        PetService.setStateListener(null);
        super.onStop();
    }

    @Override protected void onDestroy() {
        audio.close();
        motion.close();
        ((ViewGroup) studio.getParent()).removeView(studio);
        studio.removeJavascriptInterface("MossAndroid");
        studio.destroy();
        studio = null;
        super.onDestroy();
    }

    // Only API 26–32 dispatch here. Newer phones use the registered callback.
    @Override @SuppressWarnings("deprecation") @SuppressLint("GestureBackNavigation")
    public void onBackPressed() { back(); }

    private void back() {
        studio.evaluateJavascript("!!(window.mossBack && window.mossBack())", handled -> {
            if (resumed && !"true".equals(handled)) finish();
        });
    }

    private void requestPet() {
        if (!resumed || awaitOverlay || startOnResume || PetService.running()) return;
        if (Settings.canDrawOverlays(this)) {
            startWithAccess();
            return;
        }
        // System Settings owns this special access. Always check again on
        // return, including on versions that show the list of all apps.
        awaitOverlay = true;
        try {
            startActivity(new Intent(Settings.ACTION_MANAGE_OVERLAY_PERMISSION,
                    Uri.parse("package:" + getPackageName())));
        } catch (ActivityNotFoundException | SecurityException unavailable) {
            awaitOverlay = false;
            notice("Open Settings and allow Moss to display over other apps.");
        }
    }

    private void startWithAccess() {
        // Notifications add a convenient Stop action. Declining them leaves
        // both Studio and floating mode available without repeated prompts.
        var local = getPreferences(MODE_PRIVATE);
        if (Build.VERSION.SDK_INT >= 33 && !local.getBoolean("askedOnce", false)
                && checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED
                && !shouldShowRequestPermissionRationale(Manifest.permission.POST_NOTIFICATIONS)) {
            local.edit().putBoolean("askedOnce", true).apply();
            requestPermissions(new String[] { Manifest.permission.POST_NOTIFICATIONS }, NOTIFICATIONS);
        } else startPet();
    }

    private void enableNotifications() {
        if (!resumed || getSystemService(NotificationManager.class).areNotificationsEnabled()) return;
        var local = getPreferences(MODE_PRIVATE);
        if (Build.VERSION.SDK_INT >= 33 && (!local.getBoolean("askedOnce", false)
                || shouldShowRequestPermissionRationale(Manifest.permission.POST_NOTIFICATIONS))) {
            local.edit().putBoolean("askedOnce", true).apply();
            requestPermissions(new String[] { Manifest.permission.POST_NOTIFICATIONS }, UPDATES_ONLY);
            return;
        }
        try {
            startActivity(new Intent(Settings.ACTION_APP_NOTIFICATION_SETTINGS)
                    .putExtra(Settings.EXTRA_APP_PACKAGE, getPackageName()));
        } catch (ActivityNotFoundException | SecurityException unavailable) {
            notice("Open Android Settings to turn on notifications for Moss.");
        }
    }

    private void openSite(String address) {
        if (!resumed) return;
        try {
            startActivity(new Intent(Intent.ACTION_VIEW, Uri.parse(address)).addCategory(Intent.CATEGORY_BROWSABLE));
        } catch (ActivityNotFoundException | SecurityException unavailable) {
            notice("A browser is needed to open this link.");
        }
    }

    @Override public void onRequestPermissionsResult(int code, String[] names, int[] results) {
        super.onRequestPermissionsResult(code, names, results);
        if (code == NOTIFICATIONS) {
            if (resumed) startPet();
            else startOnResume = true;
        }
        if (code == UPDATES_ONLY) showState();
    }

    private void startPet() {
        if (!PetService.start(this)) notice("Couldn’t start the pet. Check display over other apps.");
        showState();
    }

    private void notice(String text) {
        Toast.makeText(this, text, Toast.LENGTH_LONG).show();
    }

    private void syncReactions() {
        if (studio == null) return;
        var settings = PetSettings.read(this);
        audio.setActive(resumed && playing, settings);
        motion.setActive(resumed && playing && Settings.Global.getFloat(getContentResolver(),
                Settings.Global.ANIMATOR_DURATION_SCALE, 1f) != 0, settings);
    }

    // Only discrete changes cross the bridge. The page animates each gesture locally.
    private void sendToStudio(String method, String args) {
        if (studio != null && resumed && ready) {
            studio.evaluateJavascript("window." + method + "?.(" + args + ")", null);
        }
    }

    private String state() {
        try {
            return PetSettings.read(this).toObject()
                    .put("statusTop", statusTop)
                    .put("music", audio.music())
                    .put("notificationsEnabled", getSystemService(NotificationManager.class).areNotificationsEnabled())
                    .put("update", updates.state())
                    .put("canOverlay", Settings.canDrawOverlays(this))
                    .put("running", PetService.running()).toString();
        } catch (JSONException impossible) {
            throw new AssertionError(impossible);
        }
    }

    private void showState() {
        if (studio != null && resumed && ready) {
            studio.evaluateJavascript("window.mossStateChanged && window.mossStateChanged(" + state() + ")", null);
            if (openUpdates) {
                openUpdates = false;
                studio.evaluateJavascript("window.mossOpenUpdates && window.mossOpenUpdates()", null);
            }
        }
    }

    // Only the local, single-page Studio receives these methods. The
    // floating canvas receives frame data and has no native interface.
    private final class StudioControls {
        @JavascriptInterface public String getState() { return state(); }

        @JavascriptInterface public void openGitHub() {
            runOnUiThread(() -> openSite("https://github.com/aryan-astra/Moss"));
        }

        @JavascriptInterface public void donate() {
            runOnUiThread(() -> openSite("https://buymeacoffee.com/ryanlovescaffeine"));
        }

        @JavascriptInterface public void checkUpdate() {
            runOnUiThread(() -> { if (resumed) updates.check(); });
        }

        @JavascriptInterface public void downloadUpdate() {
            runOnUiThread(() -> { if (resumed) updates.download(); });
        }

        @JavascriptInterface public void enableNotifications() {
            runOnUiThread(MainActivity.this::enableNotifications);
        }

        @JavascriptInterface public void save(String value) {
            try {
                PetSettings.save(MainActivity.this, value);
                runOnUiThread(() -> {
                    syncReactions();
                    PetService.refresh();
                });
            } catch (JSONException invalid) {
                runOnUiThread(MainActivity.this::showState);
            }
        }

        @JavascriptInterface public void setPlaying(boolean active) {
            runOnUiThread(() -> {
                if (playing == active) return;
                playing = active;
                syncReactions();
            });
        }

        @JavascriptInterface public void playSound(String pet, String cue) {
            runOnUiThread(() -> {
                if (resumed && playing) audio.play(pet, cue);
            });
        }

        @JavascriptInterface public void pauseSounds() {
            runOnUiThread(audio::pause);
        }

        @JavascriptInterface public void start() {
            runOnUiThread(MainActivity.this::requestPet);
        }

        @JavascriptInterface public void stop() {
            runOnUiThread(() -> {
                awaitOverlay = startOnResume = false;
                PetService.stop(MainActivity.this);
            });
        }
    }
}
