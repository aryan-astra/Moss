package dev.aryanastra.moss;

import android.content.Context;
import android.content.SharedPreferences;

import org.json.JSONException;
import org.json.JSONObject;
import java.util.Locale;

/** Only the small set of local preferences shared by Studio and the overlay. */
final class PetSettings {
    private static final String STORE = "moss";
    private static final String KEY = "companion";
    static final String IDS = " midnight snorlax soot persian sphynx bengal ragdoll munchkin "
            + "shorthair bobtail fold pip spitz collie terrier pug dachshund retriever ducky ayush "
            + "puck waffle skipper lark tiger lion wolf capybara maple ember boba moss clover inky "
            + "pipkin bramble hermit frog axolotl hamster quire vesper nib tamar possum otter bao "
            + "clippy dot merlin rocky f1 ";

    final String pet;
    final String variant;
    final int size;
    final boolean sound;
    final boolean reducedMotion;
    final boolean roam;
    final boolean reactToTurns;
    final boolean reactToShake;
    final boolean reactToMusic;
    final int outfit, thread;
    final boolean mittens;
    final String coatColor, eyeColor, earColor;
    final double eyeSize, earSize;

    PetSettings(JSONObject data) {
        String id = data.optString("pet");
        pet = id.matches("[a-z][a-z0-9]{0,15}") && IDS.contains(" " + id + " ") ? id : "moss";
        variant = "anime".equals(data.optString("variant")) ? "anime" : "original";
        size = Math.max(48, Math.min(120, data.optInt("size", 80)));
        sound = data.optBoolean("sound", false);
        reducedMotion = data.optBoolean("reducedMotion", false);
        roam = data.optBoolean("roam", true);
        reactToTurns = data.optBoolean("reactToTurns", true);
        reactToShake = data.optBoolean("reactToShake", true);
        reactToMusic = data.optBoolean("reactToMusic", true);
        outfit = choice(data, "outfit", 3);
        thread = choice(data, "thread", 4);
        mittens = data.optBoolean("mittens", false);
        coatColor = color(data, "coatColor");
        eyeColor = color(data, "eyeColor");
        earColor = color(data, "earColor");
        eyeSize = scale(data.optDouble("eyeSize", 1));
        earSize = scale(data.optDouble("earSize", 1));
    }

    private static int choice(JSONObject data, String key, int last) {
        double value = data.optDouble(key, 0);
        return value >= 0 && value <= last && value == (int) value ? (int) value : 0;
    }

    private static String color(JSONObject data, String key) {
        String hex = data.optString(key).trim();
        return hex.matches("#[a-fA-F0-9]{6}") ? hex.toLowerCase(Locale.ROOT) : null;
    }

    private static double scale(double size) {
        return Double.isFinite(size) ? Math.max(.75, Math.min(1.25, size)) : 1;
    }

    private static SharedPreferences store(Context context) {
        return context.getSharedPreferences(STORE, Context.MODE_PRIVATE);
    }

    static PetSettings read(Context context) {
        try {
            return new PetSettings(new JSONObject(store(context).getString(KEY, "{}")));
        } catch (JSONException | ClassCastException malformed) {
            return new PetSettings(new JSONObject());
        }
    }

    static void save(Context context, String value) throws JSONException {
        if (value == null || value.length() > 1024) throw new JSONException("Invalid pet settings");
        var next = new PetSettings(new JSONObject(value));
        store(context).edit().putString(KEY, next.json()).apply();
    }

    JSONObject toObject() {
        try {
            return new JSONObject().put("pet", pet).put("variant", variant).put("size", size)
                    .put("coatColor", coatColor).put("eyeColor", eyeColor).put("earColor", earColor)
                    .put("eyeSize", eyeSize).put("earSize", earSize)
                    .put("sound", sound).put("reducedMotion", reducedMotion).put("roam", roam)
                    .put("reactToTurns", reactToTurns).put("reactToShake", reactToShake)
                    .put("reactToMusic", reactToMusic)
                    .put("outfit", outfit).put("thread", thread).put("mittens", mittens);
        } catch (JSONException impossible) {
            throw new AssertionError(impossible);
        }
    }

    String json() {
        return toObject().toString();
    }
}
