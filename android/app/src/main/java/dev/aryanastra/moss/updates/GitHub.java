package dev.aryanastra.moss.updates;

import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.InterruptedIOException;
import java.io.OutputStream;
import java.net.URI;
import java.net.URL;
import java.net.URLConnection;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.util.function.IntConsumer;

import javax.net.ssl.HttpsURLConnection;

final class GitHub {
    private static final String BASE = "https://github.com/aryan-astra/Moss/releases/latest/download/";
    private static final String JSON = "moss-android.json";
    private static final String APK = "Moss-Android.apk";

    interface Network {
        URLConnection open(URL url) throws IOException;
    }

    private GitHub() {}

    static String descriptor(Network network) throws IOException {
        var bytes = new ByteArrayOutputStream();
        fetch(network, JSON, bytes, null, null);
        return new String(bytes.toByteArray(), StandardCharsets.UTF_8);
    }

    static void download(Release release, OutputStream out, IntConsumer progress) throws IOException {
        fetch(URL::openConnection, APK, out, release, progress);
    }

    // A GitHub link first resolves "latest" to a release tag and then to
    // a short-lived asset URL. Validate each hop before opening it.
    static boolean allowed(URI uri, String asset) {
        if (!"https".equals(uri.getScheme()) || uri.getRawFragment() != null) return false;
        String authority = uri.getRawAuthority();
        String path = uri.getRawPath();
        if ("github.com".equals(authority)) {
            return uri.getRawQuery() == null && (uri.toString().equals(BASE + asset)
                    || path.matches("/aryan-astra/Moss/releases/download/[A-Za-z0-9._+-]+/"
                        + java.util.regex.Pattern.quote(asset)));
        }
        return ("release-assets.githubusercontent.com".equals(authority)
                || "objects.githubusercontent.com".equals(authority))
                && path.startsWith("/github-production-release-asset/");
    }

    private static void fetch(Network network, String asset, OutputStream out,
                              Release release, IntConsumer progress) throws IOException {
        URI uri = URI.create(BASE + asset);
        for (int hop = 0; hop < 5 && allowed(uri, asset); hop++) {
            interrupted();
            var request = (HttpsURLConnection) network.open(uri.toURL());
            try {
                request.setInstanceFollowRedirects(false);
                request.setUseCaches(false);
                request.setConnectTimeout(10_000);
                request.setReadTimeout(20_000);
                request.setRequestProperty("Accept-Encoding", "identity");
                request.setRequestProperty("User-Agent", "Moss-Android");
                int status = request.getResponseCode();
                if (status == 301 || status == 302 || status == 303 || status == 307 || status == 308) {
                    String location = request.getHeaderField("Location");
                    if (location == null) break;
                    uri = uri.resolve(location);
                    continue;
                }
                if (status != 200) throw new IOException("Release unavailable");
                try (var in = request.getInputStream()) {
                    copy(in, out, release, progress);
                }
                return;
            } finally {
                request.disconnect();
            }
        }
        throw new IOException("Unexpected release location");
    }

    // Bound the body even if Content-Length is absent. Hash again when
    // copying the private file into the installer session.
    static void copy(InputStream in, OutputStream out, Release release, IntConsumer progress)
            throws IOException {
        int limit = release == null ? 8192 : release.bytes;
        MessageDigest digest;
        try { digest = MessageDigest.getInstance("SHA-256"); }
        catch (NoSuchAlgorithmException impossible) { throw new AssertionError(impossible); }
        byte[] chunk = new byte[Math.min(limit, 32 * 1024)];
        int count = 0, reported = 0;
        for (int n; (n = in.read(chunk)) != -1;) {
            interrupted();
            count += n;
            if (count > limit) throw new IOException("Release size exceeded");
            out.write(chunk, 0, n);
            if (release == null) continue;
            digest.update(chunk, 0, n);
            int percent = (int) (count * 100L / limit);
            if (progress != null && percent >= reported + 5) {
                progress.accept(percent);
                reported = percent;
            }
        }
        if (release != null && (count != limit || !release.sha256.equals(hex(digest.digest()))))
            throw new IOException("Release verification failed");
    }

    private static String hex(byte[] bytes) {
        var text = new StringBuilder(64);
        for (byte b : bytes) text.append(Character.forDigit((b >>> 4) & 15, 16))
                .append(Character.forDigit(b & 15, 16));
        return text.toString();
    }

    private static void interrupted() throws InterruptedIOException {
        if (Thread.currentThread().isInterrupted()) throw new InterruptedIOException();
    }
}
