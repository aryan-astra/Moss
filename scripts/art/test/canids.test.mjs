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
  let sole, head, origin;
  const noop = () => {};
  const context = new Proxy({
    anchor(kind, x, y, pressure) {
      if (kind === 'foot') {
        sole = { x, y: y - 2.57, pressure, inFront: !!head };
        feet.push(sole);
      } else if (kind === 'paw') contacts.push({ x, y });
      else if (kind === 'head') head = origin;
    },
    translate(x, y) {
      origin = { x, y };
      if (sole) {
        sole.root = origin;
        sole = null;
      }
    },
  }, { get: (object, key) => object[key] ?? noop });
  drawCanid(context, { ...rest, ...pose }, null, pet);
  assert.equal(feet.length, 4);
  assert.equal(contacts.length, 1);
  return { feet, head, contact: contacts[0] };
}

const distance = (a, b) => Math.hypot(a.x - b.x, a.y - b.y);

test('the angled Stand draws both arms in front of the cheeks, from chest to crown', () => {
  // Design Lab, 2.59s into Stand with reach +14 and a 34 degree turn.
  const t = (3 - 2.59) / .84;
  const pose = { action: 'drag', time: 2.59, facing: Math.PI / 2 - 34 * Math.PI / 180 - .34,
    aimX: 14, aimY: 6 - 48 * t * t * (3 - 2 * t), attack: 1, drag: 1, paw: 1 };
  for (const pet of pets) {
    const { feet, head } = frame(pet, pose);
    const arms = feet.filter(f => !f.pressure);
    assert.equal(arms.length, 2);
    for (const arm of arms) {
      assert.ok(arm.inFront, pet + ' hid the arm behind the face');
      assert.ok(arm.root.y > head.y + 5 && arm.y < head.y - 7, pet + ' misplaced an arm');
    }
  }
});

test('a waving paw turns with the shoulder and shortens in profile', () => {
  for (const pet of pets) for (const side of [-1, 1]) {
    const wave = facing => {
      const pose = { action: 'wave', side, facing, paw: 1, sweep: .5, sit: 1 };
      return frame(pet, pose).feet.find(f => !f.pressure);
    };
    const front = wave(Math.PI / 2), profile = wave(side > 0 ? 0 : Math.PI), back = wave(-Math.PI / 2);
    assert.ok(side * (front.x - front.root.x) > 8, pet);
    assert.ok(side * (back.x - back.root.x) < -8, pet);
    assert.ok(distance(profile, profile.root) < distance(front, front.root), pet);
  }
});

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
      const separation = distance(a, b) / hounds[pet].original.paw;
      assert.ok(separation > 4.8 && separation < 6.4, pet + ' lost its grip at ' + aimX + ', ' + aimY);
      if (j === 4) assert.ok(contact.y < -33, pet + ' failed to reach overhead');
    }
  }
});

test('the first pad stays on target while its partner arcs around the cheek', () => {
  for (const pet of pets) for (const side of [-1, 1]) {
    for (const [aimX, aimY] of [[0, -23], [4, -22], [20, 0]]) {
      const pose = { aimX, aimY, paw: 1, attack: 1 };
      const tap = frame(pet, { ...pose, action: side < 0 ? 'left' : 'right', side });
      const hold = frame(pet, { ...pose, action: 'drag', supportPaw: side });
      assert.ok(distance(tap.contact, hold.contact) < 1e-6, pet + ' jumped on pickup');
      for (const action of ['drag', 'both']) for (let i = 0; i <= 20; i++) {
        const join = i / 20;
        const { feet, contact } = frame(pet, { ...pose, action, supportPaw: side * (1 - join), drag: join });
        const gap = Math.min(...feet.filter(f => !f.pressure).map(f => distance(f, contact)));
        assert.ok(gap <= (join <= .75 ? 1e-6 : 3.3 * hounds[pet].original.paw), pet + ' lost the leading pad');
      }
    }
  }
});

test('music never shifts a planted toe', () => {
  for (const pet of pets) {
    const stance = frame(pet, rest);
    assert.deepEqual(frame(pet, { beat: 1 }).feet, stance.feet);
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
