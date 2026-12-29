import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import test from 'node:test';
import { runInNewContext } from 'node:vm';
import { breeds } from '../artists/breeds.js';
import { drawCompanion } from '../artists/companions.js';
import { forearm, forepaw, reachPose, shoulder, wristRoll } from '../artists/felines.js';

const source = new URL('../../../src/Moss.Windows/Art/Live/commands.js', import.meta.url);
const record = runInNewContext(readFileSync(source, 'utf8') + '\ncreateRecorder');
const cats = ['midnight', 'soot', 'snorlax', ...Object.keys(breeds)];
const base = {
  action: 'walk', time: .65, facing: Math.PI / 2, travel: 0, sprint: 0, stride: 0,
  sleep: 0, curl: 0, drag: 0, paw: 0, side: 1, stretch: 0, sit: 0, spin: 0, purr: 0,
  tilt: 0, gazeX: 0, gazeY: 0, blink: 0, dizzy: 0, attack: 0, aimX: 0, aimY: 0,
};

// Read the recorder's transformed coordinates so clothing or a missing
// canvas restore cannot accidentally move a paw or a headphone anchor.
const buffer = new Float64Array(65536);
const c = record(buffer);
function frame(id, changes, style = 'original') {
  const anchors = { head: [], foot: [], paw: [] };
  c.reset();
  const write = c.anchor;
  c.anchor = (kind, x, y, amount) => {
    const offset = c.finish() - 1;
    write(kind, x, y, amount);
    anchors[kind].push([...buffer.subarray(offset + 2, offset + 5)]);
  };
  try {
    drawCompanion(c, { ...base, ...changes }, id, style);
  } finally {
    c.anchor = write;
  }
  const n = c.finish();
  assert.ok(buffer.subarray(0, n).every(Number.isFinite), id);
  assert.equal(anchors.head.length, 1, id);
  assert.equal(anchors.paw.length, 1, id);
  assert.equal(anchors.foot.length, 4, id);
  return { head: anchors.head[0], paw: anchors.paw[0], feet: anchors.foot };
}

test('a held click keeps the same grip, wrist and head on every heading', () => {
  for (const id of cats) for (let i = 0; i < 8; i++) {
    const facing = Math.PI * i / 4;
    for (const side of [-1, 1]) {
      const pose = { facing, action: side === -1 ? 'left' : 'right', side,
        attack: 1, paw: 1, aimY: -23 };
      const hit = frame(id, pose);
      const grip = frame(id, { ...pose, action: 'drag', side: 0, drag: 1, supportPaw: side });
      assert.deepEqual(grip.head, hit.head, id);
      assert.deepEqual(grip.paw, hit.paw, id);
      assert.ok(hit.paw[1] > hit.head[1] + 6, id);
      assert.equal(hit.feet.filter(foot => foot[2] > .9).length, 3, id);
      const held = { ...pose, action: 'drag', side: 0, drag: 1 };
      assert.deepEqual(frame(id, held), frame(id, { ...held, action: 'both', drag: 0 }), id);
    }
  }
});

test('a low grip stays on a painted pad as the second paw joins during an upward pull', () => {
  for (const id of cats) for (let i = 0; i < 8; i++) {
    const facing = i * Math.PI / 4;
    const side = i % 2 ? -1 : 1;
    for (let k = 0; k <= 8; k++) {
      const pose = { action: 'drag', facing, side: 0, paw: 1, attack: 1, drag: k / 8,
        supportPaw: side * (1 - k / 8), aimX: 0, aimY: -23 };
      const { head, paw, feet } = frame(id, pose);
      // The foot anchor is on the underside of the pad. Compare the
      // cursor to its center, not to fur that happens to be behind it.
      const sole = id === 'midnight' ? 2.65 : 2.46;
      const gaps = feet.filter(f => f[2] < .01).map(([x, y]) => Math.hypot(x - paw[0], y - sole - paw[1]));
      assert.ok(Math.min(...gaps) < 2.35, id);
      if (k === 8) {
        assert.equal(gaps.length, 2, id);
        assert.ok(Math.max(...gaps) < 2.35, id);
        assert.ok(paw[1] > head[1] + 6, id);
      }
    }
  }
});

test('a reaching wrist stays below the face and within its foreleg span across the origin', () => {
  for (const side of [-1, 1]) for (const aimY of [-23, 0, 23]) {
    const hub = [0, -7], root = [side * 3, -7], nose = [0, -14];
    let previous;
    for (let i = -48; i <= 48; i++) {
      const foot = [3, -2];
      const pose = reachPose({ ...base, side, attack: 1, aimX: i / 2, aimY });
      forepaw(pose, root, nose, foot, side, 1, hub);
      assert.ok(Math.hypot(foot[0] - root[0], foot[1] - root[1]) <= 16.34);
      assert.ok(foot[1] > nose[1] + 8);
      if (previous) assert.ok(Math.hypot(foot[0] - previous[0], foot[1] - previous[1]) < 2);
      previous = foot;
    }
  }
});

