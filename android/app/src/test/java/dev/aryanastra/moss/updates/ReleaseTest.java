package dev.aryanastra.moss.updates;

import org.junit.Test;

import java.io.ByteArrayInputStream;
import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.net.URI;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.Locale;

import static org.junit.Assert.*;

public class ReleaseTest {
    private static final String ABC = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";
    private static final String APK = "Moss-Android.apk";
    private static final String TAG = "https://github.com/aryan-astra/Moss/releases/download/v2.7.0/";
    private static final String CDN = "/github-production-release-asset/123/uuid?token=example";

    @Test public void validatesReleaseNumbersNamesAndDigest() {
        var release = new Release(2L, "1.1.0", ABC.toUpperCase(Locale.ROOT), 3);
        assertEquals(2, release.code);
        assertEquals(ABC, release.sha256);
        for (Object bad : new Object[] {0, -1, 2147483648L, "1", 1.5, true, null})
            assertThrows(IllegalArgumentException.class, () -> new Release(bad, "1.1.0", ABC, 3));
        for (Object bad : new Object[] {0, -3, 67108865, "1", 1.5, true, null})
            assertThrows(IllegalArgumentException.class, () -> new Release(2, "1.1.0", ABC, bad));
        assertThrows(IllegalArgumentException.class, () -> new Release(2, "1.1.0", ABC + "0", 3));
        assertThrows(IllegalArgumentException.class, () -> new Release(2, "<script>", ABC, 3));
    }

    @Test public void limitsRequestsToMossReleaseAndAssetHosts() {
        assertTrue(GitHub.allowed(URI.create(TAG + APK), APK));
        assertTrue(GitHub.allowed(URI.create("https://github.com/aryan-astra/Moss/releases/latest/download/" + APK), APK));
        assertTrue(GitHub.allowed(URI.create("https://release-assets.githubusercontent.com" + CDN), APK));
        assertTrue(GitHub.allowed(URI.create("https://objects.githubusercontent.com" + CDN), APK));
        for (String bad : new String[] {
                TAG + "other.apk", TAG + APK + "#other", TAG.replace("Moss", "Other") + APK,
                TAG.replace("https", "http") + APK, TAG.replace("github.com", "other@github.com") + APK,
                TAG.replace("github.com", "github.com:8080") + APK,
                "https://release-assets.githubusercontent.com.example.org" + CDN,
                "https://objects.githubusercontent.com/other", "file:///tmp/moss.apk" })
            assertFalse(bad, GitHub.allowed(URI.create(bad), APK));
    }

    @Test public void rejectsIncorrectSizeDigestAndOversizedMetadata() throws Exception {
        Release release = new Release(2, "1.1.0", ABC, 3);
        var out = new ByteArrayOutputStream();
        var progress = new ArrayList<Integer>();
        GitHub.copy(input("abc"), out, release, progress::add);
        assertEquals("abc", out.toString("UTF-8"));
        assertEquals(Integer.valueOf(100), progress.get(progress.size() - 1));
        for (String bad : new String[] {"ab", "abcd", "abd"})
            assertThrows(IOException.class, () -> GitHub.copy(input(bad), out, release, null));
        assertThrows(IOException.class, () ->
                GitHub.copy(new ByteArrayInputStream(new byte[8193]), out, null, null));
    }

    private static ByteArrayInputStream input(String text) {
        return new ByteArrayInputStream(text.getBytes(StandardCharsets.UTF_8));
    }
}
