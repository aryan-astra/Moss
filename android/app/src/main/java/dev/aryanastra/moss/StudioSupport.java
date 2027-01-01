package dev.aryanastra.moss;

import android.app.Activity;
import android.content.ActivityNotFoundException;
import android.content.ClipData;
import android.content.ClipDescription;
import android.content.ClipboardManager;
import android.content.Intent;
import android.net.Uri;
import android.os.Build;
import android.os.PersistableBundle;

import java.util.concurrent.Executor;
import java.util.concurrent.Executors;
import java.util.function.Consumer;

/** A draft lives only for this Studio session. No background resubmission. */
final class StudioSupport {
    private static final Executor MAILBOX = Executors.newSingleThreadExecutor();

    private final Activity host;
    private final Consumer<String> result;
    private Feedback.Submission last;
    private boolean sending;

    StudioSupport(Activity host, Consumer<String> result) {
        this.host = host;
        this.result = result;
    }

    // Don't send the API level, build ID or a vendor-specific release string.
    static int osMajor() {
        String major = Build.VERSION.RELEASE.split("[.]", 2)[0];
        return major.matches("[1-9][0-9]{0,2}") ? Integer.parseInt(major) : 0;
    }

    void perform(String action, Feedback draft) {
        if (sending) return;
        if ("send".equals(action) && MossService.AVAILABLE) {
            sending = true;
            var submission = draft.submit(last);
            last = submission;
            MAILBOX.execute(() -> {
                boolean saved = MossService.send(submission);
                host.runOnUiThread(() -> {
                    sending = false;
                    if (saved) last = null;
                    if (!host.isDestroyed()) result.accept(saved ? "saved" : "failed");
                });
            });
        } else if ("email".equals(action)) {
            Uri mailto = Uri.parse("mailto:" + Feedback.ADDRESS + "?subject=" + Uri.encode(draft.title())
                    + "&body=" + Uri.encode(draft.body(BuildConfig.VERSION_NAME)));
            try {
                host.startActivity(new Intent(Intent.ACTION_SENDTO, mailto));
                result.accept("draft");
            } catch (ActivityNotFoundException | SecurityException failed) {
                result.accept("noMail");
            }
        } else if ("copy".equals(action)) {
            var clip = ClipData.newPlainText("Moss feedback", Feedback.ADDRESS + "\n" + draft.title()
                    + "\n\n" + draft.body(BuildConfig.VERSION_NAME));
            var extras = new PersistableBundle();
            extras.putBoolean(ClipDescription.EXTRA_IS_SENSITIVE, true);
            clip.getDescription().setExtras(extras);
            try {
                host.getSystemService(ClipboardManager.class).setPrimaryClip(clip);
                result.accept("copied");
            } catch (SecurityException failed) {
                result.accept("noCopy");
            }
        } else result.accept("failed");
    }
}
