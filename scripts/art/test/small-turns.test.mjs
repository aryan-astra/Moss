import assert from 'node:assert/strict';
import test from 'node:test';
import { drawWoodland } from '../artists/woodland.js';
import { drawShore } from '../artists/shore.js';
import { drawWetland } from '../artists/wetlands.js';
import { drawVisitor } from '../artists/visitors.js';

const pets = {
  pipkin: drawWoodland, bramble: drawWoodland, hamster: drawShore, capybara: drawShore,
  hermit: drawShore, frog: drawWetland, axolotl: drawWetland,
};
const pose = {
  time: .5, stride: 0, travel: 0, sprint: 0, tilt: 0, sleep: 0, blink: 0,
  paw: 1, stretch: 0, curl: 0, purr: 0, drag: 0, aimX: 0, aimY: 0,
};
const noop = () => {};

function contact(draw, pet, frame) {
  let point;
  const c = new Proxy({
    createLinearGradient() { return { addColorStop: noop }; },
    anchor(kind, x, y) {
      if (kind === 'paw') point = [x, y];
    },
  }, { get: (target, name) => target[name] ?? noop });
  draw(c, frame, null, pet);
  assert.ok(point?.every(Number.isFinite), pet);
  return point;
}

// These artists report the final painted tip in ground coordinates.
// Hold the gesture clock still so the only motion comes from turning.
function tip(pet, side, facing, action, sweep) {
  const wave = action === 'wave';
  return contact(pets[pet], pet, { ...pose, facing, side, action, sweep, attack: wave ? 0 : 1,
    sit: wave ? 1 : 0, gazeX: .65 * Math.cos(facing), gazeY: .3 * Math.sin(facing) });
}

test('a waving or tapping paw turns with the shoulder through both profiles', () => {
  for (const pet of Object.keys(pets)) for (const side of [-1, 1]) {
    for (const [action, sweep] of [['wave', -1], ['wave', 1], [side > 0 ? 'right' : 'left', 0]]) {
      let last;
      for (let i = 0; i <= 120; i++) {
        const facing = Math.PI / 2 + i * Math.PI / 60;
        const [x, y] = tip(pet, side, facing, action, sweep);
        const label = pet + ' ' + action + ' at ' + i * 3 + ' degrees';
        if (!i) assert.ok(x * side > 8, label);
        if (i === 60) assert.ok(x * side < -8, label);
        if (last) assert.ok(Math.hypot(x - last[0], y - last[1]) < 3.5, label);
        last = [x, y];
      }
    }
  }
});

test('a two-handed catch stays above the brow when the target passes just off center', () => {
  for (const pet of ['nib', 'vesper', 'tamar', 'quire']) {
    for (const aimX of [-5, -4, -2.67, 0, 2.67]) {
      const [x, y] = contact(drawVisitor, pet, { ...pose, action: 'both', side: 0, attack: 1, drag: 1,
        facing: 1.84, aimX, aimY: -22.84, jump: 0, climb: 0, turn: 0, push: 0, lift: 0,
        gazeX: 0, gazeY: -1, sit: 0 });
      assert.ok(Math.hypot(x - aimX, y + 40.84) < 7, pet);
    }
  }
});
