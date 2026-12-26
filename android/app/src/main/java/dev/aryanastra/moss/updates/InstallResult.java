package dev.aryanastra.moss.updates;

import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.pm.PackageInstaller;
import android.os.Build;

/** Only PackageInstaller receives our session-specific pending intent. */
public final class InstallResult extends BroadcastReceiver {
    @Override @SuppressWarnings("deprecation")
    public void onReceive(Context context, Intent intent) {
        if (!ApkInstaller.ACTION.equals(intent.getAction())) return;
        var storage = AppUpdates.storage(context);
        int id = intent.getIntExtra(PackageInstaller.EXTRA_SESSION_ID, -1);
        if (id < 0 || id != storage.getInt(ApkInstaller.SESSION, -1)) return;

        int status = intent.getIntExtra(PackageInstaller.EXTRA_STATUS, PackageInstaller.STATUS_FAILURE);
        if (status == PackageInstaller.STATUS_PENDING_USER_ACTION) {
            Intent confirm = Build.VERSION.SDK_INT >= 33
                    ? intent.getParcelableExtra(Intent.EXTRA_INTENT, Intent.class)
                    : intent.getParcelableExtra(Intent.EXTRA_INTENT);
            if (confirm != null) {
                AppUpdates.confirm(context, confirm);
                return;
            }
        }
        storage.edit().remove(ApkInstaller.SESSION).apply();
        AppUpdates.finished(context, status);
    }
}
