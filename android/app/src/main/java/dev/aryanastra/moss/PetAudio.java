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
    private boolean registered, react, playing;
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
            close();
            return;
        }
        if (!settings.sound || !settings.pet.equals(pet)) releaseSounds();
        pet = settings.sound ? settings.pet : null;
        react = settings.reactToMusic;
        if (!registered && manager != null) {
            try {
                manager.registerAudioPlaybackCallback(this, main);
                registered = true;
                onPlaybackConfigChanged(manager.getActivePlaybackConfigurations());
            } catch (SecurityException unavailable) {
                checkMusicFlag();
            }
        } else update(playing);
    }

    @Override public void onPlaybackConfigChanged(List<AudioPlaybackConfiguration> configs) {
        if (!registered) return;
        main.removeCallbacks(recheck);
        // No microphone, app IDs or media metadata. Exclude our own UI sounds.
        for (var config : configs) {
            int usage = config.getAudioAttributes().getUsage();
            if (usage == AudioAttributes.USAGE_MEDIA || usage == AudioAttributes.USAGE_GAME) {
                update(true);
                return;
            }
        }
        // Some players expose only the system music flag. It can outlive a
        // stop callback briefly, so let the audio route settle before clearing.
        checkMusicFlag();
    }

    private final Runnable recheck = this::checkMusicFlag;

    private void checkMusicFlag() {
        main.removeCallbacks(recheck);
        update(mediaActive());
        // Only fall back to periodic checks when the OS refuses callbacks or
        // a player is audible without a matching media configuration.
        if (!registered || playing) main.postDelayed(recheck, registered ? 1000 : 3000);
    }

    private boolean mediaActive() {
        return manager != null && manager.isMusicActive();
    }

    private void update(boolean active) {
        playing = active;
        if (playing) pause();
        boolean show = playing && react;
        if (music != show) {
            music = show;
            listener.changed(show);
        }
    }

    void play(String id, String cue) {
        if (pet == null || !pet.equals(id) || playing || mediaActive()) return;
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
        if (playing || mediaActive() || SystemClock.uptimeMillis() - requested > 450) return;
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
        registered = false;
        pet = null;
        releaseSounds();
        update(false);
    }
}
