package dev.aryanastra.moss.updates;

import org.json.JSONException;
import org.json.JSONObject;

import java.util.Locale;

/** Only data about the fixed release asset is accepted. A feed cannot choose a URL. */
final class Release {
    final int code;
    final String name;
    final String sha256;
    final int bytes;

    Release(Object code, Object name, Object sha256, Object bytes) {
        this.code = positiveInt(code, Integer.MAX_VALUE);
        this.bytes = positiveInt(bytes, 64 * 1024 * 1024);
        if (!(name instanceof String version) || version.length() > 64
                || !version.matches("[0-9]+\\.[0-9]+\\.[0-9]+(?:[-+][A-Za-z0-9.-]+)?")
                || !(sha256 instanceof String hash) || !hash.matches("[0-9A-Fa-f]{64}"))
            throw new IllegalArgumentException("Invalid Moss release");
        this.name = version;
        this.sha256 = hash.toLowerCase(Locale.ROOT);
    }

    static Release parse(String text) throws JSONException {
        JSONObject json = new JSONObject(text);
        return new Release(json.get("versionCode"), json.get("versionName"),
                json.get("sha256"), json.get("sizeBytes"));
    }

    private static int positiveInt(Object value, int max) {
        if (value instanceof Integer n && n > 0 && n <= max) return n;
        if (value instanceof Long n && n > 0 && n <= max) return n.intValue();
        throw new IllegalArgumentException("Invalid Moss release number");
    }
}
