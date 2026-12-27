import assert from 'node:assert/strict';
import { test } from 'node:test';
import { drawCanid } from '../artists/canids.js';
import { hounds } from '../artists/hounds.js';

const pets = Object.keys(hounds);
const tau = Math.PI * 2;
const rest = {
  action: 'idle', facing: Math.PI / 2, time: .4, stride: 0, travel: 0, sprint: 0,
  sleep: 0, curl: 0, drag: 0, paw: 0, side: 0, gazeX: 0, gazeY: 0,
  purr: 0, blink: 0, tilt: 0, sit: 0, stretch: 0,
};

// The first transform after reporting each sole is the socket from which
// its leg is painted. Inspect that geometry as well as the final anchor.
function frame(pet, pose) {
  const feet = [], contacts = [];
  let sole;
  const noop = () => {};
  const context = new Proxy({
    anchor(kind, x, y, pressure) {
      if (kind === 'foot') {
        sole = { x, y: y - 2.57, pressure };
        feet.push(sole);
      } else if (kind === 'paw') contacts.push({ x, y });
    },
    translate(x, y) {
      if (sole) {
        sole.root = { x, y };
        sole = null;
      }
    },
  }, { get: (object, key) => object[key] ?? noop });
  drawCanid(context, { ...rest, ...pose }, null, pet);
  assert.equal(feet.length, 4);
  assert.equal(contacts.length, 1);
  return { feet, contact: contacts[0] };
}

const distance = (a, b) => Math.hypot(a.x - b.x, a.y - b.y);

test('canids plant the rear pair and keep both shoulders together throughout a grip', () => {
  for (const pet of pets) for (let i = 0; i < 12; i++) {
    const facing = tau * i / 12;
    for (let j = 0; j < 8; j++) {
      const aimX = 23 * Math.sin(tau * j / 8), aimY = 23 * Math.cos(tau * j / 8);
      const { feet, contact } = frame(pet, { facing, aimX, aimY, action: 'drag', drag: 1, attack: 1, paw: 1 });
      const hands = feet.filter(f => !f.pressure);
      assert.equal(hands.length, 2);
      const [a, b] = hands;
      assert.ok(distance(a.root, b.root) < 7, pet + ' dislocated a shoulder');
      for (const hand of hands) assert.ok(distance(hand.root, hand) <= hounds[pet].original.span + 1e-6, pet);
      assert.ok(distance(contact, { x: (a.x + b.x) / 2, y: (a.y + b.y) / 2 }) < 1e-6, pet);
      if (j === 4) assert.ok(contact.y < -32 && Math.abs(a.x - b.x) > 8, pet + ' failed to reach overhead');
    }
  }
});

test('the joining paw takes weight progressively and music never shifts a planted toe', () => {
  for (const pet of pets) {
    const stance = frame(pet, rest);
    assert.deepEqual(frame(pet, { beat: 1 }).feet, stance.feet);
    for (const supportPaw of [-1, -.5, .5, 1]) {
      const { feet, contact } = frame(pet, { action: 'drag', aimX: 20, aimY: 0, supportPaw,
        drag: 1, attack: 1, paw: 1 });
      const first = feet.find(f => !f.pressure);
      const other = feet.find(f => f.pressure > 0 && f.pressure < 1);
      const w = 1 - Math.abs(supportPaw);
      const center = w ? { x: (first.x + w * other.x) / (1 + w), y: (first.y + w * other.y) / (1 + w) } : first;
      assert.ok(distance(contact, center) < 1e-6, pet + ' lost the leading pad');
    }
  }
});

test('the wall stride holds contact on both sides and casts no ground shadow', () => {
  for (const pet of pets) for (const wall of [-1, 1]) {
    const pose = { action: 'walk', facing: Math.PI / 2 - wall * 1.32, climb: 1, lift: 1, travel: 1 };
    const at = stride => frame(pet, { ...pose, stride }).feet;
    const feet = at(.43), next = at(.43 + .001 * tau);
    assert.ok(feet.every(f => f.pressure === 0 && f.x * wall > 0));
    const step = .001 * 72 / 2.36;
    const fixed = feet.filter((f, i) => distance({ x: f.x, y: f.y + step }, next[i]) < 1e-6);
    assert.equal(fixed.length, 2, pet + ' slid on the wall');
  }
});
