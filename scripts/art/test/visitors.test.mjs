import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import test from 'node:test';
import { runInNewContext } from 'node:vm';
import { drawVisitor } from '../artists/visitors.js';

const guests = ['quire', 'vesper', 'nib', 'tamar'];
const source = new URL('../../../src/Moss.Windows/Art/Live/commands.js', import.meta.url);
const recorder = runInNewContext(readFileSync(source, 'utf8') + '\ncreateRecorder');
const buffer = new Float64Array(65536);
const c = recorder(buffer);
const anchor = c.anchor;
let contacts;
c.anchor = (kind, x, y, r) => {
  if (kind === 'paw') contacts.push([x, y]);
  anchor(kind, x, y, r);
};

function frame(pet, change, singleOutline = false) {
  const pose = {
    action: 'idle', time: .25, facing: Math.PI/2, travel: 0, stride: 0, sprint: 0, turn: 0,
    push: 0, climb: 0, jump: 0, lift: 0, gazeX: 0, gazeY: 0, sleep: 0, blink: 0, tilt: 0,
    aimX: 0, aimY: 0, attack: 0, paw: 0, side: 1, sit: 0, stretch: 0, curl: 0, spin: 0,
    purr: 0, dizzy: 0, drag: 0, ...change,
  };
  c.reset();
  c.singleOutline = singleOutline;
  contacts = [];
  drawVisitor(c, pose, null, pet);
  const bytes = buffer.slice(0, c.finish());
  assert.ok(bytes.every(Number.isFinite), pet + ' non-finite geometry');
  assert.equal(contacts.length, 1, pet + ' must report one contact');
  return { stream: bytes, tip: contacts[0] };
}

test('Nib keeps the oat stalk solid without a separate ink border', () => {
  const { stream } = frame('nib', { time: 3.1, facing: -1.37 }, true);
  const stalk = stream.findIndex((op, i) => op === 7 && stream[i+1] === (0xffffbf44 | 0));
  assert.ok(stalk >= 0, 'missing gold stalk');
  // At a pixel boundary, each side needs enough coverage for MotionQa's alpha cutoff.
  const width = stream[stalk+2] * 2.36 * (123 / 220);
  assert.ok(width / 2 >= 160 / 255, 'stalk too thin at desktop size: ' + width);
});

test('each visitor responds to every look control, clothing, petting and the beat', () => {
  const portraits = [];
  for (const pet of guests) {
    const plain = frame(pet).stream;
    for (const other of portraits) assert.notDeepEqual(plain, other);
    portraits.push(plain);
    for (const change of [
      { look: { coatColor: '#d0248a' } }, { look: { earColor: '#7381ac' } },
      { look: { eyeColor: '#e85c46' } }, { look: { earSize: .75 } }, { look: { eyeSize: 1.25 } },
      { beat: 1 }, { action: 'pat', purr: 1 }, { blink: 1 }, { mittens: true, thread: 3 },
      ...[1, 2, 3].map(outfit => ({ outfit, thread: 1 })),
    ]) {
      assert.notDeepEqual(frame(pet, change).stream, plain, pet + ' ignored ' + JSON.stringify(change));
    }
    assert.deepEqual(frame(pet).stream, plain);
  }
});

test('visitor gestures reach either way and start dragging on the tapping tip', () => {
  for (const pet of guests) {
    for (const side of [-1, 1]) {
      const tap = { action: side < 0 ? 'left' : 'right', side, attack: 1, paw: 1 };
      for (const aim of [{ aimY: -23 }, { aimX: side*20 }, { aimX: -side*20 }]) {
        const { tip } = frame(pet, { ...tap, ...aim });
        if (aim.aimY) assert.ok(tip[1] < -30, pet + ' did not rise for a high catch');
        else assert.ok(tip[0] * Math.sign(aim.aimX) > 10, pet + ' missed a cross-body tap');
        let previous = tip;
        // The supporting wing can start on the far side of the body,
        // up to forty units from the point of contact.
        for (let i=0; i<=24; i++) {
          const drag = frame(pet, { ...tap, ...aim, action: 'drag', side: 0, drag: 1, supportPaw: side*(1-i/24) });
          if (i === 0) assert.deepEqual(drag.tip, tip);
          const step = Math.hypot(drag.tip[0]-previous[0], drag.tip[1]-previous[1]);
          assert.ok(step < 2, pet + ' grip jumped ' + step);
          previous = drag.tip;
        }
      }
    }
  }
});

