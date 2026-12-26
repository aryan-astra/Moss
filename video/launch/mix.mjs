// Mix the original Sound takes and the voices from the shipped npm package.
// No resampled music loops. The score runs once from sample 0 to 2,879,999.
import { execFileSync } from "node:child_process";
import { mkdirSync } from "node:fs";
import { fileURLToPath } from "node:url";
import assert from "node:assert/strict";
process.chdir(fileURLToPath(new URL(".", import.meta.url)));
const hz = 48000,
  frames = 60 * hz;
const input = ["-f", "f32le", "-ar", String(hz), "-ac", "2", "-i", "pipe:0"];
const ff = (args, stdin) =>
  execFileSync("ffmpeg", ["-nostdin", "-v", "error", ...args], {
    windowsHide: true,
    maxBuffer: 50e6,
    input: stdin,
  });
function decode(file) {
  const buffer = ff([
    "-i",
    file,
    "-f",
    "f32le",
    "-ac",
    "2",
    "-ar",
    String(hz),
    "pipe:1",
  ]);
  return new Float32Array(
    buffer.buffer,
    buffer.byteOffset,
    buffer.byteLength / 4,
  );
}
const score = decode("audio/Theme.flac"),
  foley = decode("audio/Foley.flac"),
  keyboard = decode("audio/Keys.flac");
const effects = new Float32Array(frames * 2),
  duck = new Float32Array(frames);
assert.equal(score.length, frames * 2);
const clips = new Map();
const amp = (db) => Math.pow(10, db / 20);
const clamp = (v) => Math.min(1, Math.max(0, v));
let count = 0;

function cue(
  at,
  source,
  peakDb,
  pan = 0,
  speed = 1,
  duckDb = 0,
  from = 0,
  to = source.length / (hz * 2),
) {
  const start = Math.round(at * hz),
    a = Math.round(from * hz),
    b = Math.min(Math.round(to * hz), source.length / 2 - 1);
  const n = Math.floor((b - a) / speed);
  assert(start >= 0 && n > 0 && start + n < frames);
  let peak = 0;
  for (let k = a * 2; k < b * 2; k++)
    peak = Math.max(peak, Math.abs(source[k]));
  assert(peak > 0.001);
  const gain = amp(peakDb) / peak;
  const balance = [Math.sqrt(1 - pan), Math.sqrt(1 + pan)];
  for (let i = 0; i < n; i++) {
    const q = i * speed,
      index = 2 * (a + Math.floor(q)),
      mix = q % 1;
    const fade = clamp(i / 110) * clamp((n - i - 1) / 450);
    for (let ch = 0; ch < 2; ch++) {
      const v = source[index + ch] * (1 - mix) + source[index + ch + 2] * mix;
      effects[(i + start) * 2 + ch] += v * fade * gain * balance[ch];
    }
  }
  if (duckDb > 0) {
    const lead = 0.065 * hz,
      release = 0.17 * hz;
    for (
      let k = Math.max(0, start - lead);
      k < Math.min(frames, start + n + release);
      k++
    ) {
      const amount = Math.min(
        clamp(1 + (k - start) / lead),
        clamp(1 + (start + n - k) / release),
      );
      duck[k] = Math.max(duck[k], duckDb * amount * amount * (3 - 2 * amount));
    }
  }
  count++;
}
function pet(at, name, level, pan = 0, speed = 1, duckDb = 0) {
  if (!clips.has(name))
    clips.set(name, decode("node_modules/getmoss/sounds/" + name + ".mp3"));
  cue(at, clips.get(name), level, pan, speed, duckDb);
}
const air = (at, level = -13, pan = 0, speed = 1) =>
  cue(at - 0.32 / speed, foley, level, pan, speed, 0.8, 0.166, 0.83);
const plop = (at, pan = 0, speed = 1, volume = -18) =>
  cue(at - 0.03 / speed, foley, volume, pan, speed, 0.65, 1.967, 2.17);
const twinkle = (at, level = -21, pan = 0) =>
  cue(at, foley, level, pan, 1, 0, 5.94, 6.66);
const tap = (at, pan = 0, speed = 1, volume = -17) =>
  pet(at, "soft-tap", volume, pan, speed);

// Two golden eyes and an inquisitive paw.
tap(0.488, -0.37, 1.45, -23);
tap(1.726, 0.35, 1.28, -24);
pet(2.0, "cat-trill", -16, 0, 1.02, 0.5);
tap(2.486, 0.15, 0.98, -19);
air(3.15, -13, 0.11, 0.93);
pet(3.84, "mrow", -10, 0.23, 1, 2.2);
twinkle(4.48, -22, 0.04);
air(6.48, -13, 0.05, 1.18);

// Light foot contacts follow the two runs in opposite directions.
[7.21, 7.37, 7.51, 7.65, 7.82, 7.97, 8.12, 8.55, 8.76, 9.02, 9.29].forEach(
  (t, i) => {
    const pan = t < 8.23 ? (t - 7.63) * 1.24 : 0.5 - (t - 8.55) * 0.64;
    pet(
      t - 0.023,
      i % 2 ? "paw-right" : "paw-left",
      -24 - (i % 2) * 1.5,
      pan,
      1.04 + 0.06 * (i % 3),
    );
  },
);
tap(10.07, 0.15, 1.21, -18);
pet(10.07, "cat-pat", -12, 0.14, 1, 1.42);
pet(10.285, "cat-purr", -12.5, 0.14, 1.04, 1.96);
plop(12.22, 0.36, 0.89, -18);
pet(13.217, "yarn-throw", -10.5, 0.31, 1.04, 1.3);
pet(14.467, "yarn-bat", -9.2, -0.17, 0.94, 1.2);
cue(15.7, foley, -17, 0.2, 1, 1.25, 7.977, 8.945);
cue(15.98, foley, -15.8, -0.17, 1, 1.32, 1.92, 3.12);

