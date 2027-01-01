import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import { createContext, runInContext } from 'node:vm';

const read = name => readFileSync(new URL(name, import.meta.url), 'utf8');
const live = '../../src/Moss.Windows/Art/Live/';
const input = new Float64Array(64), buffer = new Float64Array(65536), extra = new Float64Array(2048);
const host = createContext({ mossInput: input, mossBuffer: buffer, mossExtra: extra });
for (const file of [live + 'commands.js', live + 'companions.js', '../Art/frame.js']) {
  runInContext(read(file), host, { filename: file });
}
const pets = Array.from(host.mossArt.petNames);
const actions = ['pat', 'dizzy', 'wave', 'dance', 'jump', 'speak', 'roll', 'sleep', 'busy', 'idle',
  'left', 'right', 'both', 'drag'];
const fields = ['time', 'facing', 'stride', 'strideDistance', 'travel', 'sprint', 'push', 'turn',
  'jump', 'squash', 'gazeX', 'gazeY', 'sleep', 'blink', 'tilt', 'paw', 'side', 'sit', 'stretch',
  'curl', 'spin', 'purr', 'dizzy', 'drag', 'attack', 'aimX', 'aimY', 'lift', 'sweep', 'supportPaw'];

// Follow PathPainter's command lengths. Make sure every drawing is safe for the native reader.
function checkDrawing(stream, limit, who) {
  let head = false, clips = 0;
  for (let i = 0; i < limit; ) {
    const op = stream[i];
    if (!op) {
      assert.equal(clips, 0, who);
      if (stream === buffer) {
        assert.equal(i + 1, limit, who);
        assert.ok(head, who + ' has no head anchor');
      }
      return;
    }
    const size = op === 11 ? 6 + 2 * stream[i + 5] : [1, 1, 3, 3, 7, 1, 2, 3, 5, 1, 1][op];
    if (!size || i + size >= limit) assert.fail(who + ' invalid command ' + op);
    if (op === 8 && stream[i + 1] === 1 && stream[i + 4] > 0) head = true;
    if (op === 9) clips++;
    if (op === 10 && --clips < 0) assert.fail(who + ' extra restore');
    for (let end = i + size; i < end; i++) {
      if (!(Math.abs(stream[i]) < 2 ** 40)) assert.fail(who + ' invalid number at ' + i);
    }
  }
  assert.fail(who + ' missing terminator');
}

function draw(pet, style, pose, outfit = 0, mittens = false, thread = 0) {
  input.set([pets.indexOf(pet), style, actions.indexOf(pose.action), -1, 0, 0, 0, 0, -1, -1, -1, 1, 1]);
  input.set(fields.map(name => pose[name] ?? 0), 13);
  input.set([outfit, Number(mittens), thread], 43);
  const count = host.mossFrame(), who = pet + ' ' + pose.action;
  checkDrawing(buffer, count, who);
  checkDrawing(extra, extra.length, who);
  return buffer.subarray(0, count);
}

const traces = JSON.parse(read('./Fixtures/motion.json')).scenarios;
const examples = new Map();
for (const trace of traces) {
  for (const sample of trace.samples) {
    const pose = { ...trace.constant, ...Object.fromEntries(trace.fields.map((key, i) => [key, sample[i]])) };
    const score = p => p.attack + p.paw + p.jump + p.sleep + p.purr + p.travel;
    if (!examples.has(pose.action) || score(pose) > score(examples.get(pose.action))) examples.set(pose.action, pose);
  }
}

test('The Mac adapter handles every pet, style and gesture', () => {
  assert.equal(new Set(pets).size, 52);
  assert.deepEqual(pets.slice(40), [
    'quire', 'vesper', 'nib', 'tamar', 'possum', 'otter', 'bao', 'clippy', 'dot', 'merlin', 'rocky', 'f1',
  ]);
  assert.deepEqual(new Set(examples.keys()), new Set([null, ...actions]));
  for (const pet of pets) {
    for (const style of [0, 1]) {
      for (const pose of examples.values()) draw(pet, style, pose);
      for (const outfit of [1, 2, 3]) draw(pet, style, examples.get('wave'), outfit, true, outfit);
    }
  }
});

test('Wardrobe and wave choices reach the shared drawing and reset on the next frame', () => {
  const wave = examples.get('wave');
  const render = (...args) => Buffer.from(draw('moss', 0, ...args).slice().buffer);
  const original = render(wave);
  assert.notDeepEqual(render({ ...wave, sweep: -wave.sweep }), original);
  for (const outfit of [0, 1, 2, 3]) {
    const plain = render(wave, outfit);
    if (outfit) assert.notDeepEqual(plain, original);
    const colors = [0, 1, 2, 3, 4].map(thread => render(wave, outfit, true, thread));
    assert.equal(new Set(colors.map(data => data.toString('base64'))).size, 5);
    assert.ok(colors.every(data => !data.equals(plain)));
    assert.deepEqual(render(wave), original);
  }
});
