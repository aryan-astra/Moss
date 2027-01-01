import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import { runInNewContext } from 'node:vm';
import { createFooting, normalizeLook, petNames } from '../../scripts/art/artists/companions.js';
import { createMotion } from '../../scripts/art/browser/art/motion.js';
import { nextReaction } from '../app/src/main/assets/float/reactions.js';

// Run the shipped page with the same staged art modules, capturing poses at
// the canvas boundary so these checks don't require an Android device.
const page = readFileSync(new URL('../app/src/main/assets/float/float.js', import.meta.url), 'utf8')
  .replace(/^import .*;$/gm, '');
const settings = { pet: 'otter', size: 82, variant: 'anime', outfit: 2, reducedMotion: false };
const sample = { time: 1, x: 20, y: 70, vx: 0, vy: 0, rotation: 0, tap: 0, wave: 0, shake: 0 };

function overlay() {
  const window = { addEventListener() {} };
  const document = { addEventListener(type, handler) { this[type] = handler; }, querySelector: () => ({}) };
  const motion = createMotion();
  const paints = [];
  let steps = 0;
  runInNewContext(page, {
    document, window, devicePixelRatio: 2, matchMedia: () => ({ matches: false }),
    createFooting, normalizeLook, petNames, nextReaction,
    createMotion: () => ({
      get attacking() { return motion.attacking; },
      pose: motion.pose, reset: motion.reset,
      step(dt, state) { steps++; motion.step(dt, state); },
    }),
    createPainter: () => (pet, pose, variant) => paints.push({ pet, variant, ...pose, steps }),
  });
  return { send: window.mossFrame, paints, document };
}

test('pose-only updates retain settings and a replacement clears removed appearance fields', () => {
  const { send, paints } = overlay();
  send(sample, { ...settings, coatColor: '#ABCDEF' });
  send({ ...sample, time: 1.1, music: true });
  assert.equal(paints[1].look.coatColor, '#abcdef');
  assert.equal(paints[1].music, true);
  assert.equal(paints[1].pet, 'otter');
  assert.equal(paints[1].variant, 'anime');
  assert.equal(paints[1].outfit, 2);
  send({ ...sample, time: 1.2 }, settings);
  assert.equal(paints[2].look.coatColor, undefined);
});

test('a static pet repaints a pat and clears it without painting every drag sample', () => {
  const { send, paints } = overlay();
  const still = { ...sample, reducedMotion: true };
  send(still, settings);
  send({ ...still, time: 2, dragging: true });
  send({ ...still, time: 3, x: 80, dragging: true });
  assert.equal(paints.length, 1);
  send({ ...still, time: 4, tap: 1 });
  assert.equal(paints.at(-1).action, 'pat');
  send({ ...still, time: 5.3, tap: 1 });
  assert.equal(paints.at(-1).action, 'idle');
});

test('suspending skips queued gestures but preserves edits made while hidden', () => {
  const { send, paints, document } = overlay();
  send(sample, settings);
  send({ paused: true });
  document.hidden = true;
  document.visibilitychange();
  send({ ...sample, time: 1.1, tap: 1 }, { ...settings, pet: 'moss' });
  send({ ...sample, time: 8, tap: 2, reducedMotion: true });
  assert.equal(paints.length, 1);
  document.hidden = false;
  document.visibilitychange();
  assert.equal(paints.length, 2);
  assert.equal(paints[1].pet, 'moss');
  assert.equal(paints[1].action, 'idle');
});

test('sleep advances once per idle sample and a new walk resumes continuous motion', () => {
  const { send, paints } = overlay();
  send(sample, settings);
  for (let time = 1.5; time <= 20; time += .5) send({ ...sample, time });
  const asleep = paints.at(-1);
  assert.equal(asleep.action, 'sleep');
  assert.equal(asleep.steps - paints.at(-2).steps, 1);
  assert.equal(asleep.time, 19);
  send({ ...sample, time: 20.1, x: 28, vx: 80 });
  assert.ok(paints.at(-1).steps - asleep.steps > 1);
  assert.ok(paints.at(-1).stride > 0);
});
