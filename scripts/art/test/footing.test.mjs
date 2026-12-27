import assert from 'node:assert/strict';
import test from 'node:test';
import { contactPoint, createFooting } from '../artists/footing.js';
import { pawStep } from '../artists/gait.js';

const walk = { action: 'walk', travel: 1, facing: 0 };
const idle = { action: 'idle', travel: 0, facing: 0 };
const paws = [[true, -1], [true, 1], [false, -1], [false, 1]];

function close(a, b) {
  assert.ok(Math.hypot(a[0] - b[0], a[1] - b[1]) < 1e-6, `${a} versus ${b}`);
}

// An artist sends projected coordinates relative to the moving origin.
// Compare the resulting points on a desktop to the left of the main one.
function draw(solve, time, pose, offset = 0, angle = 0, pet = 'soot') {
  const x = -850 + offset, y = 312;
  const plant = solve(pet, { ...pose, time, facing: angle }, x, y);
  return paws.map(([front, side]) => {
    const along = front ? 7 : -7, across = side * 4;
    const toe = [along * Math.cos(angle) - across * Math.sin(angle),
      .62 * (along * Math.sin(angle) + across * Math.cos(angle))];
    plant?.(front, side, toe, 0);
    return [x + toe[0], y + toe[1]];
  });
}

test('stance survives a curve, gait change and braking into a pivot', () => {
  const solve = createFooting();
  const first = draw(solve, 0, walk);
  const frames = [
    draw(solve, .02, { ...walk, action: 'run' }, .35, .05),
    draw(solve, .04, { ...walk, travel: .19 }, .5, .09),
    draw(solve, .06, idle, .5, .13),
    draw(solve, .08, idle, .5, .17),
  ];
  for (const frame of frames) frame.forEach((toe, i) => close(toe, first[i]));
});

test('a swipe frees only its striking hand, and a drag frees both', () => {
  for (const [action, side] of [['left', -1], ['right', 1], ['both', 0], ['drag', 0]]) {
    const solve = createFooting();
    const first = draw(solve, 0, walk);
    const pose = { ...walk, action, side, lift: .65, paw: 1, drag: +(action === 'drag') };
    const next = draw(solve, .02, pose, .75);
    const after = draw(solve, .04, walk, 1);
    paws.forEach(([front, hand], i) => {
      const released = front && (!side || hand === side);
      close(next[i], [first[i][0] + (released ? .75 : 0), first[i][1]]);
      close(after[i], [first[i][0] + (released ? 1 : 0), first[i][1]]);
    });
  }
});

test('a scaled artist can explicitly reserve a mirrored or extra limb', () => {
  const solve = createFooting();
  const pose = { ...walk, action: 'left', side: -1, paw: 1 };
  function sample(time, x) {
    const plant = solve('inky', { ...pose, time }, x, 0);
    return [false, true].map((busy, i) =>
      contactPoint({ plant }, i + 1, -1, 2, 4, 0, .5, busy));
  }
  sample(0, 0);
  const next = sample(.01, .5);
  close(next[0], [1, 4]);
  close(next[1], [2, 4]);
});

test('a stopped pet steps back into alignment and eventually forgets the turn', () => {
  const solve = createFooting();
  const first = draw(solve, 0, walk);
  const times = new Set();
  for (let frame = 1; frame <= 30; frame++) {
    const points = draw(solve, frame / 50, idle, 2);
    const raised = points.map((toe, i) => toe[1] < first[i][1] - .01);
    if (raised.some(Boolean)) times.add(raised.join());
    assert.ok(!(raised[0] && raised[1]) && !(raised[2] && raised[3]));
    if (frame === 30) points.forEach((toe, i) => close(toe, [first[i][0] + 2, first[i][1]]));
  }
  assert.ok(times.size >= 2, 'expected staggered corrective steps');
  assert.equal(solve('soot', { ...idle, time: .62 }, -848, 312), undefined);
});

test('straight strides stay exact, including the return swing at pursuit speed', () => {
  for (const [stride, stance, rate] of [[24, .54, 2], [48, .26, 5]]) {
    const solve = createFooting();
    for (let frame = 0; frame < 80; frame++) {
      const t = frame / 60;
      const step = pawStep(t * rate * 2 * Math.PI, stride, stance);
      const toe = [step.forward, -5 * step.lift];
      const expected = [...toe];
      const plant = solve('pip', { ...walk, time: t }, t * rate * stride, 0);
      plant(false, 1, toe, step.lift);
      close(toe, expected);
    }
  }
});

test('a sharp reversal never keeps a foot tethered to the old position', () => {
  for (const [dx, dy] of [[2, 0], [0, 2], [-1.5, -1.5]]) {
    const solve = createFooting();
    let reset = false;
    for (let i = 0; i < 32; i++) {
      const toe = [0, 0];
      const offset = Math.abs(i - 15);
      solve('pip', { ...walk, time: i / 60 }, offset * dx, offset * dy)(false, -1, toe, 0);
      assert.ok(Math.hypot(...toe) <= 4.20001);
      if (i > 18 && Math.hypot(...toe) < .01) reset = true;
    }
    assert.ok(reset);
  }
});

test('toe-off fades the last turn correction and the next step starts cleanly', () => {
  const solve = createFooting();
  function corrected(time, x, lift) {
    const plant = solve('pip', { ...walk, time }, x, 0);
    return contactPoint({ plant }, 0, 1, 0, 0, lift);
  }
  close(corrected(0, 0, 0), [0, 0]);
  close(corrected(.01, 2, 0), [-2, 0]);
  close(corrected(.02, 3, .5), [-1, 0]);
  close(corrected(.03, 4, 1), [0, 0]);
  close(corrected(.04, 5, .5), [0, 0]);
  close(corrected(.05, 6, 0), [0, 0]);
  close(corrected(.06, 7, 0), [-1, 0]);
});

test('pet changes, time gaps, warps and off-ground actions clear contacts', () => {
  for (const [pose, t, x, pet] of [
    [{ ...walk, jump: .2 }], [{ ...walk, climb: 1 }], [{ ...walk, spin: .3 }],
    [{ ...idle, action: 'sleep' }], [{ ...idle, action: 'sit' }],
    [walk, .2], [walk, 1.3], [walk, 1.02, 32], [walk, 1.02, 1, 'clover'],
  ]) {
    const solve = createFooting();
    draw(solve, 1, walk);
    draw(solve, t ?? 1.02, pose, x ?? 1, 0, pet);
    const after = draw(solve, 1.04, walk, 1.5);
    const fresh = draw(createFooting(), 1.04, walk, 1.5);
    after.forEach((toe, i) => close(toe, fresh[i]));
  }
});
