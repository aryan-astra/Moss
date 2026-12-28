package dev.aryanastra.moss;

import android.content.Context;
import android.hardware.Sensor;
import android.hardware.SensorEvent;
import android.hardware.SensorEventListener;
import android.hardware.SensorManager;

/** One accelerometer for the visible pet. Only gestures leave this listener. */
final class PetMotion implements SensorEventListener {
    interface Listener { void react(int turn, int shake); }

    private final SensorManager sensors;
    private final Listener listener;
    private PhoneGesture gesture;
    private boolean turns, shakes;

    PetMotion(Context context, Listener listener) {
        sensors = context.getSystemService(SensorManager.class);
        this.listener = listener;
    }

    void setActive(boolean visible, PetSettings settings) {
        boolean enabled = visible && !settings.reducedMotion;
        boolean turn = enabled && settings.reactToTurns;
        boolean shake = enabled && settings.reactToShake;
        if (turn == turns && shake == shakes) return;
        close();
        if ((!turn && !shake) || sensors == null) return;
        Sensor sensor = sensors.getDefaultSensor(Sensor.TYPE_ACCELEROMETER);
        // ~20 Hz resolves repeated reversals. Quarter turns alone need ~5 Hz.
        if (sensor != null && sensors.registerListener(this, sensor,
                shake ? 50_000 : SensorManager.SENSOR_DELAY_NORMAL)) {
            turns = turn;
            shakes = shake;
            gesture = new PhoneGesture();
        }
    }

    @Override public void onSensorChanged(SensorEvent event) {
        if (gesture == null) return;
        float[] v = event.values;
        int result = gesture.sample(event.timestamp / 1_000_000L, v[0], v[1], v[2]);
        if (result == 0) return;
        if (Math.abs(result) == 1) {
            if (turns) listener.react(result, 0);
        } else if (shakes) listener.react(0, Integer.signum(result));
    }

    @Override public void onAccuracyChanged(Sensor sensor, int accuracy) {}

    void close() {
        if (gesture != null) sensors.unregisterListener(this);
        gesture = null;
        turns = shakes = false;
    }
}