test('shoulders, elbows, wrists and paws stay on their anatomical side throughout a turn', () => {
  for (let i = 0; i < 72; i++) {
    const facing = i * Math.PI / 36;
    const pose = reachPose({ ...base, facing, action: 'both', side: 0, paw: 1, attack: 1, aimY: -23 });
    for (const width of [2.98, 3.36]) {
      const hub = [10 * Math.cos(facing), -9 + 3 * Math.sin(facing)];
      const nose = [11 * Math.cos(facing), -19 + 3.5 * Math.sin(facing)];
      const arms = [-1, 1].map(s => {
        const root = shoulder(hub, facing, s, width);
        const foot = [0, 0];
        forepaw(pose, root, nose, foot, s, 1, hub);
        const dx = foot[0] - root[0], dy = foot[1] - root[1], span = Math.hypot(dx, dy);
        assert.ok(span <= 16.34);
        const [elbow, wrist] = forearm(root, foot, facing, s, 1, .4, pose.press);
        const joint = (t, bend) => [root[0] + t * dx + dy * bend / span, root[1] + t * dy - dx * bend / span];
        return [root, joint(.5, elbow), joint(.77, wrist), foot];
      });
      for (let j = 0; j < 4; j++) {
        const [a, b] = [arms[0][j], arms[1][j]];
        const apart = (b[0] - a[0]) * Math.sin(facing) - (b[1] - a[1]) * Math.cos(facing);
        assert.ok(apart > 2.5, `heading ${i}, joint ${j}, separation ${apart}`);
      }
    }
  }
});

test('both wrists touch the cursor for low, lateral and overhead drags', () => {
  for (const id of ['snorlax', 'midnight']) for (let i = 0; i < 12; i++) {
    const facing = i * Math.PI / 6;
    for (let j = 0; j < 16; j++) {
      const angle = j * Math.PI / 8;
      const { feet, paw } = frame(id, { action: 'drag', facing, side: 0, paw: 1, attack: 1, drag: 1,
        aimX: 23 * Math.cos(angle), aimY: 23 * Math.sin(angle) });
      const hands = feet.filter(f => f[2] === 0);
      assert.equal(hands.length, 2);
      for (const [x, y] of hands) {
        const gap = Math.hypot(x - paw[0], y - (id === 'midnight' ? 2.65 : 2.46) - paw[1]);
        assert.ok(gap <= 2.18, `${id} heading ${i} aim ${j} gap ${gap}`);
      }
    }
  }
});

test('a moving grip stretches ahead while the hind paws take turns trailing behind', () => {
  for (const id of ['snorlax', 'midnight', 'munchkin']) for (const x of [-1, 1]) {
    const trailing = new Set();
    for (let i = 0; i < 32; i++) {
      const stride = i * Math.PI / 16;
      const hind = [];
      const plant = (front, side, toe, lift) => {
        if (!front) hind.push({ side, along: toe[0] * x, lift });
      };
      const pose = { action: 'drag', facing: x > 0 ? 0 : Math.PI, side: 0, paw: 1, attack: 1,
        drag: 1, aimX: 0, aimY: -23, travel: 1, sprint: 1, stride, strideDistance: 48, plant };
      const { head, paw } = frame(id, pose);
      assert.ok((paw[0] - head[0]) * x > 11, id);
      assert.ok(paw[1] > head[1] + 4, id);
      assert.equal(hind.length, 2, id);
      for (const foot of hind) if (foot.along < -14 && foot.lift > .5 && hind.some(f => !f.lift))
        trailing.add(foot.side);
    }
    assert.equal(trailing.size, 2, id);
  }
});

test('the pads cup a frontal grip only as both paws arrive, including in mittens', () => {
  for (const mittens of [true, false]) for (const side of [-1, 1]) {
    const pose = reachPose({ ...base, action: 'drag', side: 0, attack: 1, drag: 1, mittens });
    const roll = supportPaw => wristRoll({ ...pose, supportPaw }, side, 0, 6, 0, 0, 1);
    assert.equal(Math.abs(roll(side)), 0);
    const inward = side * (mittens ? 1 : -1);
    assert.ok(roll(side * .5) * inward > 0);
    assert.ok(roll(0) * inward > roll(side * .5) * inward);
  }
});

test('paw pads rotate out of sight in profile and from behind', () => {
  const fill = c.fill;
  try {
    for (const id of ['snorlax', 'midnight']) for (const facing of [0, Math.PI / 2, Math.PI, 1.5 * Math.PI]) {
      let pads = 0;
      c.fill = () => {
        if (c.globalAlpha > .05 && c.fillStyle === (id === 'midnight' ? '#ffca58' : '#f4828e')) pads++;
        fill();
      };
      frame(id, { action: 'both', facing, side: 0, paw: 1, attack: 1, aimY: -23 });
      assert.equal(pads, facing === Math.PI / 2 ? 8 : 0, id);
    }
  } finally {
    c.fill = fill;
  }
});

test('the toe cancels the projected ground motion during each stance', () => {
  for (const id of ['midnight', 'snorlax']) for (let j = 0; j < 8; j++) {
    const facing = Math.PI * j / 4;
    for (const sprint of [0, 1]) {
      const strideDistance = 24 + 24 * sprint;
      let planted = 0, previous;
      for (let i = 0; i <= 16; i++) {
        const stride = Math.PI * i / 8;
        const { paw } = frame(id, { facing, travel: 1, sprint, stride, strideDistance });
        const distance = i * strideDistance / 16;
        const x = paw[0] + Math.cos(facing) * distance;
        const y = paw[1] + .62 * Math.sin(facing) * distance;
        if (previous && Math.hypot(x - previous[0], y - previous[1]) < .01) planted++;
        previous = [x, y];
      }
      assert.ok(planted >= (sprint ? 2 : 6) && planted <= 12, id);
    }
  }
});

test('climbing alternates the paws without losing clothing or foot anchors', () => {
  for (const id of cats) for (const style of ['original', 'anime']) {
    const climb = { climb: 1, facing: .25, travel: 1, paw: .8, lift: 1 };
    const start = frame(id, climb, style);
    assert.ok(start.feet.every(foot => foot[2] === 0), id);
    assert.notDeepEqual(frame(id, { ...climb, stride: Math.PI }, style).paw, start.paw, id);
    for (const outfit of [1, 2, 3]) {
      assert.deepEqual(frame(id, { ...climb, outfit, mittens: true, beat: 1 }, style), start, id);
    }
  }
});
