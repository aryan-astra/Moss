import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import test from 'node:test';
import { runInNewContext } from 'node:vm';
import { clearFace, localHand } from '../artists/reach.js';

// Capture exactly what the native adapter sends to the artist. A planned
// Studio frame and a live follower can have the same action and aim.
const live = new URL('../../../src/Moss.Windows/Art/Live/', import.meta.url);
const source = file => readFileSync(new URL(file, live), 'utf8');
let pose;
const mossArt = {
  petNames: ['moss'], createFooting() {},
  drawCompanion(c, p) { pose = p; },
};
const { mossBuffer, mossFrame } = runInNewContext(
  source('commands.js') + source('desktop.js') + '\n({ mossBuffer, mossFrame })', { mossArt });

function sample(action, heading, x = 0, y = 0, stride = 0, speech = 0) {
  mossBuffer.fill(0, 0, 41);
  mossBuffer.set([action, 0, .43, heading], 2);
  mossBuffer.set([x, y, stride], 17);
  mossBuffer[40] = speech;
  mossFrame();
  return pose;
}

test('live speech lifts the chin without taking over the active paw or blinking', () => {
  const quiet = sample(10, .4, -12, -16, 24);
  const voice = sample(10, .4, -12, -16, 24, .82);
  assert.equal(voice.speech, .82);
  assert.ok(voice.nod < quiet.nod);
  for (const field of ['action', 'aimX', 'aimY', 'paw', 'side', 'attack', 'blink', 'yawn'])
    assert.equal(voice[field], quiet[field], field);
  assert.deepEqual(sample(10, .4, -12, -16, 24), quiet);
});

test('a local gesture rotates around the moving shoulder through both profiles', () => {
  for (const side of [-1, 1]) {
    for (let i = 0; i < 72; i++) {
      const heading = Math.PI * i / 36;
      const wave = sample(21, heading, 12, -20);
      assert.equal(wave.aimX, 0);
      assert.equal(wave.aimY, 0);
      const sx = 4 * Math.cos(heading), sy = -16 + Math.sin(heading);
      const [x, y] = localHand(wave, side, sx, sy, 12, 5, -6);
      const dx = x - sx, depth = (y - sy + 6) / .24;
      assert.ok(Math.abs(dx * Math.cos(heading) - depth * Math.sin(heading) - side * 12) < 1e-9);
      assert.ok(Math.abs(dx * Math.sin(heading) + depth * Math.cos(heading) - 5) < 1e-9);
    }
  }
  assert.ok(sample(21, 0).tilt < 0 && sample(21, Math.PI).tilt > 0);
});

test('Studio keeps the viewing angle, button and world target independent', () => {
  for (const [action, side] of [[10, -1], [11, 1], [12, 0], [13, 0]]) {
    for (const heading of [0, Math.PI / 2, Math.PI, -Math.PI / 2]) {
      for (const aim of [-12, 12]) {
        const p = sample(action, heading, aim, -16);
        assert.equal(p.side, side);
        assert.equal(p.facing, Math.PI / 2 - heading);
        assert.deepEqual([p.aimX, p.aimY], [aim, -16]);
      }
    }
  }
});

test('a live catch turns into the pointer without snapping as it passes behind', () => {
  assert.ok(sample(13, 0, 14, 0, 24).facing < Math.PI / 2);
  const a = sample(13, Math.PI, -.001, -40, 24);
  const b = sample(13, Math.PI, .001, -40, 24);
  assert.ok(Math.abs(a.facing - b.facing) < .001);
  assert.ok(Math.abs(Math.hypot(a.aimX, a.aimY) - 23) < 1e-9);
});

test('a waving wrist slides under the cheek without snapping at the edge', () => {
  const wrist = (x, y) => clearFace(3, -17, x, y, 22, 1, -22, 12, 9);
  assert.deepEqual(wrist(17, -19), [17, -19]);
  let previous;
  for (let x = -16; x <= 18; x += .1) {
    const [tx, ty] = wrist(x, -26);
    assert.ok(Math.hypot((tx - 1) / 12, (ty + 22) / 9) >= 1 - 1e-9);
    assert.ok(Math.hypot(tx - 3, ty + 17) <= 22);
    if (previous) assert.ok(Math.abs(ty - previous) < .2);
    previous = ty;
  }
  // When the socket sits inside the cheek, clear it without stretching.
  const [x, y] = clearFace(0, -20, 9, -20, 9, 0, -20, 15, 8);
  assert.ok(Math.hypot(x, y + 20) <= 9 && Math.hypot(x / 15, (y + 20) / 8) >= 1 - 1e-9);
});
