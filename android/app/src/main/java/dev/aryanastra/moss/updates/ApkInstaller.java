package dev.aryanastra.moss.updates;

import android.app.PendingIntent;
import android.content.Context;
import android.content.Intent;
import android.content.pm.PackageInfo;
import android.content.pm.PackageInstaller;
import android.content.pm.PackageManager;
import android.content.pm.Signature;
import android.os.Build;

import java.io.File;
import java.io.FileInputStream;
import java.io.IOException;
import java.util.Arrays;

/** Moss accepts only a higher version of itself signed with the same current keys. */
@SuppressWarnings("deprecation")
final class ApkInstaller {
    static final String ACTION = "dev.aryanastra.moss.INSTALL_RESULT";
    static final String SESSION = "installSession";
    private static final int SIGNERS = Build.VERSION.SDK_INT >= 28
            ? PackageManager.GET_SIGNING_CERTIFICATES : PackageManager.GET_SIGNATURES;

    private ApkInstaller() {}

    static File file(Context app) {
        return new File(app.getCacheDir(), "moss-update.apk");
    }

    static PackageInfo installed(Context app) {
        try {
            return app.getPackageManager().getPackageInfo(app.getPackageName(), SIGNERS);
        } catch (PackageManager.NameNotFoundException impossible) {
            throw new IllegalStateException(impossible);
        }
    }

    static long code(PackageInfo info) {
        return Build.VERSION.SDK_INT >= 28 ? info.getLongVersionCode() : info.versionCode;
    }

    private static Signature[] signers(PackageInfo info) {
        if (Build.VERSION.SDK_INT >= 28)
            return info.signingInfo == null ? null : info.signingInfo.getApkContentsSigners();
        return info.signatures;
    }

    static boolean accepts(PackageInfo installed, PackageInfo apk, Release release) {
        if (apk == null || !installed.packageName.equals(apk.packageName)
                || release.code <= code(installed) || code(apk) != release.code
                || !release.name.equals(apk.versionName) || apk.applicationInfo == null
                || apk.applicationInfo.minSdkVersion > Build.VERSION.SDK_INT) return false;
        Signature[] trusted = signers(installed);
        return trusted != null && trusted.length > 0 && Arrays.equals(trusted, signers(apk));
    }

    static void verify(Context app, Release release) throws IOException {
        var apk = file(app);
        if (apk.length() != release.bytes || !accepts(installed(app),
                app.getPackageManager().getPackageArchiveInfo(apk.getAbsolutePath(), SIGNERS), release))
            throw new IOException("Moss update does not match this installation");
    }

    static void install(Context app, Release release) throws IOException {
        verify(app, release);
        var params = new PackageInstaller.SessionParams(PackageInstaller.SessionParams.MODE_FULL_INSTALL);
        params.setAppPackageName(app.getPackageName());
        params.setSize(release.bytes);
        if (Build.VERSION.SDK_INT >= 31)
            params.setRequireUserAction(PackageInstaller.SessionParams.USER_ACTION_REQUIRED);

        var installer = app.getPackageManager().getPackageInstaller();
        int id = installer.createSession(params);
        boolean committed = false;
        try (var session = installer.openSession(id)) {
            try (var in = new FileInputStream(file(app));
                 var out = session.openWrite("base.apk", 0, release.bytes)) {
                GitHub.copy(in, out, release, null);
                session.fsync(out);
            }
            // PackageInstaller fills EXTRA_STATUS and EXTRA_INTENT. Only the
            // private, explicit receiver for this session may handle them.
            Intent result = new Intent(app, InstallResult.class).setAction(ACTION);
            int flags = PendingIntent.FLAG_UPDATE_CURRENT;
            if (Build.VERSION.SDK_INT >= 31) flags |= PendingIntent.FLAG_MUTABLE;
            var callback = PendingIntent.getBroadcast(app, id, result, flags);
            if (!AppUpdates.storage(app).edit().putInt(SESSION, id).commit())
                throw new IOException("Could not save install session");
            session.commit(callback.getIntentSender());
            committed = true;
        } finally {
            if (!committed) {
                AppUpdates.storage(app).edit().remove(SESSION).apply();
                installer.abandonSession(id);
            }
        }
    }
}
