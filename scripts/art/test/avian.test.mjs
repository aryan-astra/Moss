import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import test from 'node:test';
import { runInNewContext } from 'node:vm';
import { drawDuck } from '../artists/duck.js';
import { drawPond } from '../artists/pond.js';
import { drawSongbird } from '../artists/songbirds.js';

const birds = { lark: drawSongbird, ayush: drawSongbird, waffle: drawPond,
  puck: drawPond, skipper: drawPond, ducky: drawDuck };
const fliers = ['lark', 'ayush', 'waffle', 'skipper', 'ducky'];
const source = new URL('../../../src/Moss.Windows/Art/Live/commands.js', import.meta.url);
const record = runInNewContext(readFileSync(source, 'utf8') + '\ncreateRecorder');
const buffer = new Float64Array(65536);
const c = record(buffer);
const anchor = c.anchor;
const { beginPath, bezierCurveTo, fill } = c;
const held = { action: 'drag', aimY: -23, side: 0, drag: 1, paw: 1, attack: 1 };
const tau = 2 * Math.PI;

function frame(pet, options, outlines) {
  const points = { head: [], foot: [], paw: [] };
  c.reset();
  // Inspect actual curve endpoints independently of the artist's reported
  // anchor. During a hold the two wing outlines are the last gradient fills.
  let vertices;
  c.beginPath = outlines ? () => { vertices = []; beginPath(); } : beginPath;
  c.bezierCurveTo = outlines ? (...args) => {
    bezierCurveTo(...args);
    const end = c.finish() - 1;
    vertices.push({ x: buffer[end - 2], y: buffer[end - 1] });
  } : bezierCurveTo;
  c.fill = outlines ? () => {
    if (c.fillStyle.stops && vertices.length) outlines.push(vertices);
    fill();
  } : fill;
  c.anchor = (kind, x, y, weight) => {
    // The recorder applies all body transforms, including the canary scale.
    const start = c.finish() - 1;
    anchor(kind, x, y, weight);
    points[kind].push({ x: buffer[start + 2], y: buffer[start + 3], weight });
  };
  const p = { action: 'idle', time: .3, facing: Math.PI / 2, stride: 0, travel: 0, sprint: 0,
    turn: 0, push: 0, jump: 0, climb: 0, lift: 0, gazeX: 0, gazeY: 0, sleep: 0,
    blink: 0, tilt: 0, aimX: 0, aimY: 0, attack: 0, paw: 0, side: 1, sit: 0,
    stretch: 0, curl: 0, spin: 0, purr: 0, dizzy: 0, drag: 0, ...options };
  birds[pet](c, p, null, pet);
  const count = c.finish();
  assert.ok(buffer.subarray(0, count).every(Number.isFinite), pet);
  assert.equal(points.paw.length, 1, pet);
  assert.equal(points.head.length, 1, pet);
  assert.equal(points.foot.length, 2, pet);
  return { paw: points.paw[0], head: points.head[0], feet: points.foot };
}

test('an overhead hold lifts both feet, moves without stride, and keeps the grip centered', () => {
  for (const pet in birds) {
    const rest = frame(pet, {});
    const kicks = [];
    for (let i = 0; i < 30; i++) {
      const { feet, head, paw } = frame(pet, { ...held, time: i / 60 });
      assert.ok(feet.every(f => f.weight === 0 && f.y < -3), pet);
      assert.ok(head.y < rest.head.y - 2, pet);
      assert.ok(Math.abs(paw.x) < 2 && paw.y < -30, pet);
      kicks.push(feet[0].y - feet[1].y);
    }
    assert.ok(Math.max(...kicks) - Math.min(...kicks) > 4, pet);
  }
});

test('the cursor touches a painted feather throughout pickup and both once closed', () => {
  for (const pet in birds) for (const lead of [-1, 1]) {
    for (let i = 0; i < 18; i++) {
      const outlines = [];
      const supportPaw = lead * Math.max(0, 1 - i / 8);
      const { paw } = frame(pet, { ...held, supportPaw, time: i / 30,
        facing: i * .45, aimX: lead * 5, aimY: -22 }, outlines);
      const distances = outlines.slice(-2).map(vertices => Math.min(...vertices.map(v =>
        Math.hypot(v.x - paw.x, v.y - paw.y))));
      if (!supportPaw) assert.equal(distances.length, 2, pet);
      assert.ok(Math.min(...distances) < 1.1, pet + ' grip is between open wings');
      if (!supportPaw) assert.ok(Math.max(...distances) < 1.75, pet + ' missed the catch');
    }
  }
});

test('no bird braces on a wall and Puck counterbalances each planted step', () => {
  for (const pet in birds) {
    const walk = { action: 'walk', travel: 1, stride: .53, flying: 0 };
    const normal = frame(pet, walk);
    assert.deepEqual(frame(pet, { ...walk, climb: 1, wallSide: -1 }), normal, pet);
    assert.ok(normal.feet.some(f => f.weight === 1), pet);
  }
  const step = stride => frame('puck', { action: 'walk', travel: 1, flying: 1, stride });
  const a = step(.53), b = step(.53 + Math.PI);
  assert.ok(a.feet[0].weight !== b.feet[0].weight);
  assert.ok(Math.hypot(a.paw.x - b.paw.x, a.paw.y - b.paw.y) > 2);
});

