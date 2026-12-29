import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import test from 'node:test';
import { runInNewContext } from 'node:vm';
import { drawSpring } from '../artists/spring.js';

const source = new URL('../../../src/Moss.Windows/Art/Live/commands.js', import.meta.url);
const record = runInNewContext(readFileSync(source, 'utf8') + '\ncreateRecorder');
const buffer = new Float64Array(65536);
const pose = {
  action: 'bound', time: .4, travel: 1, sprint: 1, facing: 0, gazeX: 0, gazeY: 0,
  sleep: 0, blink: 0, tilt: 0, attack: 0, paw: 0, side: 0, sit: 0, stretch: 0,
  curl: 0, purr: 0, drag: 0,
};

function sample(cycle, options) {
  const c = record(buffer);
  const { anchor } = c;
  const result = { feet: [] };
  c.anchor = (kind, x, y, weight) => {
    const offset = c.finish() - 1;
    anchor(kind, x, y, weight);
    const point = { x: buffer[offset + 2], y: buffer[offset + 3], weight };
    if (kind === 'foot') result.feet.push(point);
    else result[kind] = point;
  };
  drawSpring(c, { ...pose, stride: cycle * 2 * Math.PI, ...options }, null, 'clover');
  assert.ok(buffer.subarray(0, c.finish()).every(Number.isFinite));
  return result;
}

test('Clover plants both heels, then extends them behind the head in both profiles', () => {
  for (const facing of [0, Math.PI]) {
    const crouch = sample(.15, { facing });
    const launch = sample(.25, { facing });
    const flight = sample(.65, { facing });
    const direction = Math.cos(facing);
    for (let i = 0; i < 2; ++i) {
      const heel = crouch.feet[i];
      assert.equal(heel.weight, 1);
      assert.equal(launch.feet[i].weight, 1);
      assert.ok(Math.abs(direction * (heel.x - launch.feet[i].x) - 4.8) < 1e-6);
      assert.ok(direction * (flight.head.x - flight.feet[i].x) > 22);
    }
    assert.ok(flight.feet.every(foot => foot.weight === 0 && foot.y < -6));
    assert.ok(flight.head.y < crouch.head.y - 5);
  }
});

test('Clover holds a two-paw grip through a full stride and turn', () => {
  const grip = { action: 'drag', paw: 1, drag: 1, attack: 1, aimX: 3, aimY: -13 };
  for (let i = 0; i <= 72; ++i) {
    const { paw } = sample(i / 36, { ...grip, facing: i * Math.PI / 36 });
    assert.ok(Math.hypot(paw.x - 3, paw.y + 31) < 3, 'grip drift at frame ' + i);
  }
});
