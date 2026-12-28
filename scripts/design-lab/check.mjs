// Run with the lab open. No packages or browser automation required.
import assert from 'node:assert/strict';
import test from 'node:test';

const base = 'http://127.0.0.1:53217/';
const get = path => fetch(new URL(path, base));
const catalog = await (await get('/roster')).json();
const png = Buffer.from('89504e470d0a1a0a', 'hex');

async function render(args) {
  const r = await get('frame?' + new URLSearchParams({ size:144, time:.75, ...args }));
  assert.equal(r.status, 200, JSON.stringify(args));
  assert.equal(r.headers.get('content-type'), 'image/png');
  const bytes = Buffer.from(await r.arrayBuffer());
  assert.ok(bytes.subarray(0, 8).equals(png));
  assert.equal(bytes.readUInt32BE(16), 144);
  assert.equal(bytes.readUInt32BE(20), 144);
  return bytes;
}

test('Both renderers accept the full roster and keep the same wave time', async () => {
  assert.ok(catalog.pets.length >= 44);
  assert.equal((await (await get('/revision')).json()).error, null);
  for (const {id:pet} of catalog.pets) {
    const live = await render({pet, action:'Wave'});
    const sculpted = await render({pet, action:'Wave', sculpted:true});
    assert.ok(!live.equals(sculpted), pet);
  }
});

test('A scrubbed pose is repeatable after changing material, character and prop', async () => {
  const pose = { pet:'snorlax', action:'Stand', angle:14, time:1.2, sculpted:true };
  const first = await render(pose);
  assert.ok(!first.equals(await render({ ...pose, softness:0 })));
  assert.ok(!first.equals(await render({ ...pose, reach:33 })));
  await render({pet:'lark', action:'Run'});
  await render({pet:'moss', action:'Type'});
  for (const toy of ['Butterfly','Bubble','Football','Yarn']) {
    const rest = await render({toy});
    assert.ok(!rest.equals(await render({toy, held:true, popped:toy==='Bubble'})),toy);
  }
  assert.ok(first.equals(await render(pose)));
});

test('Local preview only exposes known, read-only resources', async () => {
  for (const path of ['Program.cs','/../art/sync.mjs','/artwork','/unknown']) {
    assert.equal((await get(path)).status,404);
  }
  assert.equal((await get('frame?pet=unknown')).status,400);
  assert.equal((await fetch(base+'roster', {method:'POST'})).status,403);
});
