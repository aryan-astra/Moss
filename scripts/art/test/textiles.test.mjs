import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import test from 'node:test';
import { runInNewContext } from 'node:vm';
import { garment } from '../artists/wardrobe.js';

const source = readFileSync(new URL('../../../src/Moss.Windows/Art/Live/commands.js', import.meta.url), 'utf8');
const createRecorder = runInNewContext(source + '\ncreateRecorder');

// Examine the painted accent thread in the same coordinate system as the
// desktop. An anchor inside the current transform gives the projected point.
function embroidery(outfit, heading) {
  const data = new Float64Array(2048);
  const c = createRecorder(data);
  const { beginPath, moveTo, lineTo, fill } = c;
  let points = [], sewn = [];
  c.beginPath = () => { points = []; beginPath(); };
  c.moveTo = (x, y) => { points.push([x, y]); moveTo(x, y); };
  c.lineTo = (x, y) => { points.push([x, y]); lineTo(x, y); };
  c.fill = () => {
    fill();
    if (c.fillStyle !== '#ffab36') return;
    for (const [x, y] of points) {
      c.anchor('paw', x, y, 0);
      const end = c.finish();
      sewn.push(data[end - 4]);
    }
  };
  const facing = Math.PI / 2 - heading;
  garment(c, { outfit, facing }, 0, 0, 10, 10, 0, Math.sin(facing));
  return sewn;
}

test('the shirt heart turns past the near shoulder and disappears on the far side', () => {
  assert.ok(embroidery(2, 0)[0] > 0);
  assert.ok(embroidery(2, -Math.PI / 2)[0] < 0);
  assert.deepEqual(embroidery(2, Math.PI / 2), []);
  assert.deepEqual(embroidery(2, Math.PI), []);
});

test('knitted diamonds narrow at the sides and repeat around the entire body', () => {
  const [middle, right, , , side, edge] = embroidery(1, 0);
  assert.ok(side > middle && edge - side < right - middle);
  const row = heading => embroidery(1, heading).map(x => Math.round(x * 100)).sort((a, b) => a - b);
  assert.deepEqual(row(.34), row(.34 + 2 * Math.PI / 7));
  assert.notDeepEqual(row(.34), row(.34 + Math.PI / 7));
});
