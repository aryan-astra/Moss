import { test } from 'node:test';
import assert from 'node:assert/strict';
import { drawBear } from '../artists/bears.js';
import { drawShore } from '../artists/shore.js';

const residents = ['maple', 'boba', 'capybara', 'hamster', 'hermit'];
const still = {
  time: .5, facing: Math.PI / 2, travel: 0, sprint: 0, stride: 0, gazeX: 0, gazeY: 0,
  spin: 0, tilt: 0, curl: 0, stretch: 0, blink: 0, purr: 0, sleep: 0, sit: 0,
  action: 'idle', side: 1, paw: 0, attack: 0, drag: 0,
};
const held = { action: 'drag', side: 0, paw: 1, attack: 1, drag: 1, aimX: 0, aimY: -23 };
const noop = () => {};

function project(id, pose) {
  const stack = [], feet = [], hands = [], heads = [], shapes = [];
  let x = 0, y = 0, a = 1, b = 0, c = 0, d = 1;
  const ctx = new Proxy({
    save() { stack.push([a, b, c, d, x, y]); },
    restore() { [a, b, c, d, x, y] = stack.pop(); },
    translate(u, v) { x += u * a + v * c; y += u * b + v * d; },
    rotate(t) {
      const co = Math.cos(t), si = Math.sin(t);
      [a, b, c, d] = [a * co + c * si, b * co + d * si, c * co - a * si, d * co - b * si];
    },
    scale(u, v) { a *= u; b *= u; c *= v; d *= v; },
    ellipse(u, v) { shapes.push(x + a * u + c * v, y + b * u + d * v); },
    createLinearGradient() { return { addColorStop: noop }; },
    anchor(kind, u, v, w) {
      const pt = { x: x + u * a + v * c, y: y + u * b + v * d, w };
      (kind === 'paw' ? hands : kind === 'foot' ? feet : heads).push(pt);
    },
  }, { get: (obj, key) => obj[key] ?? noop });
  const draw = id === 'maple' || id === 'boba' ? drawBear : drawShore;
  draw(ctx, Object.freeze({ ...still, ...pose }), null, id);
  assert.equal(stack.length, 0);
  assert.equal(hands.length, 1, id);
  assert.equal(heads.length, 1, id);
  assert.equal(feet.length, id === 'hermit' ? 6 : 4, id);
  assert.ok(shapes.every(Number.isFinite), id);
  return { hand: hands[0], head: heads[0], feet, shapes };
}

test('a grip crosses straight overhead without exchanging wrists or jolting the head', () => {
  for (const id of residents) for (const facing of [0, Math.PI / 2, -1.8]) {
    const left = project(id, { ...held, facing, aimX: -.01 });
    const right = project(id, { ...held, facing, aimX: .01 });
    assert.ok(left.hand.y < left.head.y - 5, id);
    for (const part of ['head', 'hand']) {
      const a = left[part], b = right[part];
      assert.ok(Math.hypot(a.x - b.x, a.y - b.y) < .12, id + ' ' + part);
    }
  }
});

test('holding and listening leave weight on the same grounded feet', () => {
  for (const id of residents) {
    const a = project(id, held);
    const b = project(id, { ...held, time: 1.04 });
    const soles = frame => frame.feet.filter(f => f.w > .98);
    assert.ok(soles(a).length >= 2, id);
    assert.ok(soles(a).every(f => Math.abs(f.y) < 2.1), id);
    assert.deepEqual(soles(a), soles(b), id);
    const pulse = project(id, { ...held, beat: 1 });
    assert.deepEqual(soles(a), soles(pulse), id);
    assert.notDeepEqual(a.shapes, pulse.shapes, id);
    const dressed = project(id, { ...held, outfit: 1, mittens: true });
    assert.deepEqual(a.hand, dressed.hand, id);
    assert.deepEqual(soles(a), soles(dressed), id);
  }
});

test('the first paw remains in place when a press becomes a grip', () => {
  for (const id of residents) for (const side of [-1, 1]) {
    const first = project(id, { ...held, action: side < 0 ? 'left' : 'right', drag: 0, side });
    const grip = project(id, { ...held, supportPaw: side });
    assert.deepEqual(grip.hand, first.hand, id);
  }
});

test('the reported grip stays between the painted pads as the second paw joins', () => {
  for (const id of residents) {
    if (id === 'hermit') continue;
    const sole = id === 'maple' || id === 'boba' ? 3.12 : 2.14;
    for (const facing of [0, .84, -1.4, Math.PI]) for (const supportPaw of [-.6, 0, .6]) {
      const { hand, feet } = project(id, { ...held, aimX: 20, aimY: 0, facing, supportPaw });
      const [a, b] = feet.filter(f => f.w < 1);
      const x = (a.x * (1 - a.w) + b.x * (1 - b.w)) / (2 - a.w - b.w);
      const y = (a.y * (1 - a.w) + b.y * (1 - b.w)) / (2 - a.w - b.w) - sole;
      assert.ok(Math.hypot(hand.x - x, hand.y - y) < 1e-7, id);
    }
  }
});

test('ascending and descending grip the same wall without casting grounded foot shadows', () => {
  for (const id of residents) for (const wallSide of [-1, 1]) {
    const at = t => project(id, {
      action: 'walk', climb: 1, lift: 1, paw: .8, travel: 1, wallSide,
      facing: Math.PI / 2 - wallSide * 1.32, stride: Math.PI * 2 * t,
    }).feet;
    for (const t of [.08, .32, .58, .81]) {
      const a = at(t);
      assert.ok(a.every(f => f.w === 0 && f.x * wallSide > 0), id);
      for (const delta of [-.002, .002]) {
        const b = at(t + delta);
        const pinned = b.filter((f, i) => Math.hypot(f.x - a[i].x, f.y - a[i].y - 72 * delta / 2.36) < 1e-7);
        assert.ok(pinned.length >= 2, id + ' lost its wall grip');
      }
    }
  }
});
