import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import test from 'node:test';
import { runInNewContext } from 'node:vm';
import { drawCompanion } from '../artists/companions.js';

const source = new URL('../../../src/Moss.Windows/Art/Live/commands.js', import.meta.url);
const record = runInNewContext(readFileSync(source, 'utf8') + '\ncreateRecorder');
const buffer = new Float64Array(65536);
const c = record(buffer);
const anchor = c.anchor;
const birds = ['lark', 'ayush', 'ducky', 'waffle', 'skipper', 'puck'];

function pose(pet, options) {
  c.reset();
  const points = {};
  c.anchor = (kind, x, y, weight) => {
    const offset = c.finish() - 1;
    anchor(kind, x, y, weight);
    if (kind === 'foot') return;
    assert.ok(!points[kind], pet + ' duplicate ' + kind);
    points[kind] = [buffer[offset + 2], buffer[offset + 3]];
  };
  drawCompanion(c, { action: 'wave', planned: true, time: .3, facing: Math.PI / 2,
    travel: 0, sprint: 0, stride: 0, sleep: 0, curl: 0, drag: 0, paw: 1, side: 1,
    stretch: 0, sit: 0, spin: 0, purr: 0, tilt: 0, gazeX: 0, gazeY: 0, blink: 0,
    dizzy: 0, attack: 0, aimX: 0, aimY: 0, ...options }, pet, 'anime');
  const { paw, head } = points;
  return [paw[0] - head[0], paw[1] - head[1]];
}

test('a wave and an unaimed tap turn with the same shoulder through profile', () => {
  for (const pet of [...birds, 'inky']) for (const side of [-1, 1]) {
    for (const gesture of [{ action: 'wave', sweep: 1 }, { action: side < 0 ? 'left' : 'right', attack: 1 }]) {
      const tip = facing => pose(pet, { ...gesture, side, facing });
      for (const dir of [-1, 1])
        assert.ok(tip(dir * Math.PI / 2)[0] * side * dir > 13, pet + ' ' + gesture.action);
      for (const facing of [0, Math.PI]) {
        const [x, y] = tip(facing - .001), [u, v] = tip(facing + .001);
        assert.ok(Math.hypot(x - u, y - v) < .25, pet + ' switched shoulders');
      }
    }
    const [x, y] = pose(pet, { side, sweep: 1 });
    const [u, v] = pose(pet, { side, sweep: -1 });
    assert.ok(Math.hypot(x - u, y - v) > 4, pet + ' held a fixed wave');
  }
});

test('short upward taps and paired catches stay clear of the eyes', () => {
  for (const pet of birds) for (const side of [-1, 0, 1]) {
    const action = side ? side < 0 ? 'left' : 'right' : 'both';
    for (const aimY of [-9, -11, -16, -23]) {
      const [x, y] = pose(pet, { action, side, attack: 1, aimY });
      assert.ok(Math.hypot(x, y) > 9, pet + ' reached over its face at ' + aimY);
    }
  }
});

test('a diagonal pull lifts beside the face before closing overhead without a one-frame jump', () => {
  // During a grip this vector sets the head's screen position relative
  // to the cursor. Near profile the 60 Hz follower can move the target
  // three drawing units upward in one frame while the wings are closed.
  for (const pet of birds) for (const sign of [-1, 1]) {
    let previous;
    for (let aimY = 1; aimY >= -17; aimY -= 3) {
      const aimX = sign * Math.sqrt(23 ** 2 - aimY ** 2);
      const facing = Math.atan2(aimY, aimX);
      const [x, y] = pose(pet, { action: 'drag', attack: 1, side: 0, drag: 1, aimX, aimY, facing });
      if (previous) {
        const step = Math.hypot(x - previous[0], y - previous[1]);
        assert.ok(step < 7, pet + ' changed reach by ' + step + ' at ' + aimY);
      }
      assert.ok(Math.hypot(x, y) > 9, pet + ' crossed the face at ' + aimY);
      previous = [x, y];
    }
  }
});