test('a raised or crossing swipe ends on a painted tip within anatomical reach', () => {
  for (const pet in birds) for (const side of [-1, 1]) {
    const strike = { action: side === 1 ? 'right' : 'left', side, paw: 1, attack: 1 };
    const near = frame(pet, { ...strike, aimX: 20 * side });
    const across = frame(pet, { ...strike, aimX: -20 * side });
    const high = frame(pet, { ...strike, aimY: -23 });
    assert.ok(near.paw.x * side > 16 && near.paw.x * side <= 20.1, pet);
    assert.ok(across.paw.x * side < -12 && across.paw.x * side > -21, pet);
    assert.ok(high.paw.y < -31 && high.paw.y >= -42, pet);
  }
});

test('a second wing joins from either side with one contact throughout', () => {
  for (const pet in birds) for (const lead of [-1, 1]) {
    let last;
    for (let i = 0; i <= 30; i++) {
      const { paw } = frame(pet, { ...held, supportPaw: lead * (1 - i / 30),
        facing: .57, aimX: lead * 8, aimY: -19, outfit: 1, mittens: true });
      if (last) assert.ok(Math.hypot(paw.x - last.x, paw.y - last.y) < 2, pet);
      last = paw;
    }
  }
});

test('both and drag preserve lateral reach while keeping a high catch above the face', () => {
  for (const pet in birds) for (const action of ['both', 'drag']) {
    const pose = { ...held, action, drag: action === 'drag' ? 1 : 0 };
    const left = frame(pet, { ...pose, aimX: -20, aimY: 0 });
    const right = frame(pet, { ...pose, aimX: 20, aimY: 0 });
    const high = frame(pet, pose);
    assert.ok(left.paw.x < -16 && right.paw.x > 16, pet);
    assert.ok(high.head.y - high.paw.y > 8, pet);
  }
});

test('flight releases both feet, opens the wing and loops without a reset', () => {
  for (const pet of fliers) {
    const sample = stride => frame(pet, { action: 'run', flying: 1, travel: 1,
      sprint: 1, lift: 0, stride });
    const high = sample(1.19), low = sample(4.33), next = sample(1.19 + tau);
    assert.ok(high.feet.every(f => f.weight === 0), pet);
    assert.ok(low.paw.y - high.paw.y > 20, pet);
    assert.ok(Math.abs(high.paw.x) > 15, pet);
    assert.ok(Math.abs(high.paw.y - next.paw.y) < 1e-8, pet);
  }
});

test('lift and landing blend from the actual footfall at every flight weight', () => {
  for (const pet of fliers) {
    let prev;
    for (let i = 0; i <= 40; i++) {
      const flying = i / 40;
      const pose = frame(pet, { action: 'run', travel: 1, sprint: 1, flying, lift: 1, stride: 1.19 });
      assert.ok(pose.feet.some(f => Math.abs(f.weight - (1 - flying)) < 1e-8), pet);
      if (prev) {
        assert.ok(Math.hypot(pose.paw.x - prev.paw.x, pose.paw.y - prev.paw.y) < 1.1, pet);
        assert.ok(Math.abs(pose.head.y - prev.head.y) < .4, pet);
      }
      prev = pose;
    }
  }
});

test('cruising includes a level, outstretched glide while the wingbeat continues', () => {
  for (const pet of fliers) {
    let gliding = 0;
    for (let i = 0; i < 40; i++) {
      const sample = stride => frame(pet, { action: 'run', time: i / 20, flying: 1, travel: 1, sprint: 1, stride });
      const { paw } = sample(1.19), low = sample(4.33).paw;
      if (Math.abs(paw.y - low.y) < 1 && Math.abs(paw.x) > 21) gliding++;
    }
    assert.ok(gliding >= 3 && gliding < 20, pet);
  }
});

test('both tips stay extended and stable through vertical headings', () => {
  for (const pet of fliers) for (const side of [-1, 1]) for (const vertical of [-1, 1]) {
    for (const stride of [1.2, 3, 4.3, 5.9]) {
      const sample = turn => frame(pet, { action: 'run', flying: 1, travel: 1,
        sprint: 1, facing: vertical * Math.PI / 2 + turn, stride, side });
      const a = sample(-.001), b = sample(.001);
      assert.ok(a.paw.x * side > 15, pet);
      assert.ok(Math.hypot(a.paw.x - b.paw.x, a.paw.y - b.paw.y) < .1, pet);
      assert.ok(a.feet.every(f => f.weight === 0 && f.y < -8), pet);
    }
  }
});

test('grounded steps and beat reactions preserve the planted foot', () => {
  for (const pet in birds) {
    const sample = (t, beat) => frame(pet, { action: 'walk', facing: .75,
      travel: 1, stride: t * tau, beat });
    const start = sample(.15, 0), end = sample(.152, 1);
    assert.ok(start.feet.some(f => f.weight === 1), pet);
    start.feet.forEach((foot, i) => {
      const next = end.feet[i];
      if (foot.weight !== 1 || next.weight !== 1) return;
      const dx = next.x - foot.x + 24 * .002 * Math.cos(.75);
      const dy = next.y - foot.y + 24 * .002 * .62 * Math.sin(.75);
      assert.ok(Math.hypot(dx, dy) < 1e-6, pet);
    });
  }
});