// Measure the actual pad fills in the transformed recorder stream. The face
// and torso behind a raised hand must not count as a successful grip.
function padGap(pet, { stream, tip: [x,y] }) {
  const pad = { quire: 0xff7566, vesper: 0xffbf44, nib: 0xffb7b0, tamar: 0x64322c }[pet];
  let gap = Infinity;
  const points = [];
  for (let i=0; i<stream.length;) {
    const op = stream[i++];
    if (op === 1) points.length = 0;
    if (op === 2 || op === 3 || op === 4) {
      if (op === 4) i += 4; // Skip the two cubic control points.
      points.push([stream[i++], stream[i++]]);
    }
    if (op === 6 && (stream[i++] & 0xffffff) === pad && points.length === 5) {
      if (pet === 'quire') {
        // The three corners of the folded cuff surround the paper tip.
        for (const [u,v] of points.slice(1,4)) gap = Math.min(gap, Math.hypot(x-u,y-v));
      } else {
        const [[a,b],,[d,e]] = points;
        const radius = Math.hypot(a-d,b-e)/2;
        gap = Math.min(gap, Math.hypot(x-(a+d)/2,y-(b+e)/2) - radius);
      }
    }
    if (op === 7) i += 2;
    if (op === 8) i += 4;
    if (op === 11) i += 5 + 2*stream[i+4];
  }
  return gap;
}

test('the grip stays on a painted wingtip or pad through diagonal pulls and release', () => {
  for (const pet of guests) {
    for (const side of [-1,1]) {
      for (let i=0; i<=24; i++) {
        const release = i > 16;
        const attack = release ? (25-i)/9 : 1;
        const supportPaw = side*Math.max(0,1-i/10);
        const pose = { action: release ? 'both' : 'drag', side: 0, supportPaw,
          facing: Math.PI/2 - side*i*.13, aimX: side*7.27, aimY: -21.82, attack,
          paw: attack, drag: attack*(1-Math.abs(supportPaw)) };
        const gap = padGap(pet,frame(pet,pose));
        assert.ok(gap*2.36*.56 < 1, pet + ' missed the grip at step ' + i + ' by ' + gap);
      }
    }
  }
});

test('a full stride turns continuously in both ground and airborne poses', () => {
  for (const pet of guests) {
    for (const flying of [false, true]) {
      let previous;
      for (let i=0; i<32; i++) {
        const phase = Math.PI * i / 16;
        const run = frame(pet, { action: 'run', travel: 1, sprint: 1, strideDistance: 48,
          stride: phase, facing: phase, time: phase/6, flying, lift: flying ? 1 : 0 });
        assert.notDeepEqual(run.stream, previous);
        previous = run.stream;
      }
    }
  }
});

test('Nib and Tamar keep a pad planted on either edge through a climbing cycle', () => {
  for (const pet of ['nib', 'tamar']) {
    for (const wallSide of [-1, 1]) {
      for (const direction of [-1, 1]) {
        let previous, changes = 0;
        for (let i=0; i<=48; i++) {
          const t = i*direction/48;
          const { tip: [x,y] } = frame(pet, { action: 'walk', travel: 1, climb: 1,
            lift: 1, paw: .82, stride: t*2*Math.PI, wallSide });
          assert.ok(Math.abs(x*2.36 - 33*wallSide) < 1e-6);
          const at = y*2.36 - 72*t;
          if (previous != null && Math.abs(at-previous) > 1e-6) {
            assert.ok(Math.abs(at-previous+36*direction) < 1e-6);
            changes++;
          }
          previous = at;
        }
        assert.equal(changes, 2);
      }
    }
  }
});
