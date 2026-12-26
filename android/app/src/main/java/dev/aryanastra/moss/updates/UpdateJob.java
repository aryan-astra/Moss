package dev.aryanastra.moss.updates;

import android.Manifest;
import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.app.job.JobInfo;
import android.app.job.JobParameters;
import android.app.job.JobScheduler;
import android.app.job.JobService;
import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.os.Build;

import org.json.JSONException;

import java.io.IOException;
import java.net.URL;
import java.util.concurrent.Future;
import java.util.concurrent.TimeUnit;

import dev.aryanastra.moss.MainActivity;
import dev.aryanastra.moss.R;

/** A periodic metadata check. This job cannot initiate an APK transfer. */
public final class UpdateJob extends JobService {
    private static final int JOB = 41, NOTICE = 42;
    private static final String CHANNEL = "moss_updates";
    private JobParameters active;
    private Future<?> work;

    static void schedule(Context app) {
        JobScheduler jobs = app.getSystemService(JobScheduler.class);
        try {
            if (jobs.getPendingJob(JOB) == null) {
                jobs.schedule(new JobInfo.Builder(JOB, new ComponentName(app, UpdateJob.class))
                        .setRequiredNetworkType(JobInfo.NETWORK_TYPE_ANY)
                        .setRequiresBatteryNotLow(true)
                        .setPeriodic(TimeUnit.DAYS.toMillis(1))
                        .build());
            }
        } catch (SecurityException | IllegalStateException unavailable) {
            // The foreground check and manual button remain available.
        }
    }

    @Override public boolean onStartJob(JobParameters params) {
        if (!AppUpdates.due(this)) return false;
        AppUpdates.attempted(this);
        active = params;
        GitHub.Network network = URL::openConnection;
        if (Build.VERSION.SDK_INT >= 28 && params.getNetwork() != null)
            network = params.getNetwork()::openConnection;
        GitHub.Network selected = network;
        work = AppUpdates.IO.submit(() -> {
            try {
                String text = GitHub.descriptor(selected);
                Release release = Release.parse(text);
                AppUpdates.MAIN.post(() -> {
                    if (active == params && AppUpdates.idle()) AppUpdates.checked(this, text, release);
                });
            } catch (IOException | JSONException | RuntimeException unavailable) {
                // Offline, incomplete or unavailable releases wait until the next check.
            } finally {
                AppUpdates.MAIN.post(() -> {
                    if (active == params) {
                        active = null;
                        work = null;
                        jobFinished(params, false);
                    }
                });
            }
        });
        return true;
    }

    @Override public boolean onStopJob(JobParameters params) {
        active = null;
        if (work != null) work.cancel(true);
        work = null;
        return false;
    }

    static void notifyAvailable(Context app, Release offer) {
        var local = AppUpdates.storage(app);
        if (offer.code <= local.getInt("notified", 0)) return;
        if (post(app, "Moss " + offer.name + " is available", "Open Studio to download the update."))
            local.edit().putInt("notified", offer.code).apply();
    }

    static void notifyConfirmation(Context app) {
        post(app, "Update ready to install", "Open Moss to confirm the installation with Android.");
    }

    private static boolean post(Context app, String title, String message) {
        var manager = app.getSystemService(NotificationManager.class);
        if (!manager.areNotificationsEnabled() || Build.VERSION.SDK_INT >= 33 &&
                app.checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED)
            return false;
        manager.createNotificationChannel(new NotificationChannel(CHANNEL, "App updates",
                NotificationManager.IMPORTANCE_DEFAULT));
        if (manager.getNotificationChannel(CHANNEL).getImportance() == NotificationManager.IMPORTANCE_NONE)
            return false;
        Intent launch = new Intent(app, MainActivity.class).setAction(AppUpdates.OPEN_UPDATES)
                .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TOP | Intent.FLAG_ACTIVITY_SINGLE_TOP);
        PendingIntent open = PendingIntent.getActivity(app, NOTICE, launch, PendingIntent.FLAG_IMMUTABLE);
        var notice = new Notification.Builder(app, CHANNEL).setSmallIcon(R.drawable.ic_paw)
                .setContentTitle(title).setContentText(message).setContentIntent(open)
                .setAutoCancel(true).setOnlyAlertOnce(true).build();
        manager.notify(NOTICE, notice);
        return true;
    }

    static void dismiss(Context app) {
        app.getSystemService(NotificationManager.class).cancel(NOTICE);
    }
}
