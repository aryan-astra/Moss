// Check a candidate checkout or an extracted npm tarball without changing it.
import { readdirSync, readFileSync } from 'node:fs';
import { resolve, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = fileURLToPath(new URL('.', import.meta.url));
const candidate = resolve(process.argv[2] || join(root, '../../../moss-npm-package'));
const read = path => readFileSync(path, 'utf8').replaceAll('\r\n', '\n');
if (JSON.parse(read(join(candidate, 'package.json'))).name !== 'getmoss')
  throw new Error('Expected a getmoss checkout or extracted package');

const modules = [['browser/moss-pet.js', 'moss-pet.js']];
for (const source of ['artists', 'browser/art']) {
  for (const name of readdirSync(join(root, source)).filter(file => file.endsWith('.js'))) {
    modules.push([source + '/' + name, 'art/' + name]);
  }
}
const changed = modules.filter(([source, client]) => read(join(root, source)) !== read(join(candidate, client)));
if (changed.length) throw new Error('Different package modules: ' + changed.map(([,name]) => name).join(', '));
console.log('Matched ' + modules.length + ' drawing and browser modules in ' + candidate);
