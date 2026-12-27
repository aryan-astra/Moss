import assert from 'node:assert/strict';
import test from 'node:test';
import { limitReach, rise, supportWeight } from '../artists/reach.js';

test('the first paw stays in contact while its partner joins a two-paw hold', () => {
  for (const action of ['drag', 'both']) {
    for (const lead of [-1, 1]) {
      assert.equal(supportWeight({ action }, lead), 1);
      for (let i = 0; i <= 16; i++) {
        const pose = { action, supportPaw: lead * (1 - i / 16) };
        assert.equal(supportWeight(pose, lead), 1);
        assert.equal(supportWeight(pose, -lead), i / 16);
      }
    }
  }
});

test('a leftover grip cannot suppress a new single-paw stroke', () => {
  assert.equal(supportWeight({ action: 'left', supportPaw: 1 }, -1), 1);
  assert.equal(supportWeight({ action: 'right', supportPaw: -1 }, 1), 1);
});

test('overhead posture follows the lift, catch, hold and release', () => {
  const high = { aimY: -23 };
  assert.equal(rise(high), 0);
  const lift = rise({ ...high, paw: 1 });
  assert.ok(lift > 0 && lift < .5);
  assert.equal(rise({ ...high, paw: 1, attack: 1 }), 1);
  assert.equal(rise({ ...high, drag: 1 }), 1);
  assert.equal(rise({ ...high, paw: .5, attack: .5 }), .5);
  assert.equal(rise({ ...high, paw: 1, climb: 1 }), 0);
  assert.equal(rise({ attack: 1 }), 0);
});

test('raising a target has no lateral dead zone or change of side', () => {
  let previous = 0;
  for (let aimY = 23; aimY >= -40; aimY -= .25) {
    const pose = { aimY, attack: 1 };
    const height = rise(pose);
    assert.equal(height, rise({ ...pose, aimX: -12, side: -1 }));
    assert.equal(height, rise({ ...pose, aimX: 12, side: 1 }));
    assert.ok(height >= previous && height - previous < .03);
    if (aimY >= -4) assert.equal(height, 0);
    if (aimY <= -18) assert.equal(height, 1);
    previous = height;
  }
});

test('nearby targets and a folded limb stay exact', () => {
  assert.deepEqual(limitReach(7, -12, 7, -12, 16), [7, -12]);
  assert.deepEqual(limitReach(7, -12, -5, -18, 16), [-5, -18]);
  assert.deepEqual(limitReach(7, -12, -5, -18, 0), [7, -12]);
});

test('the tip stays on the shoulder ray and never outruns the target or the limb', () => {
  for (const span of [7, 15, 31]) {
    for (let i = 0; i < 32; i++) {
      const dx = Math.cos(i * Math.PI / 16), dy = Math.sin(i * Math.PI / 16);
      const sx = 4 + 6 * dy, sy = -16 - 5 * dx;
      let previous = 0;
      for (let n = 0; n <= 128; n++) {
        const d = span * n / 64;
        const [x, y] = limitReach(sx, sy, sx + d * dx, sy + d * dy, span);
        const length = (x - sx) * dx + (y - sy) * dy;
        assert.ok(Math.abs((x - sx) * dy - (y - sy) * dx) < 1e-9);
        assert.ok(length <= Math.min(span, d) + 1e-9);
        assert.ok(length >= previous - 1e-9 && length - previous <= span / 64 + 1e-9);
        previous = length;
      }
      assert.ok(Math.abs(previous - span) < 1e-9);
    }
  }
});

test('the elbow settles without a velocity jump at full extension', () => {
  const tip = d => limitReach(0, 0, d, 0, 16)[0];
  const speed = d => (tip(d + .001) - tip(d - .001)) / .002;
  assert.ok(Math.abs(speed(14) - 1) < .001);
  assert.ok(Math.abs(speed(16) - .5) < .001);
  assert.ok(Math.abs(speed(18)) < .001);
});
