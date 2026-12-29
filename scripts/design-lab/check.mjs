import { reviewPose } from './review.mjs';
// Run with the lab open. No packages or browser automation required.
import assert from 'node:assert/strict';
import test from 'node:test';

const base = process.env.MOSS_LAB_REVIEW === '1' ? 'http://127.0.0.1:53218/' : 'http://127.0.0.1:53217/';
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
  assert.equal(catalog.pets.length,47);
  assert.deepEqual(catalog.pets.slice(-3).map(p=>p.id),['possum','otter','bao']);
  // The first source compilation can still be running while the embedded
  // artwork answers frame requests. Wait for the live artists to load.
  let revision = await (await get('/revision')).json();
  for (let i=0; !revision.version && !revision.error && i<100; i++) {
    await new Promise(resolve=>setTimeout(resolve,100));
    revision = await (await get('/revision')).json();
  }
  assert.equal(revision.error,null);
  assert.ok(revision.version>0,'Design Lab is still loading the artwork');
  for (const {id:pet} of catalog.pets) {
    const live = await render({pet, action:'Wave'});
    const sculpted = await render({pet, action:'Wave', sculpted:true});
    assert.ok(!live.equals(sculpted), pet);
  }
});

test('Color pickers start from pet pigments and coat presets', () => {
  for (const pet of catalog.pets) {
    for (const tones of [pet.natural,pet.anime]) {
      assert.match(tones.coatColor,/^#[a-f0-9]{6}$/);
      assert.match(tones.eyeColor,/^#[a-f0-9]{6}$/);
    }
  }
  const moss=catalog.pets.find(p=>p.id==='moss');
  assert.equal(moss.anime.coatColor,'#99d164');
  assert.notDeepEqual(moss.anime,moss.natural);
  assert.deepEqual(Object.keys(catalog.tints),catalog.coats.filter(c=>c!=='Natural'));
});

test('Focused typing poses match separate hands and expire without leaving state', async () => {
  for(const sculpted of [false,true]) {
    const url=base+'frame?pet=moss&size=220&action=Type&time=2.38&sculpted='+sculpted;
    const pose=async value=>{
      const r=await fetch(url,{headers:{'X-Moss-Paws':value}});
      assert.equal(r.status,200);
      assert.equal(r.headers.get('cache-control'),'no-store');
      return Buffer.from(await r.arrayBuffer());
    };
    const rest=await pose('0,0,0,0');
    const left=await pose('17,48,0,0');
    const right=await pose('0,0,17,48');
    assert.ok(!left.equals(right) && !left.equals(rest) && !right.equals(rest));
    assert.ok(rest.equals(await pose('17,170,17,170')));
    assert.ok(rest.equals(await pose('0,0,0,0')));
    for(const invalid of ['x','A,0,0,0','26,0,1,0','1,171,0,0']) {
      assert.equal((await fetch(url,{headers:{'X-Moss-Paws':invalid}})).status,400);
    }
  }
});

test('Saved Stand studies guide cat paws low while other pets still reach overhead', async () => {
  const cats = catalog.pets.filter(p=>p.feline);
  assert.equal(cats.length,13);
  assert.ok(cats.every(p=>['Cat','Black cat','Big cat'].includes(p.kind)));
  for (const sculpted of [false,true]) {
    for (const {id:pet} of [...cats, {id:'moss'}]) {
      const pose = { pet, action:'Stand', time:1.2, sculpted };
      const aimY = pet==='moss' ? -42 : 4;
      const demo = await render(pose);
      assert.ok(demo.equals(await render({ ...pose, aimY })),pet);
      assert.ok(!demo.equals(await render({ ...pose, reach:23 })),pet);
    }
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

test('Review links preserve exact times, hand targets and local outfit selections', () => {
  const poses = { ...catalog.poses, Stand: 3, Type: 4 };
  const read = fragment => reviewPose(fragment, catalog, poses);
  assert.equal(read(''), null);
  assert.equal(read('#study=invalid&action=Idle'), null);
  assert.equal(read('#study=moss&action=__proto__'), null);
  const side = read('#study=moss&action=Stand&time=1.2&reach=33&aimY=0&angle=7&anime=true');
  assert.equal(side.pet.id, 'moss');
  assert.equal(side.progress * 3, 1.2);
  assert.equal(side.reach, 33);
  assert.equal(side.aimY, 0);
  assert.equal(side.angle, 7);
  assert.equal(side.style.anime, true);
  const turn = read('#study=otter&action=Wave&time=.84&angle=-35&outfit=Sweater&thread=Berry');
  assert.equal(turn.aimY, undefined);
  assert.equal(turn.angle, -35);
  assert.equal(turn.style.outfit, 'Sweater');
  assert.equal(turn.style.thread, 'Berry');
  const odd = read('#study=pip&action=Type&angle=NaN&outfit=invalid&time=Infinity&music=true');
  assert.equal(odd.style.outfit, 'None');
  assert.equal(odd.progress, 0);
  assert.equal(odd.angle, 0);
  assert.equal(odd.music, false);
});
