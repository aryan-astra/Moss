package dev.aryanastra.moss.updates;

import android.content.Context;
import android.content.pm.PackageManager;
import android.os.Build;

import androidx.test.ext.junit.runners.AndroidJUnit4;
import androidx.test.platform.app.InstrumentationRegistry;

import org.json.JSONObject;
import org.junit.Test;
import org.junit.runner.RunWith;

import static org.junit.Assert.*;

/** Exercise the real Android package parser without requesting installation or special access. */
@RunWith(AndroidJUnit4.class)
public class ApkInstallerTest {
    @Test @SuppressWarnings("deprecation")
    public void requiresMatchingSignedUpgrade() throws Exception {
        Context app = InstrumentationRegistry.getInstrumentation().getTargetContext();
        var current = ApkInstaller.installed(app);
        int flags = Build.VERSION.SDK_INT >= 28
                ? PackageManager.GET_SIGNING_CERTIFICATES : PackageManager.GET_SIGNATURES;
        var candidate = app.getPackageManager().getPackageArchiveInfo(current.applicationInfo.sourceDir, flags);
        assertNotNull(candidate);
        long currentCode = ApkInstaller.code(current);
        var data = new JSONObject().put("versionCode", currentCode)
                .put("versionName", current.versionName).put("sizeBytes", 100)
                .put("sha256", "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad");
        assertFalse(ApkInstaller.accepts(current, candidate, Release.parse(data.toString())));
        data.put("versionCode", currentCode + 1);
        Release upgrade = Release.parse(data.toString());
        assertFalse(ApkInstaller.accepts(current, candidate, upgrade));

        // Only change the in-memory metadata returned by PackageManager.
        if (Build.VERSION.SDK_INT >= 28) candidate.setLongVersionCode(currentCode + 1);
        else candidate.versionCode = (int) currentCode + 1;
        assertTrue(ApkInstaller.accepts(current, candidate, upgrade));
        candidate.packageName = "other.app";
        assertFalse(ApkInstaller.accepts(current, candidate, upgrade));
        candidate.packageName = current.packageName;
        candidate.versionName = "0.0.0";
        assertFalse(ApkInstaller.accepts(current, candidate, upgrade));
        candidate.versionName = current.versionName;
        if (Build.VERSION.SDK_INT >= 28) candidate.signingInfo = null;
        else candidate.signatures = null;
        assertFalse(ApkInstaller.accepts(current, candidate, upgrade));
    }
}
