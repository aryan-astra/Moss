package dev.aryanastra.moss;

import android.content.Context;
import android.content.SharedPreferences;

import org.json.JSONException;
import org.json.JSONObject;

/** Only the small set of local preferences shared by Studio and the overlay. */
final class PetSettings {
    private static final String STORE = "moss";
    private static final String KEY = "companion";
    private static final String IDS = " midnight snorlax soot persian sphynx bengal ragdoll munchkin "
            + "shorthair bobtail fold pip spitz collie terrier pug dachshund retriever ducky ayush "
            + "puck waffle skipper lark tiger lion wolf capybara maple ember boba moss clover inky "
            + "pipkin bramble hermit frog axolotl hamster ";

    final String pet;
    final String variant;
    final int size;
    final boolean sound;
    final boolean reducedMotion;
    final boolean roam;

    PetSettings(JSONObject data) {
        String id = data.optString("pet");
        pet = id.matches("[a-z]{1,16}") && IDS.contains(" " + id + " ") ? id : "midnight";
        variant = "anime".equals(data.optString("variant")) ? "anime" : "original";
        size = Math.max(48, Math.min(120, data.optInt("size", 80)));
        sound = data.optBoolean("sound", false);
        reducedMotion = data.optBoolean("reducedMotion", false);
        roam = data.optBoolean("roam", true);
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
                    .put("sound", sound).put("reducedMotion", reducedMotion).put("roam", roam);
        } catch (JSONException impossible) {
            throw new AssertionError(impossible);
        }
    }

    String json() {
        return toObject().toString();
    }
}
