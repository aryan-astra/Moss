package dev.aryanastra.moss;

import android.annotation.SuppressLint;
import android.app.AppOpsManager;
import android.app.KeyguardManager;
import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.app.Service;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.IntentFilter;
import android.content.pm.ServiceInfo;
import android.content.res.Configuration;
import android.database.ContentObserver;
import android.graphics.Color;
import android.graphics.Insets;
import android.graphics.PixelFormat;
import android.graphics.Point;
import android.graphics.Rect;
import android.graphics.Region;
import android.hardware.display.DisplayManager;
import android.os.Build;
import android.os.Handler;
import android.os.IBinder;
import android.os.Looper;
import android.os.PowerManager;
import android.os.SystemClock;
import android.provider.Settings;
import android.util.Log;
import android.view.Choreographer;
import android.view.Display;
import android.view.Gravity;
import android.view.MotionEvent;
import android.view.View;
import android.view.ViewConfiguration;
import android.view.WindowInsets;
import android.view.WindowManager;
import android.view.WindowManager.LayoutParams;
import android.view.WindowMetrics;
import android.webkit.WebView;
import android.widget.FrameLayout;

import java.lang.ref.WeakReference;
import java.util.Random;

/** One opt-in, pet-sized window. Its lifetime is independent of the studio task. */
public final class PetService extends Service implements DisplayManager.DisplayListener {
    private static final String START = "dev.aryanastra.moss.START";
    private static final String STOP = "dev.aryanastra.moss.STOP";
    private static final String CHANNEL = "floating_pet";
    private static final int NOTIFICATION = 27;
    private static volatile boolean active;
    private static Runnable stateListener;
    private static WeakReference<PetService> live = new WeakReference<>(null);

    static boolean running() { return active; }

    /** Main thread only. The studio clears its listener in onStop. */
    static void setStateListener(Runnable listener) {
        stateListener = listener;
        PetService service = live.get();
        if (service != null && service.attached) service.screenState();
    }

    /** Called by the visible studio after the user grants overlay access. */
    static boolean start(Context context) {
        if (!Settings.canDrawOverlays(context)) return false;
        try {
            return context.startForegroundService(new Intent(context, PetService.class).setAction(START)) != null;
        } catch (SecurityException | IllegalStateException denied) {
            return false;
        }
    }

    static void stop(Context context) {
        context.stopService(new Intent(context, PetService.class));
    }

    static void refresh() {
        PetService service = live.get();
        if (service != null && service.attached) {
            service.settings = PetSettings.read(service);
            service.options = service.settings.json();
            service.fit();
            service.watchReactions();
        }
    }

    private final Handler main = new Handler(Looper.getMainLooper());
    private final Roam route = new Roam(new Random());
    private PetMotion motion;
    private PetAudio audio;
    private int deviceTurn, shake, wave;
    private long reactionUntil;
    private final Choreographer clock = Choreographer.getInstance();
    private final Choreographer.FrameCallback frame = this::draw;
    private final Runnable resize = this::fit;
    private Display display;
    private WindowManager windows;
    private LayoutParams layout;
    private FrameLayout overlay;
    private WebView web;
    private Handle handle;
    private PetSettings settings;
    private String options;
    private float density;
    private int rotation, tap, insetLeft, insetTop;
    private boolean listening, attached, paused, submitting, reduced;
    private long started, lastMotion, previousFrame;
    private final ContentObserver animationScale = new ContentObserver(main) {
        @Override public void onChange(boolean selfChange) {
            if (!attached) return;
            syncMotion(SystemClock.uptimeMillis());
            watchReactions();
            wake();
        }
    };

    @Override public IBinder onBind(Intent intent) { return null; }

    @Override public int onStartCommand(Intent intent, int flags, int startId) {
        String action = intent == null ? null : intent.getAction();
        if (!START.equals(action)) {
            stopSelf();
            return START_NOT_STICKY;
        }
        try {
            if (!attached) foreground();
            if (!Settings.canDrawOverlays(this)) {
                stopSelf();
                return START_NOT_STICKY;
            }
            settings = PetSettings.read(this);
            options = settings.json();
            if (!attached) attach();
            else fit();
            screenState();
        } catch (RuntimeException failure) {
            // Permission may be revoked between checking it and adding
            // the window. Never leave an invisible foreground service.
            Log.w("Moss", "Unable to show the floating pet", failure);
            stopSelf();
        }
        return START_NOT_STICKY;
    }

