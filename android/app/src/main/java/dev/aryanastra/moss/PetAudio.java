package dev.aryanastra.moss;

import android.content.Context;
import android.content.res.AssetManager;
import android.media.AudioAttributes;
import android.media.AudioManager;
import android.media.AudioPlaybackConfiguration;
import android.media.SoundPool;
import android.os.Handler;
import android.os.Looper;
import android.os.SystemClock;

import java.io.IOException;
import java.util.HashMap;
import java.util.HashSet;
import java.util.List;
import java.util.Objects;

/** Playback state and optional one-shot pet cues for one visible surface. */
final class PetAudio extends AudioManager.AudioPlaybackCallback {
    interface Listener { void changed(boolean music); }

    private final AudioManager manager;
    private final AssetManager assets;
    private final Listener listener;
    private final Handler main = new Handler(Looper.getMainLooper());
    private final HashMap<String, Integer> clips = new HashMap<>();
    private final HashSet<Integer> loaded = new HashSet<>();
    private SoundPool pool;
    private String pet;
    private boolean registered, react, mediaSession;
    private volatile boolean music;
    private int stream, pending, stroke;
    private long requested;

    PetAudio(Context context, Listener listener) {
        manager = context.getSystemService(AudioManager.class);
        assets = context.getAssets();
        this.listener = listener;
    }

    boolean music() { return music; }

    void setActive(boolean visible, PetSettings settings) {
        if (!visible || (!settings.sound && !settings.reactToMusic)) {
            if (pet != null || react) close();
            return;
        }
        String voice = settings.sound ? settings.pet : null;
        if (Objects.equals(voice, pet) && react == settings.reactToMusic) return;
        if (!Objects.equals(voice, pet)) releaseSounds();
        pet = voice;
        react = settings.reactToMusic;
        if (!registered && manager != null) {
            try {
                manager.registerAudioPlaybackCallback(this, main);
                registered = true;
                onPlaybackConfigChanged(manager.getActivePlaybackConfigurations());
            } catch (SecurityException | IllegalStateException unavailable) {
                checkMusicFlag();
            }
        } else if (mediaSession) update(true);
        else checkMusicFlag();
    }

    @Override public void onPlaybackConfigChanged(List<AudioPlaybackConfiguration> configs) {
        if (!registered) return;
        main.removeCallbacks(recheck);
        // No microphone, app IDs or media metadata. Exclude our own UI sounds.
        for (var config : configs) {
            int usage = config.getAudioAttributes().getUsage();
            if (usage == AudioAttributes.USAGE_MEDIA || usage == AudioAttributes.USAGE_GAME) {
                mediaSession = true;
                update(true);
                return;
            }
        }
        // Some players expose only the system music flag. It can outlive a
        // stop callback briefly, so let the audio route settle before clearing.
        mediaSession = false;
        checkMusicFlag();
    }

    private final Runnable recheck = this::checkMusicFlag;

    private void checkMusicFlag() {
        main.removeCallbacks(recheck);
        Boolean audible = mediaActive();
        if (audible == null) pause();
        update(Boolean.TRUE.equals(audible));
        long delay = recheckDelay(registered, react, audible);
        if (delay > 0) main.postDelayed(recheck, delay);
    }

    // Sound-only mode checks the route at the cue itself. Polling is useful
    // only to drive headphones with missing or incomplete playback callbacks.
    static long recheckDelay(boolean registered, boolean react, Boolean audible) {
        if (!react || audible == null) return 0;
        if (!registered) return 3000;
        return audible ? 1000 : 0;
    }

    private Boolean mediaActive() {
        if (manager == null) return null;
        try {
            return manager.isMusicActive();
        } catch (SecurityException | IllegalStateException unavailable) {
            return null;
        }
    }

    private void update(boolean active) {
        if (active) pause();
        boolean show = active && react;
        if (music != show) {
            music = show;
            listener.changed(show);
        }
    }

    private boolean quiet() {
        // An unknown route is not permission to play over someone else's audio.
        return !mediaSession && Boolean.FALSE.equals(mediaActive());
    }

    void play(String id, String cue) {
        if (pet == null || !pet.equals(id) || !quiet()) return;
        String clip = PetVoice.clip(pet, cue, stroke);
        if (clip == null) return;
        long now = SystemClock.uptimeMillis();
        if (requested != 0 && now - requested < 120) return;
        if ("pat".equals(cue)) stroke++;
        requested = now;
        pending = 0;
        try {
            if (pool == null) {
                var attributes = new AudioAttributes.Builder()
                        .setUsage(AudioAttributes.USAGE_ASSISTANCE_SONIFICATION)
                        .setContentType(AudioAttributes.CONTENT_TYPE_SONIFICATION).build();
                pool = new SoundPool.Builder().setMaxStreams(1).setAudioAttributes(attributes).build();
                pool.setOnLoadCompleteListener((source, sample, status) -> {
                    if (source != pool) return;
                    if (status != 0) {
                        clips.values().remove(sample);
                        return;
                    }
                    loaded.add(sample);
                    if (sample == pending) playLoaded();
                });
            }
            Integer sample = clips.get(clip);
            if (sample == null) {
                try (var file = assets.openFd("pet/sounds/" + clip + ".mp3")) {
                    sample = pool.load(file, 1);
                }
                if (sample == 0) return;
                clips.put(clip, sample);
            }
            pending = sample;
            if (loaded.contains(sample)) playLoaded();
        } catch (IOException | IllegalStateException unavailable) {
            // A missing sound must never stop a pet or trigger browser playback.
            releaseSounds();
        }
    }

    private void playLoaded() {
        int sample = pending;
        pending = 0;
        if (SystemClock.uptimeMillis() - requested > 450 || !quiet()) return;
        stream = pool.play(sample, .4f, .4f, 1, 0, PetVoice.pitch(pet));
    }

    void pause() {
        if (stream != 0) pool.stop(stream);
        stream = pending = 0;
        requested = 0;
    }

    private void releaseSounds() {
        pause();
        if (pool != null) pool.release();
        pool = null;
        loaded.clear();
        clips.clear();
        stroke = 0;
    }

    void close() {
        main.removeCallbacks(recheck);
        if (registered) manager.unregisterAudioPlaybackCallback(this);
        registered = react = mediaSession = false;
        pet = null;
        releaseSounds();
        update(false);
    }
}
