import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import test from 'node:test';
import { runInNewContext } from 'node:vm';
import { drawInky } from '../artists/inky.js';
import { drawWetland } from '../artists/wetlands.js';

// Use the desktop recorder so a contact test also exercises the real artists
// and their drawing primitives, before any window placement compensation.
const script = new URL('../../../src/Moss.Windows/Art/Live/commands.js', import.meta.url);
const recorder = runInNewContext(readFileSync(script, 'utf8') + '\ncreateRecorder');
const buffer = new Float64Array(65536);
const c = recorder(buffer);
const anchor = c.anchor;
const translate = c.translate;
let tips, raised;
c.anchor = (kind, x, y, size) => {
  if (kind === 'paw') tips.push([x, y]);
  anchor(kind, x, y, size);
};
c.translate = (x, y) => {
  // In a frontal high hold only the webbed fingertips and their mittens
  // translate above the brow. Inky's mittens sit on the suction cups.
  if (y < -31) raised.push([x, y]);
  translate(x, y);
};

function frame(pet, change) {
  tips = [];
  raised = [];
  c.reset();
  const p = {
    action: 'idle', time: .3, facing: Math.PI / 2, stride: 0, travel: 0, sprint: 0,
    turn: 0, push: 0, jump: 0, climb: 0, lift: 0, gazeX: 0, gazeY: 0, sleep: 0,
    blink: 0, tilt: 0, aimX: 0, aimY: 0, attack: 0, paw: 0, side: 1, sit: 0,
    stretch: 0, curl: 0, spin: 0, purr: 0, dizzy: 0, drag: 0, ...change
  };
  const paint = pet === 'inky' ? drawInky : drawWetland;
  paint(c, p, null, pet);
  const count = c.finish();
  assert.ok(buffer.subarray(0, count).every(Number.isFinite));
  assert.equal(tips.length, 1);
  return { x: tips[0][0], y: tips[0][1], count, raised };
}

test('Inky reaches past the amphibians without shifting the window', () => {
  for (const side of [-1, 1]) {
    const tap = { action: side < 0 ? 'left' : 'right', side, attack: 1, paw: 1 };
    const far = frame('inky', { ...tap, aimX: 40 * side });
    assert.ok(far.x * side > 36 && far.x * side < 42);
    for (const pet of ['axolotl', 'frog']) {
      const near = frame(pet, { ...tap, aimX: 23 * side });
      assert.ok(near.x * side > 14 && near.x * side < 24);
    }
    const high = frame('inky', { ...tap, aimY: -40 });
    assert.ok(high.y < -50 && high.y >= -56);
  }
});

test('wall holds are fixed on each side during both ascent and descent', () => {
  for (const wallSide of [-1, 1]) {
    for (const direction of [-1, 1]) {
      let previous, changes = 0;
      for (let i = 0; i <= 128; i++) {
        const t = direction * i / 128;
        const hold = frame('inky', { action: 'walk', travel: 1, climb: 1, lift: 1,
          stride: t * Math.PI * 2, planned: true, wallSide });
        assert.ok(Math.abs(2.36 * hold.x - 33 * wallSide) < 1e-6);
        const world = 2.36 * hold.y - 53 * t;
        if (previous != null && Math.abs(world - previous) > 1e-6) {
          assert.ok(Math.abs(world - previous + direction * 26.5) < 1e-6);
          changes++;
        }
        previous = world;
      }
      assert.equal(changes, 2);
    }
  }
});

test('a drag starts on the same painted tip as the preceding tap', () => {
  for (const pet of ['inky', 'frog', 'axolotl']) {
    for (const side of [-1, 1]) {
      const target = { attack: 1, paw: 1, aimX: side * 21 };
      const tap = frame(pet, { ...target, action: side === 1 ? 'right' : 'left', side });
      const drag = frame(pet, { ...target, action: 'drag', drag: 1, side: 0, supportPaw: side });
      assert.ok(Math.hypot(tap.x - drag.x, tap.y - drag.y) < .1, pet);
      for (const outfit of [1, 2, 3]) {
        const dressed = frame(pet, { ...target, action: 'drag', drag: 1, side: 0,
          supportPaw: side, outfit, mittens: true, thread: 2, beat: 1 });
        assert.ok(dressed.count > drag.count);
        assert.ok(Math.hypot(drag.x - dressed.x, drag.y - dressed.y) < .1, pet);
      }
    }
  }
});

test('the cursor stays on a raised pad as the other hand closes overhead', () => {
  for (const pet of ['inky', 'frog', 'axolotl']) {
    for (const lead of [-1, 1]) {
      for (let i = 0; i <= 24; i++) {
        const join = i / 24;
        const hold = frame(pet, { action: 'drag', side: 0, supportPaw: lead * (1 - join),
          drag: join, attack: 1, paw: 1, mittens: true, aimY: pet === 'inky' ? -40 : -23 });
        const gap = Math.min(...hold.raised.map(([x, y]) => Math.hypot(x - hold.x, y - hold.y)));
        assert.ok(gap < 5, pet + ' contact drift at ' + join + ': ' + gap);
        if (join === 1) {
          const left = Math.min(...hold.raised.map(([x]) => x));
          const right = Math.max(...hold.raised.map(([x]) => x));
          assert.ok(left < 0 && right > 0 && right - left < 8, pet + ' hands stayed open');
        }
      }
    }
  }
});
