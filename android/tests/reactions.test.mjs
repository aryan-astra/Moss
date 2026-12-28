import assert from 'node:assert/strict';
import { test } from 'node:test';
import { nextReaction } from '../app/src/main/assets/float/reactions.js';

const start = { time: 14, tap: 2, wave: 3, shake: -1 };

test('tap, wave and both shake strengths expire even after a skipped frame', () => {
  for (const [event, action, duration] of [
    [{ tap: 3 }, 'pat', 1.2],
    [{ tap: 3, wave: 4 }, 'wave', 1.45],
    [{ shake: 2 }, 'jump', .58],
    [{ shake: -2 }, 'dizzy', 2.5],
  ]) {
    const frame = { ...start, ...event };
    const active = nextReaction(null, frame, start, false);
    assert.equal(active.action, action);
    const before = { ...frame, time: frame.time + duration - .001 };
    const after = { ...frame, time: frame.time + duration + .001 };
    assert.equal(nextReaction(active, before, frame, false), active);
    assert.equal(nextReaction(active, after, before, false), null);
    assert.equal(nextReaction(null, after, before, false), null);
  }
});

test('a direct interaction interrupts a shake, and pickup or resume clears any reaction', () => {
  const frame = { ...start, shake: -2 };
  const dizzy = nextReaction(null, frame, start, false);
  const tap = { ...frame, tap: 3 };
  assert.equal(nextReaction(dizzy, tap, frame, false).action, 'pat');
  assert.equal(nextReaction(dizzy, { ...tap, dragging: true }, frame, false), null);
  assert.equal(nextReaction(dizzy, tap, null, false), null);
  assert.equal(nextReaction(dizzy, { ...frame, reactToShake: false }, frame, false), null);
});

test('reduced motion ignores shakes and answers double taps with a static pat', () => {
  const shake = { ...start, shake: 2 };
  assert.equal(nextReaction(null, shake, start, true), null);
  assert.equal(nextReaction(null, { ...shake, reactToShake: false }, start, false), null);
  assert.equal(nextReaction(null, { ...start, wave: 4 }, start, true).action, 'pat');
});
