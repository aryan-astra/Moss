import assert from 'node:assert/strict';
import test from 'node:test';
import { drawSpring } from '../artists/spring.js';
import { drawWoodland } from '../artists/woodland.js';

const cast = { moss: drawSpring, clover: drawSpring, pipkin: drawWoodland, bramble: drawWoodland };
const rest = {
  action: 'idle', time: .34, facing: Math.PI / 2, stride: 0, travel: 0, sprint: 0,
  gazeX: 0, gazeY: 0, sleep: 0, blink: 0, tilt: 0, aimX: 0, aimY: 0, attack: 0,
  paw: 0, side: 1, sit: 1, stretch: 0, curl: 0, purr: 0, drag: 0,
};

// The four artists report a single contact in ground coordinates after
// restoring their local wrist transforms. Keep the pose grounded here.
function frame(pet, options) {
  const contacts = [], feet = [], paths = [];
  const noop = () => {};
  let depth = 0;
  const c = new Proxy({
    save() { depth++; },
    restore() { assert.ok(depth-- > 0); },
    createLinearGradient() { return { addColorStop: noop }; },
    anchor(kind, x, y, weight) {
      assert.ok([x, y, weight].every(Number.isFinite), pet);
      if (kind === 'paw') contacts.push([x, y]);
      if (kind === 'foot') feet.push([x, y, weight]);
    },
  }, { get: (ctx, name) => ctx[name] ?? ((...args) => paths.push([name, ...args])) });
  cast[pet](c, { ...rest, ...options }, null, pet);
  assert.equal(contacts.length, 1, pet);
  assert.equal(depth, 0, pet);
  return { contact: contacts[0], feet, paths };
}

test('small pets reach sideways and overhead with either paw and a joining grip', () => {
  for (const pet of Object.keys(cast)) {
    for (const facing of [0, Math.PI / 2, Math.PI, -Math.PI / 2]) {
      for (const side of [-1, 0, 1]) {
        const action = side ? (side > 0 ? 'right' : 'left') : 'drag';
        const pose = { facing, side, action, attack: 1, paw: 1, drag: side ? 0 : 1, sit: 0 };
        for (const sign of [-1, 1]) {
          const [x] = frame(pet, { ...pose, aimX: sign * 23 }).contact;
          assert.ok(x * sign > 12, pet + ' lateral reach');
        }
        const [, y] = frame(pet, { ...pose, aimY: -23 }).contact;
        assert.ok(y < -29, pet + ' overhead reach');
        if (side) continue;
        for (const lead of [-1, 1]) {
          let last;
          for (let i = 0; i <= 12; i++) {
            const supportPaw = lead * (1 - i / 12);
            const [x, y] = frame(pet, { ...pose, aimY: -23, supportPaw }).contact;
            if (last) assert.ok(Math.hypot(x - last[0], y - last[1]) < 3, pet + ' switched hands');
            last = [x, y];
          }
        }
      }
    }
  }
});

test('small pets react to a beat and wear clothes without shifting support', () => {
  for (const pet of Object.keys(cast)) {
    const original = frame(pet, {});
    assert.ok(original.feet.some(([, , pressure]) => pressure > 0), pet);
    for (const variation of [{ beat: 1 }, { mittens: true }, { outfit: 1 }, { outfit: 2 }, { outfit: 3 }]) {
      const changed = frame(pet, variation);
      assert.notDeepEqual(changed.paths, original.paths, pet + ' ' + JSON.stringify(variation));
      assert.deepEqual(changed.feet, original.feet, pet);
    }
  }
});

test('a two-paw hold remains steady as the cursor crosses the crown', () => {
  const hold = { action: 'drag', paw: 1, attack: 1, side: 0, drag: 1, sit: 0, aimY: -23 };
  for (const pet of Object.keys(cast)) {
    for (const facing of [Math.PI / 2, -Math.PI / 2]) {
      const pose = { ...hold, facing };
      const left = frame(pet, { ...pose, aimX: -.01 });
      const right = frame(pet, { ...pose, aimX: .01 });
      assert.ok(Math.hypot(left.contact[0] - right.contact[0],
        left.contact[1] - right.contact[1]) < .1, pet + ' snapped across center');
      const steady = frame(pet, pose);
      assert.ok(steady.feet.some(([, , pressure]) => pressure > .95), pet);
      assert.deepEqual(frame(pet, { ...pose, time: 1.5, beat: 1 }).feet, steady.feet, pet);
      assert.deepEqual(frame(pet, { ...pose, mittens: true }).contact, steady.contact, pet);
    }
  }
});

test('Moss and Pipkin close their painted palms around the overhead contact', () => {
  const hold = { action: 'drag', paw: 1, attack: 1, side: 0, drag: 1, sit: 0, aimY: -23 };
  for (const pet of ['moss', 'pipkin']) {
    const { contact: [x, y], paths } = frame(pet, hold);
    // The palms are painted in separate wrist frames in ground space.
    // Check their centers independently of the averaged contact anchor.
    const palms = [];
    let wrist;
    for (const [command, u, v, width, height] of paths) {
      if (command === 'translate') wrist = [u, v];
      if (command !== 'ellipse') continue;
      const pad = pet === 'moss' ? width === 3.46 && height === 3.19 :
        width === 1.28 && height === 1.12;
      if (pad) palms.push(wrist);
    }
    assert.equal(palms.length, 2, pet);
    assert.ok(palms[0][0] < x && palms[1][0] > x, pet + ' crossed wrists');
    for (const [px, py] of palms) {
      assert.ok(Math.abs(px - x) < 3.4, pet + ' left a gap');
      assert.ok(py < -30 && Math.abs(py - y) < 2.5, pet + ' hid the eyes');
    }
  }
});
