import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import test from 'node:test';
import { runInNewContext } from 'node:vm';
import ts from 'typescript';
import * as wardrobe from '../artists/wardrobe.js';

const source = path => readFileSync(new URL(path, import.meta.url), 'utf8');
const recorder = runInNewContext(source('../../../src/Moss.Windows/Art/Live/commands.js') + '\ncreateRecorder');

// Record in the same local frame as a turning companion. Check that subsequent
// limbs and their contact anchors inherit exactly the caller's paint and pose.
function draw(p, art = wardrobe, rx = 10, ry = 8, angle = .24) {
  const data = new Float64Array(2048);
  const c = recorder(data);
  c.translate(110, 145);
  c.scale(2.36, 2.36);
  c.rotate(-.11);
  c.globalAlpha = .72;
  c.lineWidth = .93;
  c.fillStyle = '#ffdd99';
  c.strokeStyle = '#492129';
  const state = () => [c.globalAlpha, c.lineWidth, c.fillStyle, c.strokeStyle, c.lineJoin, c.lineCap];
  const before = state();
  c.anchor('paw', 4, -11, 0);
  art.garment(c, p, 1, -13, rx, ry, angle, Math.sin(p.facing));
  if (p.bend != null) art.sleeve(c, p, 4, -11, 2.86, 12, p.bend, p.far);
  art.mitten(c, p, 4, -11, 2.7, angle);
  c.anchor('paw', 4, -11, 0);
  const n = c.finish();
  assert.ok(data.subarray(0, n).every(Number.isFinite));
  assert.deepEqual(state(), before);
  assert.deepEqual(data.slice(n - 6, n - 1), data.slice(0, 5));
  return data.slice(5, n - 6);
}

test('bare poses and collapsed torsos leave the artist unchanged', () => {
  const p = { facing: Math.PI / 2, outfit: 0, mittens: false };
  assert.equal(draw(p).length, 0);
  assert.equal(draw({ ...p, outfit: 2 }, wardrobe, 0).length, 0);
  assert.ok(draw({ ...p, mittens: true }).length > 0);
});

test('all fifteen garment and dye combinations are distinct and seekable', () => {
  const frames = new Set();
  for (const outfit of [1, 2, 3]) {
    for (let thread = 0; thread < 5; thread++) {
      const p = { facing: Math.PI / 2, outfit, thread };
      const frame = draw(p);
      assert.ok(frame.length > 0);
      frames.add(frame.join(','));
      assert.notDeepEqual(draw({ ...p, mittens: true }), frame);
      assert.notDeepEqual(draw({ ...p, facing: -Math.PI / 2 }), frame);
      assert.deepEqual(draw(p), frame);
    }
  }
  assert.equal(frames.size, 15);
});

test('scarf follows travel but stays still when seated', () => {
  const p = { outfit: 3, facing: -.22, stride: 0 };
  assert.deepEqual(draw(p), draw({ ...p, stride: .74 }));
  assert.notDeepEqual(draw({ ...p, travel: 1 }), draw({ ...p, travel: 1, stride: .74 }));
});

test('sleeves bend independently of the torso and stay off bare or scarf-only arms', () => {
  for (const outfit of [0, 1, 2, 3]) {
    const p = { facing: .34, outfit, bend: 3 };
    const frame = draw(p);
    if (outfit === 1 || outfit === 2) {
      assert.notDeepEqual(draw({ ...p, bend: -3 }), frame);
      assert.notDeepEqual(draw({ ...p, far: true }), frame);
    } else assert.deepEqual(draw({ ...p, bend: null }), frame);
  }
});

test('desktop ES5 output matches the source on upright, broad and tucked torsos', () => {
  const { outputText, diagnostics } = ts.transpileModule(source('../artists/wardrobe.js'), {
    fileName: 'wardrobe.js', reportDiagnostics: true,
    compilerOptions: { allowJs: true, target: ts.ScriptTarget.ES5, module: ts.ModuleKind.CommonJS },
  });
  assert.deepEqual(diagnostics, []);
  const exports = {};
  runInNewContext(outputText, { exports });
  for (const outfit of [1, 2, 3]) {
    for (let i = 0; i < 8; i++) {
      const facing = Math.PI * i / 4;
      const p = { facing, outfit, thread: i % 5, mittens: true, travel: .85, stride: facing, bend: i - 4 };
      for (const [w, h] of [[7, 11], [13.5, 6], [10, 3.5]]) {
        assert.deepEqual(draw(p, exports, w, h, facing), draw(p, wardrobe, w, h, facing));
      }
    }
  }
});
