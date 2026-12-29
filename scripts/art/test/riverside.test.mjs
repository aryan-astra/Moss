import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import test from 'node:test';
import { runInNewContext } from 'node:vm';
import * as mossArt from '../artists/companions.js';

const pets = ['possum', 'otter', 'bao'];
const live = new URL('../../../src/Moss.Windows/Art/Live/', import.meta.url);
const source = name => readFileSync(new URL(name, live), 'utf8');
const { mossFrame, mossBuffer: b } = runInNewContext(
  source('commands.js') + source('desktop.js') + '\n({ mossFrame, mossBuffer })', { mossArt });

function frame(pet, { action = 0, heading = 0, side = 1, progress = .45, support = 0,
  x = 0, y = 0, style = 0, look = [], outfit = 0 } = {}) {
  b.fill(0,0,41);
  b.set([mossArt.petNames.indexOf(pet),style,action,.38,progress,heading,1.36,0],0);
  b[12] = side;
  b.set([x,y],17);
  if (look.length) b.set([...look,1],27);
  b.set([outfit,outfit ? 1 : 0,2,support,1],33);
  const stream = b.slice(0,mossFrame());
  assert.ok(stream.every(Number.isFinite),pet + ' emitted invalid geometry');
  const anchors = [];
  for (let i=0; i<stream.length;) {
    const op = stream[i++];
    if (op === 8) anchors.push(stream.slice(i,i+4));
    if (op === 11) i += 5+2*stream[i+4];
    else i += [0,0,2,2,6,0,1,2,4,0,0][op];
  }
  assert.deepEqual(anchors.map(a => a[0]).sort(),[1,2,3,3]);
  const [,px,py] = anchors.find(a => a[0] === 2);
  return { stream, px:(px-110)/2.36, py:(py-145)/2.36 };
}

test('riverside visitors turn, dress and react to each appearance control in both styles', () => {
  for (const pet of pets) for (const style of [0,1]) {
    const plain = frame(pet,{ style }).stream;
    for (const [index,value] of [0x773377,0x428970,0xec8442,1.24,.76].entries()) {
      const look = [-1,-1,-1,1,1];
      look[index] = value;
      assert.notDeepEqual(frame(pet,{ style,look }).stream,plain,pet + ' ignored control ' + index);
    }
    for (let i=0; i<32; i++) {
      const heading = i*Math.PI/16;
      frame(pet,{ style,heading,action:i%31,outfit:i%4,x:11,y:-17 });
    }
    assert.deepEqual(frame(pet,{ style }).stream,plain);
  }
});

test('a raised or cross-body tap flows into a two-paw hold on either side', () => {
  for (const pet of pets) for (const side of [-1,1]) {
    for (const aim of [{ x:-20*side },{ y:-23 }]) {
      let prev = frame(pet,{ action:side < 0 ? 10 : 11,...aim });
      assert.ok(aim.x ? prev.px*side < -10 : prev.py < -30,pet + ' missed its tap');
      for (let i=0; i<=24; i++) {
        const drag = frame(pet,{ action:13,support:side*(1-i/24),...aim });
        const step = Math.hypot(drag.px-prev.px,drag.py-prev.py);
        assert.ok(step < (i ? 2 : 1e-6),pet + ' grip jumped ' + step);
        prev = drag;
      }
    }
  }
});

test('Otter releases the shell when its paws are needed', () => {
  const coral = 0xffff9687 | 0;
  assert.ok(frame('otter').stream.includes(coral));
  for (const action of [10,11,12,13,21]) {
    assert.ok(!frame('otter',{ action }).stream.includes(coral));
  }
});
