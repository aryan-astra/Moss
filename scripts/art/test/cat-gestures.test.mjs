import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import test from 'node:test';
import { runInNewContext } from 'node:vm';
import { drawCompanion } from '../artists/companions.js';

const source = new URL('../../../src/Moss.Windows/Art/Live/commands.js', import.meta.url);
const record = runInNewContext(readFileSync(source, 'utf8') + '\ncreateRecorder');
const base = {
  time: .87, facing: Math.PI / 2, planned: true, side: 0, paw: 1, attack: 1,
  travel: 0, sprint: 0, stride: 0, sleep: 0, curl: 0, drag: 0, stretch: 0, sit: 0,
  spin: 0, purr: 0, tilt: 0, gazeX: 0, gazeY: 0, blink: 0, dizzy: 0, aimX: 0, aimY: 0,
};

// Inspect transformed anchors from the same single-outline pass as the desktop.
function frame(pet, changes) {
  const data = new Float64Array(65536);
  const c = record(data), write = c.anchor;
  const anchors = { head: [], paw: [], foot: [] };
  c.singleOutline = true;
  c.anchor = (name, ...args) => {
    const at = c.finish() - 1;
    write(name, ...args);
    anchors[name].push([...data.subarray(at + 2, at + 5)]);
  };
  drawCompanion(c, { ...base, ...changes }, pet, 'original');
  assert.ok(data.subarray(0, c.finish()).every(Number.isFinite));
  assert.equal(anchors.foot.length, 4);
  return { head: anchors.head[0], paw: anchors.paw[0], feet: anchors.foot };
}

test('a three-quarter catch stays in front of the chin and preserves both supporting feet', () => {
  for (const pet of ['snorlax', 'midnight', 'munchkin']) for (const sign of [-1, 1]) {
    for (const [angle, time, aimY] of [[34, .87, -42], [29, 2.37, -34.5]]) {
      const pose = { action: 'drag', time, drag: 1, aimX: sign * 14, aimY,
        facing: Math.PI / 2 - sign * angle * Math.PI / 180 };
      const { head, paw, feet } = frame(pet, pose);
      assert.ok((paw[0] - head[0]) * sign > 9, pet);
      assert.ok(paw[1] > head[1] + 6, pet);
      const support = feet.filter(f => f[2] > .9);
      assert.equal(support.length, 2);
      const low = frame(pet, { ...pose, aimY: 18 });
      assert.ok(low.paw[1] > low.head[1] + 10, pet);
      assert.ok(low.paw[1] > paw[1] + 2 && low.head[1] > head[1] + 1, pet);
      assert.equal(low.feet.filter(f => f[2] > .9).length, 2);
    }
  }
});

test('unaimed taps follow opposite shoulders and speech leaves a paw planted', () => {
  for (const pet of ['snorlax', 'midnight']) {
    const left = frame(pet, { action: 'left', side: -1 });
    const right = frame(pet, { action: 'right', side: 1 });
    assert.ok(left.paw[0] < -10 && right.paw[0] > 10, pet);
    const speak = { action: 'speak', side: 1, paw: 0, attack: 0 };
    const rest = frame(pet, { ...speak, time: 0 });
    const accent = frame(pet, { ...speak, time: .5 });
    assert.ok(accent.paw[1] < rest.paw[1] - 5, pet);
    assert.equal(accent.feet.filter(f => f[2] > .9).length, 3);
  }
});

test('a wave keeps moving in profile and clears the eyes on either turn', () => {
  for (const pet of ['snorlax', 'midnight']) for (const angle of [-90, -34, 0, 34, 90]) {
    const wave = { action: 'wave', side: 1, sit: 1, attack: 0, facing: (90 - angle) * Math.PI / 180 };
    const start = frame(pet, { ...wave, sweep: -1 });
    const end = frame(pet, { ...wave, sweep: 1 });
    assert.ok(Math.hypot(start.paw[0] - end.paw[0], start.paw[1] - end.paw[1]) > 1, pet);
    for (const { paw, head } of [start, end]) {
      assert.ok(Math.hypot((paw[0] - head[0]) / 11.3, (paw[1] - head[1]) / 7.28) >= 1, pet);
    }
  }
});

// Sample the actual native dance clock, including its full-body turn
// for upright species and its reduced-motion guard.
const desktop = new URL('desktop.js', source);
let sampled;
const mossArt = {
  petNames: ['snorlax'], createFooting() {},
  drawCompanion(c, p) { sampled = p; },
};
const { mossBuffer, mossFrame } = runInNewContext(
  readFileSync(source, 'utf8') + readFileSync(desktop, 'utf8') + '\n({ mossBuffer, mossFrame })', { mossArt });

test('the seated yawn keeps the lids closed as sleep takes over', () => {
  for (let i = 9; i <= 20; i++) {
    const u = i / 20;
    const d = (u - .4) / .6;
    mossBuffer.fill(0, 0, 39);
    mossBuffer.set([23, 14 + u, u], 2);
    mossBuffer[38] = d * d * (3 - 2 * d);
    mossFrame();
    assert.equal(sampled.sit, 1);
    assert.equal(sampled.sleep, 0);
    assert.equal(sampled.stretch, 0);
    assert.equal(sampled.blink, 1);
    if (i === 20) assert.ok(sampled.nod > 1 && sampled.yawn === 0);
  }
});

function dance(heading, progress, still = false) {
  mossBuffer.fill(0, 0, 39);
  mossBuffer.set([18, progress * 3.15, progress, heading], 2);
  mossBuffer[13] = +still;
  mossFrame();
  return sampled;
}

test('the dance alternates low taps over three stationary feet and nods toward the supporting paw', () => {
  for (const pet of ['snorlax', 'midnight', 'munchkin', 'sphynx']) {
    for (const heading of [0, Math.PI / 2, Math.PI, -Math.PI / 2]) {
      const start = frame(pet, dance(heading, 0));
      for (let i = 1; i <= 32; i++) {
        const { head, paw, feet } = frame(pet, dance(heading, i / 128));
        const support = feet.filter(f => f[2] > .999);
        assert.equal(support.length, i % 16 ? 3 : 4, pet);
        for (const [x, y] of support)
          assert.ok(start.feet.some(f => Math.hypot(x - f[0], y - f[1]) < .01), pet);
        assert.ok(Math.abs(head[1] - start.head[1]) < 3.5, pet);
        if (i % 16 === 8) {
          assert.ok(paw[1] > head[1] + 8, pet);
          if (heading === 0) {
            const side = i === 8 ? 1 : -1;
            assert.ok(side * paw[0] > 5 && side * head[0] < -1, pet);
          }
        }
      }
    }
  }
});

test('reduced motion leaves the dance still with all four paws down', () => {
  const rest = dance(.7, 0, true);
  for (const progress of [.0625, .1875, .48, .91]) assert.deepEqual(dance(.7, progress, true), rest);
  for (const pet of ['midnight', 'snorlax']) {
    const start = frame(pet, rest);
    assert.ok(start.feet.every(f => f[2] === 1), pet);
    assert.deepEqual(frame(pet, { ...rest, stride: Math.PI, paw: 1 }), start);
  }
});