// Inky and friends.
pet(16.63, "octopus", -11, 0.26, 0.97, 1.62);
pet(17.465, "pat-octopus", -11, 0.05, 1.14, 0.83);
plop(18.33, -0.36, 0.89);
pet(19.005, "octopus", -14, 0.34, 1.21, 0.64);
air(20.45, -15, 0, 1.31);
cue(20.58, foley, -18, 0, 1.13, 0.65, 1.975, 2.98);
pet(21.405, "bird", -17, -0.31, 1.06, 1.2);
pet(22.265, "dog", -14, 0.27, 1.01, 1.1);
pet(23.02, "duck", -16, -0.06, 1.08, 0.5);

// Swatches and the Anime switch.
[24.75, 25.5, 26.5, 27.5].forEach((time, i) => {
  tap(time - 0.009, 0.242 + 0.054 * i, 1 + i * 0.055, -17.5);
  plop(time + 0.001, 0.205 + 0.049 * i, 0.87 + i * 0.128, -18);
});
twinkle(27.52, -15, 0.17);
air(28.62, -14, 0.27, 1.12);
tap(29.374, 0.19, 1.02, -15);
tap(30.422, 0.13, 0.89, -14);
pet(30.81, "jump", -17, 0.21, 1.01);
tap(31.148, 0.43, 0.99, -15);
twinkle(31.22, -22, 0.28);

// Android tap, swipe away and orientation change.
air(33.53, -17, 0.2, 0.94);
tap(34.544, 0.23, 1.06, -14);
air(35.315, -17, 0.22, 1.23);
pet(36.03, "cat-trill", -15, 0.28, 0.93, 1.3);
air(37.821, -15, 0.27, 0.82);
cue(38.21, foley, -18, 0.14, 1.12, 0.52, 13.157, 13.54);
pet(39.382, "cat-pat", -17, 0.07, 1.12, 1.17);

// Type in three short words and let the return key land on the beat.
cue(40.58, keyboard, -12, 0.02, 1.24, 1, 0.009, 0.347);
cue(40.915, keyboard, -11, -0.07, 1.02, 1, 0.008, 0.696);
cue(41.694, keyboard, -12, 0.085, 0.966, 1, 0.006, 0.696);
cue(42.365, foley, -15, 0, 1, 0.64, 13.145, 13.57);
pet(42.496, "pat-octopus", -13, 0.01, 0.92, 1.3);
air(43.974, -15, 0.1, 0.91);
tap(44.902, -0.17, 1, -14);
pet(44.957, "cat-trill", -14, 0, 1.02, 0.93);
tap(46.512, -0.1, 1.04, -14);
pet(46.59, "jump", -14, 0, 0.91, 1);

// The final cadence is left open for the last bell and the heart.
pet(48.215, "rabbit", -14, 0.18, 1, 1);
pet(48.669, "paw-left", -17, 0.21, 0.84);
pet(49.712, "roll", -17, 0.26, 1.09);
pet(50.378, "duck", -12, 0.15, 0.94, 1.3);
pet(51.332, "fox", -16, 0.18, 0.86, 0.76);
pet(52.5, "dance", -19, 0.05, 1);
pet(53.266, "bean", -16, -0.07, 1, 1.3);
air(54.478, -16, 0, 0.945);
plop(55.083, 0.05, 1.17, -21);
pet(56.3, "cat-trill", -15, -0.12, 0.95, 1.0);
pet(56.975, "pat-octopus", -16, 0.15, 0.89, 0.6);
twinkle(57.745, -26, 0.07);

const raw = new Float32Array(score.length);
let peak = 0;
for (let i = 0; i < frames; i++) {
  const v = amp(-duck[i]);
  for (let ch = 0; ch < 2; ch++) {
    const k = 2 * i + ch;
    score[k] *= v;
    raw[k] = score[k] + effects[k];
    peak = Math.max(peak, Math.abs(raw[k]));
  }
}
assert(Number.isFinite(peak) && peak > 0);
const gain = Math.min(1.25, amp(-1.65) / peak);
mkdirSync("public/mix", { recursive: true });
for (const [name, track] of [
  ["Music", score],
  ["Effects", effects],
  ["Master", raw],
]) {
  for (let i = 0; i < track.length; i++) track[i] *= gain;
  ff(
    [
      ...input,
      "-map_metadata",
      "-1",
      "-c:a",
      "pcm_s24le",
      "-y",
      "public/mix/" + name + ".wav",
    ],
    Buffer.from(track.buffer),
  );
}
console.log(
  count +
    " synchronized cues, linear gain " +
    gain.toFixed(4) +
    ", peak " +
    (20 * Math.log10(peak * gain)).toFixed(2) +
    " dBFS",
);
