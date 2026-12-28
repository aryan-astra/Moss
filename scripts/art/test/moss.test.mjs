import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import test from 'node:test';
import { runInNewContext } from 'node:vm';
import { drawSpring } from '../artists/spring.js';

const source = new URL('../../../src/Moss.Windows/Art/Live/commands.js', import.meta.url);
const record = runInNewContext(readFileSync(source, 'utf8') + '\ncreateRecorder');
const buffer = new Float64Array(65536);
const rest = {
  action: 'wave', time: .84, facing: Math.PI / 2, stride: 0, travel: 0, sprint: 0,
  gazeX: 0, gazeY: 0, sleep: 0, blink: 0, tilt: 0, aimX: 0, aimY: 0, attack: 0,
  paw: 1, side: 1, sit: 1, stretch: 0, curl: 0, purr: 0, drag: 0, planned: true,
};
const hold = { action: 'drag', time: 1.2, side: 0, drag: 1, attack: 1, aimY: -23, sit: 0 };
const distance = (a, b) => Math.hypot(a.x - b.x, a.y - b.y);
const facing = degrees => Math.PI / 2 - degrees * Math.PI / 180;

// Use the native recorder to project the sleeve and palm origins. The
// shoulder is the origin of the clipped sleeve, before its cuff is shaded.
function frame(options) {
  const c = record(buffer);
  const { anchor, clip, ellipse } = c;
  const result = { shoulders: [], palms: [] };
  c.reset();
  function point(kind = 'foot', x = 0, y = 0, size = 0) {
    const offset = c.finish() - 1;
    anchor(kind, x, y, size);
    return { x: buffer[offset + 2], y: buffer[offset + 3] };
  }
  c.anchor = (kind, ...args) => { result[kind] = point(kind, ...args); };
  c.clip = () => {
    result.shoulders.push({ ...point(), behind: !result.head });
    clip();
  };
  c.ellipse = (x, y, w, h, ...args) => {
    if (w === 3.46 && h === 3.19) result.palms.push(point('foot', x, y));
    ellipse(x, y, w, h, ...args);
  };
  drawSpring(c, { ...rest, ...options }, null, 'moss');
  assert.ok(buffer.subarray(0, c.finish()).every(Number.isFinite));
  return result;
}

test('each waving hand turns through the two profiles and passes behind the coat', () => {
  for (const side of [-1, 1]) {
    const wave = angle => frame({ side, facing: facing(angle), sweep: .65 });
    assert.ok(side * wave(0).paw.x > 15);
    assert.ok(side * wave(180).paw.x < -15);
    assert.equal(wave(58 * side).shoulders[0].behind, true);
    assert.equal(wave(-58 * side).shoulders[0].behind, false);
    let previous = wave(-180);
    for (let angle = -177; angle <= 180; angle += 3) {
      const next = wave(angle);
      assert.ok(distance(previous.paw, next.paw) < 2, 'wave snapped at ' + angle);
      assert.ok(distance(next.paw, next.palms[0]) < 1e-7);
      previous = next;
    }
  }
});

test('the far wave clears the hood without lengthening the arm', () => {
  for (const side of [-1, 1]) {
    for (const sweep of [-1, 0, 1]) {
      for (let angle = 80; angle <= 115; angle += 5) {
        const { head, shoulders, paw } = frame({ side, facing: facing(angle * side), sweep });
        assert.equal(shoulders[0].behind, true);
        assert.ok(paw.y < head.y - 12, 'hidden fingertips at ' + angle);
        assert.ok(distance(shoulders[0], paw) <= 14.201, 'arm stretched at ' + angle);
      }
      const rear = frame({ side, facing: facing(-145 * side), sweep });
      assert.equal(rear.shoulders[0].behind, false);
    }
  }
});

test('a high hold starts at the flanks and ends above both eyes', () => {
  for (const aimX of [0, -14, 14]) {
    const { shoulders, palms, head } = frame({ ...hold, aimX, facing: facing(7) });
    assert.equal(shoulders.length, 2);
    assert.equal(palms.length, 2);
    for (const shoulder of shoulders) {
      assert.ok(Math.abs(shoulder.x - head.x) > 8);
      assert.ok(Math.abs(shoulder.y - head.y) < 4);
      assert.ok(distance(shoulder, head) < 13);
    }
    assert.ok(palms.every(p => p.y < head.y - 11));
    assert.ok(distance(...palms) > 4);
  }
});

test('the palms stack in profile and exchange sides in the rear view', () => {
  const palms = angle => frame({ ...hold, facing: facing(angle) }).palms;
  const [left, right] = palms(0);
  assert.ok(left.x < right.x);
  for (const angle of [-90, 90]) {
    const [a, b] = palms(angle);
    assert.ok(Math.abs(a.x - b.x) < 2);
    assert.ok(Math.abs(a.y - b.y) > 4.5);
  }
  const [backLeft, backRight] = palms(180);
  assert.ok(backLeft.x > backRight.x);
});

test('a joining paw takes weight only when it reaches the other palm', () => {
  for (const lead of [-1, 1]) {
    for (let i = 0; i <= 24; i++) {
      const supportPaw = lead * (1 - i / 24);
      const { palms, paw } = frame({ ...hold, supportPaw, drag: i / 24 });
      const gap = Math.min(...palms.map(p => distance(paw, p)));
      assert.ok(gap < (i <= 16 ? 1e-7 : 3.5), 'unpainted grip at step ' + i);
    }
  }
});