    private Intent studio() {
        return new Intent(this, MainActivity.class).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK |
            Intent.FLAG_ACTIVITY_CLEAR_TOP | Intent.FLAG_ACTIVITY_SINGLE_TOP);
    }

    private void foreground() {
        NotificationManager manager = getSystemService(NotificationManager.class);
        manager.createNotificationChannel(new NotificationChannel(CHANNEL, "Floating pet",
            NotificationManager.IMPORTANCE_LOW));
        PendingIntent open = PendingIntent.getActivity(this, 0, studio(), PendingIntent.FLAG_IMMUTABLE);
        PendingIntent stop = PendingIntent.getService(this, 1,
            new Intent(this, PetService.class).setAction(STOP), PendingIntent.FLAG_IMMUTABLE);
        Notification.Builder note = new Notification.Builder(this, CHANNEL)
            .setSmallIcon(R.drawable.ic_paw).setContentTitle("Moss is floating")
            .setContentText("Drag your pet to move it. Hold to open the studio.")
            .setOngoing(true).setOnlyAlertOnce(true).setContentIntent(open)
            .addAction(new Notification.Action.Builder(null, "Stop", stop).build());
        if (Build.VERSION.SDK_INT >= 31)
            note.setForegroundServiceBehavior(Notification.FOREGROUND_SERVICE_IMMEDIATE);
        if (Build.VERSION.SDK_INT >= 34)
            startForeground(NOTIFICATION, note.build(), ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE);
        else startForeground(NOTIFICATION, note.build());
    }

    private void attach() {
        DisplayManager displays = getSystemService(DisplayManager.class);
        display = displays.getDisplay(Display.DEFAULT_DISPLAY);
        Context host = Build.VERSION.SDK_INT >= 30
            ? createDisplayContext(display).createWindowContext(LayoutParams.TYPE_APPLICATION_OVERLAY, null) : this;
        windows = host.getSystemService(WindowManager.class);
        overlay = new FrameLayout(host);
        motion = new PetMotion(this, this::react);
        audio = new PetAudio(this, music -> wake());
        web = PetWebView.create(host);
        web.setBackgroundColor(Color.TRANSPARENT);
        web.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO_HIDE_DESCENDANTS);
        overlay.addView(web);
        handle = new Handle(host);
        overlay.addView(handle);

        // No focus, outside touch subscription or full-screen surface. Until
        // the local page can paint, let taps pass through even this square.
        layout = new LayoutParams(1, 1, LayoutParams.TYPE_APPLICATION_OVERLAY,
            LayoutParams.FLAG_NOT_FOCUSABLE | LayoutParams.FLAG_NOT_TOUCH_MODAL |
            LayoutParams.FLAG_HARDWARE_ACCELERATED | LayoutParams.FLAG_NOT_TOUCHABLE,
            PixelFormat.TRANSLUCENT);
        // MotionEvent.getRawX() and the safe frame share a physical left edge in all locales.
        @SuppressLint("RtlHardcoded") int origin = Gravity.TOP | Gravity.LEFT;
        layout.gravity = origin;
        layout.alpha = 0;
        layout.setTitle("Moss pet");
        fit();
        windows.addView(overlay, layout);
        attached = true;
        live = new WeakReference<>(this);
        started = SystemClock.uptimeMillis();
        web.loadUrl(PetWebView.ORIGIN + "/float/index.html");
        displays.registerDisplayListener(this, main);
        getSystemService(AppOpsManager.class).startWatchingMode(AppOpsManager.OPSTR_SYSTEM_ALERT_WINDOW,
            getPackageName(), permission);
        IntentFilter filter = new IntentFilter(Intent.ACTION_SCREEN_OFF);
        filter.addAction(Intent.ACTION_SCREEN_ON);
        filter.addAction(Intent.ACTION_USER_PRESENT);
        if (Build.VERSION.SDK_INT >= 33) registerReceiver(screen, filter, Context.RECEIVER_NOT_EXPORTED);
        else registerReceiver(screen, filter);
        getContentResolver().registerContentObserver(
                Settings.Global.getUriFor(Settings.Global.ANIMATOR_DURATION_SCALE), false, animationScale);
        listening = true;
        if (Build.VERSION.SDK_INT < 30) main.post(resize);
    }

    @SuppressWarnings("deprecation")
    private void fit() {
        if (overlay == null) return;
        int w, h;
        if (Build.VERSION.SDK_INT >= 30) {
            WindowMetrics metrics = windows.getCurrentWindowMetrics();
            Rect screen = metrics.getBounds();
            int types = WindowInsets.Type.systemBars() | WindowInsets.Type.displayCutout();
            Insets insets = metrics.getWindowInsets().getInsetsIgnoringVisibility(types);
            // x/y are offsets from the fitted frame, not the physical display.
            layout.setFitInsetsTypes(types);
            layout.setFitInsetsIgnoringVisibility(true);
            w = screen.width() - insets.left - insets.right;
            h = screen.height() - insets.top - insets.bottom;
            insetLeft = insets.left;
            insetTop = insets.top;
        } else {
            Point usable = new Point();
            display.getSize(usable);
            Rect visible = new Rect();
            if (attached) overlay.getWindowVisibleDisplayFrame(visible);
            w = visible.isEmpty() ? usable.x : Math.min(usable.x, visible.width());
            h = visible.isEmpty() ? usable.y : Math.min(usable.y, visible.height());
            insetLeft = visible.left;
            insetTop = visible.top;
        }
        long now = SystemClock.uptimeMillis();
        density = overlay.getResources().getDisplayMetrics().density;
        rotation = display.getRotation();
        int side = Math.min(Math.min(w, h), Math.round(settings.size * 1.55f * density));
        layout.width = layout.height = Math.max(1, side);
        handle.cancel();
        route.fit((w - side) / density, (h - side) / density, now);
        syncMotion(now);
        position(true);
        if (attached) wake();
    }

    private void syncMotion(long now) {
        // Respect the device's Remove animations setting without changing
        // the user's saved Moss options. Manual dragging remains available.
        reduced = settings.reducedMotion || Settings.Global.getFloat(getContentResolver(),
                Settings.Global.ANIMATOR_DURATION_SCALE, 1f) == 0;
        route.enable(settings.roam && !reduced && !paused, now);
    }

    private void position(boolean force) {
        int x = (int) Math.round(route.x() * density);
        int y = (int) Math.round(route.y() * density);
        if (!force && layout.x == x && layout.y == y) return;
        layout.x = x;
        layout.y = y;
        if (attached) {
            try {
                windows.updateViewLayout(overlay, layout);
            } catch (SecurityException | IllegalArgumentException | WindowManager.BadTokenException denied) {
                stopSelf();
            }
        }
    }

    @Override public void onConfigurationChanged(Configuration config) {
        super.onConfigurationChanged(config);
        if (attached) refit();
    }

    @Override public void onDisplayChanged(int id) {
        // A 180° turn can leave the Configuration unchanged.
        if (attached && id == display.getDisplayId() && rotation != display.getRotation()) refit();
    }

    @Override public void onDisplayAdded(int id) {}

    @Override public void onDisplayRemoved(int id) {
        if (display.getDisplayId() == id) stopSelf();
    }

    private void refit() {
        main.removeCallbacks(resize);
        main.post(resize);
        // Some devices publish the rotated bar insets one pass later.
        main.postDelayed(resize, 120);
    }

    private final AppOpsManager.OnOpChangedListener permission = (op, name) ->
        main.post(() -> {
            if (attached && !Settings.canDrawOverlays(this)) stopSelf();
        });

    private final BroadcastReceiver screen = new BroadcastReceiver() {
        @Override public void onReceive(Context context, Intent intent) {
            if (attached) screenState();
        }
    };

    private void screenState() {
        // Studio already renders the selected pet. Keep the service alive
        // without drawing a second copy over its controls, even in split view.
        boolean off = (active && stateListener != null)
            || !getSystemService(PowerManager.class).isInteractive()
            || getSystemService(KeyguardManager.class).isKeyguardLocked();
        if (off && !paused) {
            paused = true;
            handle.cancel();
            route.enable(false, SystemClock.uptimeMillis());
            clock.removeFrameCallback(frame);
            sendFrame(SystemClock.uptimeMillis());
            overlay.setVisibility(View.INVISIBLE);
            web.onPause();
        } else if (!off) {
            if (paused) {
                paused = false;
                overlay.setVisibility(View.VISIBLE);
                web.onResume();
                started = SystemClock.uptimeMillis();
                fit();
            }
            wake();
        }
        watchReactions();
    }

    private void watchReactions() {
        boolean visible = active && attached && !paused;
        motion.setActive(visible && !reduced, settings);
        audio.setActive(visible, settings);
    }

    private void react(int turn, int force) {
        if (!attached || paused || reduced || handle.down) return;
        if (force != 0) {
            shake = (Math.abs(shake) + 1) * force;
            reactionUntil = SystemClock.uptimeMillis() + (force < 0 ? 2500 : 600);
            route.restUntil(reactionUntil);
        } else {
            deviceTurn = (Math.abs(deviceTurn) + 1) * turn;
        }
        wake();
    }

    private void wake() {
        lastMotion = SystemClock.uptimeMillis();
        clock.removeFrameCallback(frame);
        if (!paused && attached) clock.postFrameCallback(frame);
    }

    private void draw(long frameTimeNanos) {
        if (!attached || paused) return;
        // Move the window and sample the gait on the same display beat.
        // A fast panel needn't send the WebView more than about 60 poses/s.
        if (frameTimeNanos - previousFrame < 15_500_000L) {
            clock.postFrameCallback(frame);
            return;
        }
        previousFrame = frameTimeNanos;
        long now = SystemClock.uptimeMillis();
        if (!active && now - started > 12000) {
            stopSelf();
            return;
        }
        if (active) route.advance(now);
        position(false);
        boolean sent = !submitting;
        if (sent) sendFrame(now);
        if (route.walking() || handle.dragging) lastMotion = now;
        long idle = now - lastMotion;
        // In reduced motion the last pose is static. Input, configuration
        // changes and screen events wake us without an idle polling loop.
        if (sent && active && reduced && !handle.dragging) {
            if (idle < 1300) clock.postFrameCallbackDelayed(frame, 1300 - idle);
            return;
        }
        if (!active) clock.postFrameCallbackDelayed(frame, 50);
        else if (idle < 1300 || now < reactionUntil) clock.postFrameCallback(frame);
        else if (audio.music()) clock.postFrameCallbackDelayed(frame, 33);
        else clock.postFrameCallbackDelayed(frame, idle > 17000 ? 490 : 90);
    }

    private void sendFrame(long now) {
        double x = (insetLeft + layout.x + layout.width * .5) / density;
        double y = (insetTop + layout.y + layout.height * .8) / density;
        String js = "window.mossFrame && (window.mossFrame(Object.assign(" + options
            + ",{x:" + x + ",y:" + y + ",vx:" + route.vx() + ",vy:" + route.vy()
            + ",time:" + now * .001 + ",rotation:" + rotation + ",dragging:" + handle.dragging
            + ",deviceTurn:" + deviceTurn + ",tap:" + tap + ",paused:" + paused
            + ",shake:" + shake + ",wave:" + wave + ",music:" + audio.music()
            + ",reducedMotion:" + reduced + "})),true)";
        submitting = true;
        web.evaluateJavascript(js, result -> {
            submitting = false;
            if (attached && !active && !paused && "true".equals(result)) {
                layout.flags &= ~LayoutParams.FLAG_NOT_TOUCHABLE;
                layout.alpha = 1;
                active = true;
                screenState();
                position(true);
                announce();
            }
        });
    }

    private void announce() {
        if (stateListener != null) stateListener.run();
    }

    @Override public void onDestroy() {
        live.clear();
        if (active && !paused) {
            paused = true;
            sendFrame(SystemClock.uptimeMillis());
        }
        active = false;
        if (motion != null) motion.close();
        if (audio != null) audio.close();
        clock.removeFrameCallback(frame);
        main.removeCallbacksAndMessages(null);
        if (listening) {
            unregisterReceiver(screen);
            getContentResolver().unregisterContentObserver(animationScale);
        }
        getSystemService(DisplayManager.class).unregisterDisplayListener(this);
        getSystemService(AppOpsManager.class).stopWatchingMode(permission);
        if (attached) {
            attached = false;
            windows.removeViewImmediate(overlay);
        }
        if (web != null) {
            overlay.removeView(web);
            web.destroy();
        }
        overlay = null;
        stopForeground(STOP_FOREGROUND_REMOVE);
        announce();
        super.onDestroy();
    }

    /** Raw coordinates remain stable as the window follows the finger. */
    private final class Handle extends View {
        private final int slop;
        private long previousTap;
        private float downX, downY;
        private double left, top;
        private boolean down, dragging, opened;
        private final Runnable longPress = () -> {
            if (down && !dragging) opened = performLongClick();
        };

        Handle(Context context) {
            super(context);
            slop = ViewConfiguration.get(context).getScaledTouchSlop();
            setContentDescription("Moss pet. Tap to pet, double tap to wave, drag to move, hold to open studio.");
            setClickable(true);
            setOnLongClickListener(v -> {
                startActivity(studio());
                return true;
            });
        }

        @Override protected void onSizeChanged(int width, int height, int oldWidth, int oldHeight) {
            super.onSizeChanged(width, height, oldWidth, oldHeight);
            if (Build.VERSION.SDK_INT < 33 || getRootSurfaceControl() == null) return;
            // Do not claim the transparent margin reserved for tail swings.
            // Keep at least a 48dp touch target even for the smallest pet.
            int edge = Math.max(0, Math.min(Math.round(width * .15f),
                    (width - Math.round(48 * density)) / 2));
            getRootSurfaceControl().setTouchableRegion(
                    new Region(edge, edge, width - edge, height - edge));
        }

        @Override public boolean performClick() {
            super.performClick();
            long now = SystemClock.uptimeMillis();
            if (!reduced && previousTap != 0 && now - previousTap <= ViewConfiguration.getDoubleTapTimeout()) {
                ++wave;
                previousTap = 0;
                reactionUntil = now + 1450;
                audio.play(settings.pet, "wave");
            } else {
                ++tap;
                previousTap = now;
                audio.play(settings.pet, "pat");
            }
            wake();
            return true;
        }

        @Override public boolean onTouchEvent(MotionEvent event) {
            long now = SystemClock.uptimeMillis();
            switch (event.getActionMasked()) {
                case MotionEvent.ACTION_DOWN:
                    down = true;
                    opened = dragging = false;
                    downX = event.getRawX();
                    downY = event.getRawY();
                    left = route.x();
                    top = route.y();
                    route.hold(now);
                    main.postDelayed(longPress, ViewConfiguration.getLongPressTimeout());
                    wake();
                    break;
                case MotionEvent.ACTION_MOVE:
                case MotionEvent.ACTION_UP:
                    if (!down) break;
                    float dx = event.getRawX() - downX, dy = event.getRawY() - downY;
                    if (!opened && (dragging || dx * dx + dy * dy > slop * slop)) {
                        boolean starting = !dragging;
                        dragging = true;
                        main.removeCallbacks(longPress);
                        route.dragTo(left + dx / density, top + dy / density, now);
                        position(false);
                        if (starting) {
                            previousTap = 0;
                            audio.play(settings.pet, "both");
                            if (!submitting) sendFrame(now);
                        }
                    }
                    if (event.getActionMasked() == MotionEvent.ACTION_UP) {
                        if (!dragging && !opened) performClick();
                        cancel();
                    }
                    break;
                case MotionEvent.ACTION_POINTER_DOWN:
                case MotionEvent.ACTION_CANCEL:
                    cancel();
                    break;
            }
            return true;
        }

        void cancel() {
            if (!down) return;
            main.removeCallbacks(longPress);
            down = dragging = false;
            route.release(SystemClock.uptimeMillis());
            wake();
        }
    }
}
