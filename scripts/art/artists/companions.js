import { drawCat } from './midnight.js';
import { drawDuck } from './duck.js';
import { drawFeline } from './felines.js';
import { drawSpring } from './spring.js';
import { drawCanid } from './canids.js';
import { drawBear } from './bears.js';
import { drawPond } from './pond.js';
import { drawSongbird } from './songbirds.js';
import { drawWoodland } from './woodland.js';
import { drawShore } from './shore.js';
import { drawWetland } from './wetlands.js';
import { drawInky } from './inky.js';
import { drawVisitor } from './visitors.js';
import { drawRiverside } from './riverside.js';
import { drawClippy } from './clippy.js';
import { drawDot } from './dot.js';
import { drawMerlin } from './merlin.js';
import { drawRobot } from './robot.js';
import { normalizeLook } from './look.js';
export { normalizeLook };
export { createFooting } from './footing.js';

const { PI, sin, cos, min, max } = Math;
const tau = PI * 2;

// The web playground, embedded element and Windows renderer all call this
// drawing code. Model coordinates are relative to the feet on the ground.
// Stable identifiers match the Windows roster. Labels may include spaces,
// so embeds and deep links always use the keys rather than the display text.
const artists = {
  snorlax: drawFeline, moss: drawSpring, pip: drawCanid, lark: drawSongbird,
  inky: drawInky, clover: drawSpring, puck: drawPond, waffle: drawPond,
  maple: drawBear, ember: drawCanid, boba: drawBear, soot: drawFeline,
  skipper: drawPond, ayush: drawSongbird, pipkin: drawWoodland, bramble: drawWoodland,
  ducky: drawDuck, midnight: drawCat,
  tiger: drawFeline, lion: drawFeline, wolf: drawCanid, capybara: drawShore,
  persian: drawFeline, sphynx: drawFeline, bengal: drawFeline, ragdoll: drawFeline,
  munchkin: drawFeline, shorthair: drawFeline, bobtail: drawFeline, fold: drawFeline,
  spitz: drawCanid, collie: drawCanid, terrier: drawCanid, hermit: drawShore,
  frog: drawWetland, axolotl: drawWetland, pug: drawCanid, dachshund: drawCanid,
  retriever: drawCanid, hamster: drawShore,
  quire: drawVisitor, vesper: drawVisitor, nib: drawVisitor, tamar: drawVisitor,
  possum: drawRiverside, otter: drawRiverside, bao: drawRiverside,
  clippy: drawClippy, dot: drawDot, merlin: drawMerlin, rocky: drawCanid, f1: drawRobot,
};
export const petNames = Object.freeze(Object.keys(artists));
const labels = {};
for (const id of petNames) labels[id] = id[0].toUpperCase() + id.slice(1);
export const petLabels = Object.freeze(Object.assign(labels, {
  shorthair: 'British Shorthair', bobtail: 'Japanese Bobtail', fold: 'Scottish Fold',
  collie: 'Border Collie', terrier: 'Jack Russell', hermit: 'Hermit Crab',
  retriever: 'Golden Retriever', hamster: 'Golden Hamster',
  dot: 'The Dot',
}));

export function sparkle(c, x, y, size) {
  c.beginPath();
  c.moveTo(x, y - size);
  c.quadraticCurveTo(x, y, x + size, y);
  c.quadraticCurveTo(x, y, x, y + size);
  c.quadraticCurveTo(x, y, x - size, y);
  c.quadraticCurveTo(x, y, x, y - size);
}

// The local unit circle inherits the foreshortening and blink of each eye.
function iris(c, p, color) {
  const jewel = c.createLinearGradient(0, -1, 0, 1);
  jewel.addColorStop(0, '#281637');
  jewel.addColorStop(.68, p.look?.eyeColor || color);
  jewel.addColorStop(1, '#fffac3');
  c.beginPath();
  c.arc(0, 0, 1, 0, tau);
  c.fillStyle = jewel;
  c.fill();
  c.strokeStyle = '#291832';
  c.lineWidth = .19;
  c.stroke();
  c.fillStyle = '#1a112e';
  c.beginPath();
  c.ellipse(.13 * p.gazeX, -.12 + .1 * p.gazeY, .52, .69, 0, 0, tau);
  c.fill();
  c.fillStyle = '#fffef5';
  if (p.action === 'dance' || p.action === 'wave') {
    sparkle(c, -.3, -.34, .58);
  } else {
    c.beginPath();
    c.arc(-.3, -.34, .285, 0, tau);
  }
  c.fill();
  c.beginPath();
  c.arc(.36, .33, .15, 0, tau);
  c.fill();
}

export function drawCompanion(c, p, pet, variant) {
  if (p.look) {
    const look = normalizeLook(p.look);
    const custom = look.coatColor || look.eyeColor || look.earColor || look.eyeSize !== 1 || look.earSize !== 1;
    p = { ...p, look: custom ? look : undefined };
  }
  const eyes = variant === 'anime' ? iris : null;
  const tumble = p.dizzy ? min(1, max(0, (2.5 - p.dizzy) / .72)) : 0;
  const fall = tumble * PI * (.5 - .5 * cos(PI * min(1, p.dizzy / .36)));
  c.save();
  c.translate(0, -18);
  c.rotate(p.spin + fall);
  c.translate(0, 18);
  if (pet === 'ducky') {
    const tuck = 1 - .22 * p.curl;
    c.scale(tuck, tuck);
  } else if (pet === 'midnight') {
    const spin = tau * (tumble + (p.purr ? sin(p.purr * PI) * .12 : 0));
    if (spin) p = { ...p, facing: p.facing + spin };
  }
  artists[pet](c, p, eyes, pet);
  c.restore();
}
