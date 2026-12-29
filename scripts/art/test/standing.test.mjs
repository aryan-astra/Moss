import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import test from 'node:test';
import { runInNewContext } from 'node:vm';
import { drawCompanion } from '../artists/companions.js';

const source = new URL('../../../src/Moss.Windows/Art/Live/commands.js', import.meta.url);
const record = runInNewContext(readFileSync(source, 'utf8') + '\ncreateRecorder');
const buffer = new Float64Array(65536);
const c = record(buffer);
const cats = ['midnight', 'snorlax', 'sphynx', 'fold'];
const rest = {
  action: 'both', time: .65, facing: Math.PI / 2, travel: 0, sprint: 0, stride: 0,
  sleep: 0, curl: 0, drag: 0, paw: 0, side: 0, stretch: 0, sit: 0, spin: 0, purr: 0,
  tilt: 0, gazeX: 0, gazeY: 0, blink: 0, dizzy: 0, attack: 0, aimX: 0, aimY: 0,
};

function frame(cat, pose, outline = true) {
  const anchors = { head: [], paw: [], foot: [] };
  c.reset();
  c.singleOutline = outline;
  const anchor = c.anchor;
  c.anchor = (kind, x, y, weight) => {
    const offset = c.finish() - 1;
    anchor(kind, x, y, weight);
    anchors[kind].push([...buffer.subarray(offset + 2, offset + 5)]);
  };
  try {
    drawCompanion(c, { ...rest, ...pose }, cat, 'original');
  } finally {
    c.anchor = anchor;
  }
  return { head: anchors.head[0], paw: anchors.paw[0], feet: anchors.foot };
}

test('a sideways press sinks the shoulders and leaves the three supporting paws planted', () => {
  for (const cat of cats) for (const facing of [0, Math.PI / 2, Math.PI, 1.5 * Math.PI]) {
    const start = frame(cat, { facing });
    for (const side of [-1, 1]) {
      const pose = { facing, action: side < 0 ? 'left' : 'right', side, aimX: 23 * side, attack: 1, paw: 1 };
      const hit = frame(cat, pose);
      assert.ok(hit.head[1] > start.head[1] + 1, cat);
      const supporting = hit.feet.filter(f => f[2] > .9);
      assert.equal(supporting.length, 3, cat);
      for (const toe of supporting) assert.ok(start.feet.some(f => Math.hypot(f[0] - toe[0], f[1] - toe[1]) < .01), cat);
      assert.deepEqual(frame(cat, pose, false), hit, cat);
      const hold = frame(cat, { ...pose, action: 'drag', drag: 1, side: 0, supportPaw: side });
      assert.deepEqual(hold.head, hit.head, cat);
      assert.deepEqual(hold.paw, hit.paw, cat);
    }
  }
});

test('a close upward drag stays below the chin throughout a turn', () => {
  for (const cat of cats) for (let i = 0; i < 12; i++) {
    const facing = Math.PI * i / 6;
    for (const aimX of [-6, -3, 0, 3, 6]) {
      const pose = { facing, action: 'drag', attack: 1, paw: 1, drag: 1, aimX, aimY: -11 };
      const { head, paw, feet } = frame(cat, pose);
      assert.ok(paw[1] > head[1] + 6, cat);
      for (const [x, y, weight] of feet) if (!weight) {
        const sole = cat === 'midnight' ? 2.65 : 2.46;
        assert.ok(Math.hypot((x - head[0]) / 13, (y - sole - head[1]) / 10.4) > 1, cat);
      }
    }
  }
});

test('both paws ease off an upward pull and land back at the starting stance', () => {
  for (const cat of cats) {
    const pose = { aimY: -23 };
    let previous = frame(cat, { ...pose, attack: 1, paw: 1 });
    for (let i = 1; i <= 32; i++) {
      const pressure = 1 - i / 32;
      const next = frame(cat, { ...pose, attack: pressure, paw: pressure });
      assert.ok(Math.hypot(next.paw[0] - previous.paw[0], next.paw[1] - previous.paw[1]) < 2, cat);
      previous = next;
    }
    assert.deepEqual(previous, frame(cat, {}));
  }
});
