import { tint } from './look.js';
import { pawStep } from './gait.js';
import { clearFace, limitReach, localHand, rise, supportWeight } from './reach.js';
import { garment, mitten, sleeve } from './wardrobe.js';
import { breeds, fill, flank, line, mane, mask, oval, paintedCoat, saddle, specialEar } from './breeds.js';

// All cats share a skeleton. Facing rotates the spine and the markings
// on the head independently, so a glance can lead a change of direction.
const { PI, cos, sin, abs, atan2, hypot, min, max, sqrt } = Math;
const sides = [-1, 1];
const tau = 2 * PI;
const unit = t => min(1, max(0, t));
const mix = (a, b, t) => a + (b - a) * t;

const tabby = {
  id: 'snorlax', fur: '#ffa957', shade: '#e67b3e', stripe: '#b64b29', bib: '#fff4d9',
  sock: '#fff8df', ink: '#452638', eye: '#57d6ac', collar: '#169f93', bands: true,
};
const soot = {
  id: 'soot', fur: '#28273d', shade: '#1b192e', bib: '#3a364e', sock: '#302e45',
  light: '#504d6b', ink: '#120f20', eye: '#ffbf39', collar: '#c74963', dark: true,
};
const comicTabby = { ...tabby, fur: '#ffab64', shade: '#e67554', stripe: '#cb5137', eye: '#20e5ce' };
const comicSoot = { ...soot, fur: '#353358', shade: '#23203d', bib: '#484369', sock: '#403a61', light: '#6d6799' };

function moon(c, x, y, size) {
  c.save();
  c.translate(x, y);
  c.scale(size, size);
  c.beginPath();
  c.moveTo(-.06, -1);
  c.bezierCurveTo(-1.6, -.8, -1.1, 1.22, .29, .97);
  c.quadraticCurveTo(.95, .81, 1, .06);
  c.bezierCurveTo(.36, .82, -.79, -.13, -.06, -1);
  fill(c, '#ffda61');
  oval(c, .62, -.58, .15, .27, '#fffbdc');
  c.restore();
}

function pin(c, yaw) {
  const angle = yaw + .91;
  const show = sin(angle);
  if (show < .01) return;
  c.save();
  c.translate(8.4 * cos(angle), -4.6);
  c.scale(sqrt(show), 1);
  c.rotate(-.56);
  c.beginPath();
  c.roundRect(-2.35, -.65, 4.7, 1.3, .65);
  c.strokeStyle = '#11685f';
  fill(c, '#6df6d8', .43);
  c.rotate(.38);
  c.beginPath();
  c.moveTo(0, -1.98);
  for (let i = 1; i < 10; ++i) {
    const r = i % 2 ? .98 : 1.98;
    c.lineTo(r * sin(i * PI / 5), -r * cos(i * PI / 5));
  }
  c.strokeStyle = '#a84f2c';
  fill(c, '#ffe457', .4);
  oval(c, -.36, -.34, .32, .32, '#fff');
  c.restore();
}

// Ears sit behind the forehead and hinge independently. On the far side
// of a turn the pinna gets narrower before the inner pink folds disappear.
function ear(c, p, coat, s, turn, front) {
  const flick = max(0, cos(p.time * 1.7 - 1.4 * s)) ** 26 + (p.beat || 0) * (.45 + .17 * s);
  const depth = unit((front - .42 * turn * s + .14) * 1.42);
  if (coat.roundEars || coat.id === 'fold') {
    specialEar(c, p, coat, s, turn, front, flick, depth);
    return;
  }
  c.save();
  const farEar = unit(turn * s);
  c.translate(s * (2.38 + 4.92 * abs(front)) - 1.93 * turn, -4.7 + .54 * s * turn);
  const natural = (coat.earSize || 1) * (1 - .21 * unit(p.dizzy || 0));
  const size = p.look?.earSize || 1;
  // Keep the full ear width as long tips fold back during a rearward
  // reach or tumble, when the crown passes close to the frame.
  const tuck = max(p.curl, unit(4 * (p.dizzy || 0)), (p.attack || 0) * unit(-front * 3));
  // Fold outward as the wrists pass over the temples, leaving a clear
  // strip of forearm between the tips of the ears and the paws.
  const lifted = rise(p);
  const height = (size - 1.24 * tuck * max(0, size - 1)) * (1 - .17 * lifted);
  c.scale(s * (1 - .37 * farEar) * sqrt(natural * size), natural * height * (1 - .12 * farEar));
  c.rotate(.26 * flick + .46 * p.sleep + .16 * p.purr - .39 * turn * s * p.sprint + .39 * lifted);
  c.beginPath();
  c.moveTo(-5, -.8);
  c.bezierCurveTo(-3, -4.15, 2.2, -9.88, 3.4, -9.35);
  c.bezierCurveTo(4.83, -8.7, 4.15, -.63, 3.1, 2.3);
  let color = coat.earColor || coat.fur;
  if (coat.id === 'bobtail') color = s < 0 ? '#383449' : coat.stripe;
  if (coat.id === 'sphynx' && s > 0) color = coat.stripe;
  fill(c, p.look?.earColor || color, 1.04);
  if (depth > 0) {
    c.globalAlpha = depth;
    c.beginPath();
    c.moveTo(-1.86, -2.83);
    c.quadraticCurveTo(.1, -5.84, 2.5, -7.02);
    c.quadraticCurveTo(3.1, -5.45, 2.23, .24);
    c.lineTo(1.36, -1.49);
    c.lineTo(.64, -.53);
    fill(c, coat.dark ? '#de7c9c' : '#f98176');
    c.beginPath(); c.moveTo(-.5, -2.66);
    c.quadraticCurveTo(.88, -4.36, 2.19, -5.21);
    c.lineTo(1.65, -.9);
    fill(c, '#ffb4ac');
  }
  c.restore();
}

function eye(c, p, coat, iris, s, yaw) {
  const angle = yaw - s * .47;
  const depth = sin(angle) * unit((sin(yaw) + .36) * 4);
  if (depth < .015) return;
  const close = max(p.blink, unit(2 * p.sleep), unit(3 * p.purr), unit(1.6 * p.stretch), p.curl);
  const ink = (coat.lightInk ?? coat.dark) ? '#ffdb77' : '#402332';
  c.save();
  c.translate((10.18 - 4.23 * cos(yaw) ** 2) * cos(angle), -.06 + .35 * p.gazeY);
  c.scale(sqrt(depth), .63 + .37 * unit(depth * 4));
  if (iris || p.purr > .1 || !coat.dark) {
    const blush = coat.dark ? '#c8688a' : '#ff847c';
    oval(c, 1.83 * s, 3.02, 1.74, .82, blush);
    if (iris || p.purr) {
      for (const i of sides) oval(c, 1.83 * s + i * .51, 3.07, .17, .42, '#ffbfbd', 0, .48);
    }
  }
  const size = p.look?.eyeSize || 1;
  const color = p.look?.eyeColor;
  if (size !== 1) c.scale(size, size);
  if (p.dizzy > .35 && p.dizzy < 1.85) {
    c.beginPath();
    c.moveTo(-1.48, -1.48); c.lineTo(1.48, 1.48);
    c.moveTo(-1.48, 1.48); c.lineTo(1.48, -1.48);
    line(c, ink, 1);
  } else if (close > .84) {
    c.beginPath();
    c.moveTo(-2.1, .32);
    c.quadraticCurveTo(0, p.purr ? -2.21 : 2, 2.1, .32);
    line(c, ink, .91);
  } else if (iris) {
    c.scale(3.02, 3.32 * (1 - close));
    iris(c, p, color || coat.eye);
    c.beginPath(); c.moveTo(-s, -.25);
    c.bezierCurveTo(-.78 * s, -1.2, .4 * s, -1.5, 1.21 * s, -.49);
    line(c, '#22142e', .23);
  } else {
    c.scale(1, 1 - close);
    const shine = c.createLinearGradient(0,-2.7,0,2.7);
    shine.addColorStop(0, color ? tint('#444', color, '#888') : coat.dark ? '#99401d' : '#124356');
    shine.addColorStop(.65, color || coat.eye);
    shine.addColorStop(1, color ? tint('#ddd', color, '#888') : coat.dark ? '#ffed7b' : '#bdffb5');
    oval(c, 0, 0, 2.47, 2.73, shine, .61);
    const dx = p.gazeX * .41, dy = p.gazeY * .53;
    oval(c, dx, -.38 + dy, 1.91, 2.17, '#25182c');
    oval(c, dx - .72, -1.28 + dy, .81, .81, '#fffdf0');
    oval(c, dx + 1.03, .59 + dy, .39, .39, '#fffdf0');
  }
  c.restore();
}

function muzzle(c, p, coat, turn, front) {
  const show = unit((front + .38) * 3.06);
  if (!show) return;
  c.save();
  // The muzzle is part of the cheek. Keep its chin inside the jaw and
  // let the nose turn a little farther than the whisker roots.
  c.translate(turn * (coat.id === 'sphynx' ? 5.82 : 6.82), 2.18);
  c.scale((.56 + .44 * max(front, 0)) * show, .72 + .28 * max(front, 0));
  const ink = coat.id === 'soot' && coat.lightInk !== false ? '#ffe0c5' : coat.ink;
  c.beginPath();
  c.moveTo(0, -1.44);
  c.bezierCurveTo(-2.45, -1.44, -2.5, .48, -4.08, .57);
  c.bezierCurveTo(-7.91, 1.1, -4.82, 5.44, 0, 5.45);
  c.bezierCurveTo(4.82, 5.44, 7.91, 1.1, 4.08, .57);
  c.bezierCurveTo(2.5, .48, 2.45, -1.44, 0, -1.44);
  fill(c, coat.bib);
  c.translate(turn * 1.27, 0);
  const meow = p.action === 'speak' ? .72 + .28 * sin(13 * p.time) : 0;
  const happy = max(p.purr, .72 * p.paw, p.stretch, meow);
  if (happy > .08) {
    oval(c, 0, 1.54 + .92 * happy, 1.31, 1.47 * happy, '#853348', .55);
    oval(c, 0, 1.54 + 1.55 * happy, .86, .57 * happy, '#ff889a');
  }
  c.beginPath();
  c.moveTo(-2.13, 1.25);
  c.quadraticCurveTo(-1.26, 2.88, 0, 1.13);
  c.quadraticCurveTo(1.26, 2.88, 2.13, 1.25);
  c.moveTo(0, 1.13);
  c.lineTo(0, .35);
  line(c, ink, .61);
  c.beginPath();
  c.moveTo(-1.09, .06);
  c.bezierCurveTo(-1.88, -1.16, 1.88, -1.16, 1.09, .06);
  c.quadraticCurveTo(0, 1.63, -1.09, .06);
  c.strokeStyle = coat.ink;
  fill(c, coat.roundEars || coat.id === 'shorthair' ? coat.ink : '#fb7889', .41);
  c.restore();
}

// Round forehead, sloping temples and a lower, wider pair of cheek tufts.
function skull(c, coat, turn) {
  if (coat.round) {
    c.beginPath();
    c.ellipse(0, -.58, 11.8, 9.43, 0, 0, tau);
    return;
  }
  if (coat.id === 'sphynx') {
    c.beginPath();
    c.moveTo(-11.62, -3.72);
    c.bezierCurveTo(-11.32, -11.34, 11.32, -11.34, 11.62, -3.72);
    c.bezierCurveTo(12.07, 2.69, 3.48, 8.24, 0, 8.24);
    c.bezierCurveTo(-3.48, 8.24, -12.07, 2.69, -11.62, -3.72);
    c.closePath();
    return;
  }
  c.beginPath();
  c.moveTo(-11.18, -.38);
  c.bezierCurveTo(-10.26, -6.84, -6.64, -9.31, 0, -9.31);
  c.bezierCurveTo(6.64, -9.31, 10.26, -6.84, 11.18, -.38);
  const right = unit(turn), left = unit(-turn);
  c.quadraticCurveTo(11.84, .17, 12.03 - .47 * right, .88);
  c.lineTo(11.26 + .31 * right, 1.14);
  c.quadraticCurveTo(12.2 - .64 * right, 2.2, 12.15 - .96 * right, 2.73);
  c.lineTo(11.06, 2.73);
  c.bezierCurveTo(9.62, 10.16, -9.62, 10.16, -11.06, 2.73);
  c.lineTo(-12.15 + .96 * left, 2.73);
  c.quadraticCurveTo(-12.2 + .64 * left, 2.2, -11.26 - .31 * left, 1.14);
  c.lineTo(-12.03 + .47 * left, .88);
  c.quadraticCurveTo(-11.84, .17, -11.18, -.38);
  c.closePath();
}

function head(c, p, coat, iris, yaw) {
  const turn = cos(yaw), front = sin(yaw);
  c.anchor?.('head', 0, 0, 10.42);
  c.save();
  c.scale(1 - .17 * turn * turn, 1);
  mane(c, p, coat, turn);
  if (coat.id !== 'fold') for (const s of sides) ear(c, p, coat, s, turn, front);
  skull(c, coat, turn);
  fill(c, coat.fur, 1.07);
  c.save();
  skull(c, coat, turn); c.clip();
  c.beginPath(); c.moveTo(-12, 1.48);
  c.bezierCurveTo(-8, 8.31, 7.56, 8.42, 12, 1.43);
  c.lineTo(12, 10); c.lineTo(-12, 10);
  fill(c, coat.shade);
  mask(c, coat, turn, front);
  if (coat.bands) {
    for (const i of [-1, 0, 1]) {
      const x = turn * 5.81 + 3.27 * i;
      const y = -4.64 - abs(i) * .9 - 3 * unit(-front);
      c.beginPath(); c.moveTo(x - 1.52, -10);
      c.quadraticCurveTo(x - .93, y + .2, x + turn * 1.04 - i * .57, y);
      c.quadraticCurveTo(x + 1.11, y - .46, x + 1.52, -10);
      fill(c, coat.stripe);
    }
    for (const s of sides) {
      c.save();
      c.globalAlpha = unit(1 - 1.36 * turn * s);
      c.scale(s, 1);
      for (const y of [-1.66, .84]) {
        c.beginPath(); c.moveTo(11.95, y - .95);
        c.quadraticCurveTo(10, y - .49, 8.12, y + 1.19);
        c.quadraticCurveTo(10.92, y + .63, 11.88, y + 1.02);
        fill(c, coat.stripe);
      }
      c.restore();
    }
  }
  const light = coat.light || (coat.id === 'snorlax' ? '#ffcc85' : coat.bib);
  oval(c, -5.35, -6.4, 1.51, .56, light, 0, -.4);
  oval(c, -7.36, -5.07, .5, .45, light);
  muzzle(c, p, coat, turn, front);
  for (const s of sides) eye(c, p, coat, iris, s, yaw);
  c.restore();
  if (!c.singleOutline) {
    skull(c, coat, turn); line(c, coat.ink, .86);
  }
  if (coat.id === 'fold') for (const s of sides) ear(c, p, coat, s, turn, front);
  if (iris && coat.id === 'snorlax') pin(c, yaw);
  if (iris && coat.id === 'soot' && front > .01) {
    c.save(); c.translate(7.56 * turn, -5.78);
    c.scale(front, 1); moon(c, 0, 0, 1.91); c.restore();
  }
  for (const s of sides) {
    const visible = unit(sin(yaw - s * .43) * 1.68 + .08);
    if (!visible) continue;
    c.save();
    c.translate((coat.id === 'sphynx' ? 5.16 : 6.15) * turn + 5.3 * s * max(0,front), 3.79);
    const fold = rise(p) * unit((s * (p.aimX || 0) + 16) / 12);
    c.scale(s * visible * (1 - .17 * abs(turn)) * (1 - .61 * fold), 1);
    c.beginPath(); c.moveTo(.66, 0);
    const twitch = .94 * (p.beat || 0) + .46 * p.purr;
    c.quadraticCurveTo(5.9, -1.49, 9.36, -1.03 - twitch);
    c.moveTo(.42, 1.1); c.quadraticCurveTo(5.41, 1.18, 9.17, 3.04 - twitch);
    line(c, (coat.lightInk ?? coat.dark) ? '#ffe3c8' : '#723533', .52);
    c.restore();
  }
  c.restore();
}

function tail(c, p, coat, hip, x, z, gather) {
  // Each part of the tail follows the previous one with a phase lag.
  // A turn pulls the tip sideways while the root still trails the spine.
  const swing = lag => sin(2.18 * p.time - lag) + .73 * p.travel * sin(p.stride - 1.48 * lag);
  const run = p.travel * p.sprint * (1 - (p.climb || 0));
  const sit = p.sit * (1 - gather);
  const lean = Math.tanh(-1.62 * x - 2.02 * z * abs(z));
  const reach = (15.71 + 3.93 * sit + 3.91 * run) * lean;
  const trail = 3.32 * (p.turn || 0) + p.tilt;
  const sway = 1.62 * swing(.64) + .7 * trail;
  const flick = 2.61 * swing(1.6) + 1.48 * trail + 1.21 * (p.beat || 0);
  const rear = standForReach(p, rise(p));
  const lift = (1 - rear) * (1 - sit);
  const a = hip;
  const b = [a[0] + reach * (.89 - .58 * sit) + .58 * swing(0), a[1] + 2.48 + 6.8 * sit - .63 * sway];
  const d = [a[0] + reach * (1.15 + .23 * sit - .43 * run) + sway,
    a[1] - (22.63 - 20.71 * run + 1.76 * swing(.87)) * lift + 9.25 * sit];
  const e = [a[0] + reach * (.64 + .32 * sit + .4 * run) + flick,
    a[1] - (19.42 - 13.3 * run + 2.34 * swing(1.62)) * lift + 1.37 * sit];
  if (rear) {
    // Counterbalance a raised chest with the tail streaming down and out.
    b[0] = mix(b[0], a[0] + .29 * reach, rear);
    b[1] += 6.2 * rear;
    d[1] += 10.2 * rear;
    e[0] = mix(e[0], a[0] + 1.42 * reach + flick, rear);
    e[1] += (5.7 + 1.25 * swing(1.62)) * rear;
  }
  // Let gravity take the tail as the rear paws find the wall.
  if (p.climb) {
    b[1] = mix(b[1], a[1] + 4, p.climb);
    d[1] = mix(d[1], a[1] + 13, p.climb);
    e[1] = mix(e[1], a[1] + 16 + .6 * flick, p.climb);
  }
  // Wrap around the flank and tuck the tip under the chin at rest.
  const nest = -12.4 * (x + z);
  b[0] = mix(b[0], nest * 1.62, gather);
  b[1] = mix(b[1], -12, gather);
  d[0] = mix(d[0], nest, gather);
  d[1] = mix(d[1], .47 - 7.21 * p.curl, gather);
  e[0] = mix(e[0], nest * .16 + .17 * flick, gather);
  e[1] = mix(e[1], -2.73 - 6.7 * p.curl, gather);
  const r = coat.tail || (coat.dark ? 1.97 : 2.28);
  // Reserve space for the sticker edge when a landing widens the body.
  const limit = 31.7 / (1 + .5 * max(0, p.squash || 0)) - max(r, coat.id === 'lion' ? 3.13 : 2.34);
  for (const pt of [b, d, e]) pt[0] = min(limit, max(-limit, pt[0]));
  if (coat.id === 'bobtail') {
    // Anchor the puff inside the haunch even when the turn and the
    // lateral swish pull in the same direction.
    const [px, py] = limitReach(hip[0], hip[1], hip[0] + .48 * reach - x * 2.63,
      hip[1] - 2.04 - 1.53 * sin(4.71 * p.time) - 1.41 * p.travel * cos(p.stride), 8.24);
    oval(c, px, py, 4.32, 4.71, '#383449', .81, -.52);
    oval(c, px - 1.26, py - .7, 2.86, 3.64, coat.stripe, 0, .27);
    oval(c, px - 1.3, py - 2.27, 1.27, .68, coat.bib);
    return;
  }
  c.save();
  c.beginPath();
  c.moveTo(...a);
  c.bezierCurveTo(...b, ...d, ...e);
  if (!c.singleOutline) line(c, coat.ink, r * 2 + 1.61);
  line(c, coat.tailColor || coat.fur, r * 2);
  if (z < -.47) oval(c, ...a, r + 1.13, r + 1.13, coat.tailColor || coat.fur);
  if (coat.bands) {
    const tip = coat.id === 'tiger' || coat.id === 'bengal' ? coat.stripe : coat.sock;
    for (const t of [.4, .66, .92]) {
      const u = 1 - t;
      const at = i => u ** 3 * a[i] + 3 * t * u * u * b[i] + 3 * t * t * u * d[i] + t ** 3 * e[i];
      const tangent = i => u * u * (b[i] - a[i]) + 2 * u * t * (d[i] - b[i]) + t * t * (e[i] - d[i]);
      c.save();
      c.translate(at(0), at(1));
      c.rotate(atan2(tangent(1), tangent(0)));
      c.beginPath();
      c.moveTo(-1, -r);
      c.quadraticCurveTo(.12, 0, -1, r);
      c.lineTo(1.03, r);
      c.quadraticCurveTo(2.15, 0, 1.03, -r);
      fill(c, t > .9 ? tip : coat.stripe);
      c.restore();
    }
    oval(c, ...e, r, r, tip);
  } else if (coat.id === 'lion') {
    c.strokeStyle = coat.ink;
    oval(c, ...e, 2.38, 3.13, coat.stripe, .82, atan2(e[1] - d[1], e[0] - d[0]) + PI / 2);
    oval(c, e[0] - .36, e[1] - .81, .82, 1.09, '#c8532c');
  } else if (coat.id === 'munchkin') {
    oval(c, ...e, r, r, coat.sock);
  } else if (coat.ruff) {
    oval(c, e[0] - .61, e[1] - .74, r * .53, r * .28, coat.bib, 0, -.37);
  }
  c.restore();
}

// Work in a spine-aligned frame with the dorsal side always up. Reflecting
// the frame when facing left keeps the saddle and belly on the same sides.
function torso(c, coat, hip, chest, sit, nest, x, z, arch) {
  const dx = chest[0] - hip[0], dy = chest[1] - hip[1];
  const length = hypot(dx, dy);
  const r = 7.14 + 1.12 * sit + .55 * nest + (coat.bulk || 0);
  const side = unit(abs(x) * 1.9 - .25);
  c.save();
  c.translate(...hip);
  c.scale(dx < 0 ? -1 : 1, 1);
  c.rotate(atan2(dy, abs(dx)));
  c.beginPath();
  c.moveTo(0, -r);
  c.bezierCurveTo(-1.36 * r, -r, -1.39 * r, r, 0, r);
  c.bezierCurveTo(length * .49, r - 2.76 * side, length + 6.92, 8.3, length + 6.92, 0);
  c.bezierCurveTo(length + 6.92, -7.84, length * .64, -r - arch, 0, -r);
  fill(c, coat.fur, 1.02);
  c.clip();
  c.globalAlpha = side;
  c.beginPath();
  c.moveTo(-8, 0);
  c.bezierCurveTo(-4, r, length - 4, r - 5, length + 7, 2);
  c.lineTo(length + 7, 10); c.lineTo(-8, 10);
  fill(c, coat.shade);
  if (coat.bands && coat.id !== 'bengal') {
    for (let i = 0; i < 3; i++) {
      const u = -2.3 + 4.11 * i;
      const tip = -r + (i === 1 ? 6.1 : 4.6);
      c.beginPath(); c.moveTo(u - 1.89, -r - 2.2);
      c.quadraticCurveTo(u - 1.41, tip - 1.61, u + .88, tip);
      c.quadraticCurveTo(u + 1.27, tip - 2.21, u + 1.66, -r - 2.2);
      fill(c, coat.stripe);
    }
  } else flank(c, coat, r);
  if (z > -.44) {
    c.globalAlpha = unit((z + .44) * 4);
    oval(c, length + 1.04 * side, 1.31 * side, 5.42, 5.84, coat.bib);
  }
  c.restore();
  if (z < -.54) saddle(c, coat, hip, r, unit((-z - .54) / .46));
}

// The paw rolls away from the floor at toe-off. Spread the digits and
// turn the pad towards the viewer as the paw opens for a catch.
function toes(c, coat, x, far, fore, roll, pad, open) {
  const w = (fore ? 2.94 : 3.13) + .32 * (coat.bulk || 0) - .25 * open;
  const h = 2.05 + .89 * open;
  const color = far ? (coat.id === 'snorlax' ? '#ffcf9b' : coat.shade) : coat.sock;
  c.rotate(roll);
  c.beginPath();
  c.moveTo(-w, .28);
  const spread = fore && open > .15;
  if (spread) {
    const split = h * (.97 - .21 * open);
    c.bezierCurveTo(-w, -.64 * h, -.67 * w, -h, -.34 * w, -split);
    c.bezierCurveTo(-.22 * w, -1.12 * h, .22 * w, -1.12 * h, .34 * w, -split);
    c.bezierCurveTo(.67 * w, -h, w, -.64 * h, w, .25);
  } else {
    c.bezierCurveTo(-w, -h * .75, -1.15, -h, 0, -h);
    c.bezierCurveTo(1.53, -h, w, -.74 * h, w, .25);
  }
  c.bezierCurveTo(w, h, w * .58, h, 0, h);
  c.bezierCurveTo(-w * .66, h, -w, h * .82, -w, .28);
  fill(c, color);
  if (spread) {
    c.globalAlpha = c.singleOutline ? .66 * open : 1;
    const ink = coat.dark ? '#b7a5c9' : c.singleOutline ? coat.shade : coat.ink;
    line(c, ink, c.singleOutline ? .42 : .84);
    c.globalAlpha = 1;
  } else if (!c.singleOutline) {
    c.beginPath();
    c.moveTo(-w * .83, -.53 * h);
    c.bezierCurveTo(-w * 1.19, .25 * h, -w, h, 0, h);
    c.bezierCurveTo(w, h, 1.18 * w, .38 * h, .86 * w, -.5 * h);
    if (open > .15) c.quadraticCurveTo(0, -1.58 * h, -w * .83, -.53 * h);
    line(c, coat.dark && open > .15 ? '#b7a5c9' : coat.ink, .84);
  }
  if (pad > .15) {
    c.globalAlpha = unit((pad - .15) * 2.6);
    const beans = coat.dark ? '#ff95a4' : '#f4828e';
    oval(c, 0, .9, 1.37, .93, beans);
    for (let i = -1; i <= 1; i++)
      oval(c, i * 1.32, -1.27 + .46 * abs(i), .51, .62, beans, 0, .43 * i);
  } else if (!far) {
    for (const s of sides) {
      const toe = s * .74 + x * .54;
      c.beginPath();
      c.moveTo(toe, 1.78);
      c.quadraticCurveTo(toe + s * .18, 1.21, toe + .32 * x, .76);
      line(c, coat.light || coat.shade, .49);
    }
  }
}

// Draw along each bone's own normal. A sharply folded wrist should still
// taper into the pad instead of turning into a constant-width tube.
export function raisedLeg(c, length, bend, wrist, thigh, upper, lower, ink, weight) {
  const first = max(.01, hypot(thigh, bend)), last = max(.01, hypot(length - thigh, bend));
  const a = thigh / first, b = bend / first, d = (length - thigh) / last, e = -bend / last;
  const radius = mix(upper, lower, .52);
  const round = min(4.3, .72 * thigh, .72 * (length - thigh));
  c.beginPath();
  c.moveTo(upper * a, -upper * b);
  c.bezierCurveTo(.49 * bend + upper * a, .49 * thigh - upper * b,
    bend + radius, thigh - round, bend + radius, thigh);
  c.bezierCurveTo(bend + radius, thigh + round,
    wrist + lower * d, .77 * length - lower * e, lower * d, length - lower * e);
  c.lineTo(-lower * d, length + lower * e);
  c.bezierCurveTo(wrist - lower * d, .77 * length + lower * e,
    bend - radius, thigh + round, bend - radius, thigh);
  c.bezierCurveTo(bend - radius, thigh - round,
    .49 * bend - upper * a, .49 * thigh + upper * b, -upper * a, upper * b);
  // Stroke only the two contours. Fill the rounded cap over the seam
  // where the upper arm turns into the chest.
  if (weight) {
    c.save();
    c.globalAlpha = weight;
    line(c, ink, c.singleOutline ? .76 : 1.58);
    c.restore();
  }
  c.bezierCurveTo(-upper * (a + 1.3 * b), upper * (b - 1.3 * a),
    upper * (a - 1.3 * b), -upper * (b + 1.3 * a), upper * a, -upper * b);
  c.closePath();
  c.fill();
}

// Turn the pad along the final tangent, independently of the upper arm.
// Mittens point along positive y, bare toes point along negative y.
export function wristRoll(dx, dy, wrist, roll, wave, mitten) {
  const span = max(.01, hypot(dx, dy));
  const x = .23 * dx - dy * wrist / span, y = .23 * dy + dx * wrist / span;
  if (mitten) return atan2(-x, y);
  return mix(roll, .72 * atan2(x, max(1, -y)), wave * unit(-dy / 6));
}

// The nearer forearm can cover the collar, whiskers and ear. Leave the
// eyes and muzzle clear when a projected wrist passes behind the cheek.
export function protectFace(c, head, width, height) {
  c.beginPath();
  c.rect(-64, -80, 128, 128);
  c.moveTo(head[0] + width, head[1]);
  c.ellipse(...head, width, height, 0, 0, -tau, true);
  c.closePath();
  c.clip();
}

// In a frame from shoulder to ankle, the elbow trails a lifting forepaw.
// The rear knee points forward while the hock folds the opposite way.
function limb(c, p, coat, leg, x) {
  const { root, foot, fore, layer, curl, flex } = leg;
  const dx = foot[0] - root[0], dy = foot[1] - root[1], len = hypot(dx, dy);
  const far = !layer;
  const thickness = .46 * (coat.bulk || 0);
  const shoulder = (fore ? 3.41 : 4.29 + .51 * p.sit) + thickness;
  const ankle = (fore ? 2.21 : 2.37) + thickness;
  const [knee, wrist] = fore ? forearm(root, foot, p.facing, leg.s, leg.lift, flex, leg.around, leg.edge)
    : [curl * (1.56 + 1.12 * flex), -curl * (1.31 + .87 * flex)];
  const radius = (fore ? 2.67 : 3.16) + thickness;
  const thigh = len * (fore ? .49 : .35);
  const shin = len * .73;
  c.save();
  c.translate(...root);
  c.rotate(atan2(-dx, dy));
  const color = far ? coat.shade : coat.fur;
  c.beginPath();
  if (fore && leg.lift > .1) {
    leg.roll = wristRoll(dx, dy, wrist, leg.roll, leg.open, p.mittens);
    const depth = far ? 1 : unit(leg.s * x);
    const scale = 1 - .13 * depth;
    c.fillStyle = color;
    const ink = coat.dark ? coat.light || coat.stripe || coat.bib : coat.ink;
    raisedLeg(c, len, knee, wrist, thigh, shoulder * .88 * scale, ankle * .89 * scale,
      c.singleOutline ? ink : coat.ink, c.singleOutline ? .48 * leg.lift : 1);
    if (!far && depth) {
      c.globalAlpha = depth;
      c.fillStyle = coat.shade;
      c.fill();
      c.globalAlpha = 1;
    }
    if (coat.id === 'snorlax' && leg.open > .1) {
      c.save();
      c.clip();
      c.translate(knee, thigh);
      c.scale(knee < 0 ? -1 : 1, 1);
      c.globalAlpha = .8 * leg.open;
      c.beginPath();
      c.moveTo(3.2, -1.52);
      c.quadraticCurveTo(1.05, -.87, -.44, .44);
      c.quadraticCurveTo(1.4, .14, 3.4, .14);
      fill(c, coat.stripe);
      c.restore();
    }
  } else {
    c.moveTo(-shoulder, 0);
    c.bezierCurveTo(-shoulder, thigh * .48, knee - radius, thigh * .68, knee - radius, thigh);
    c.bezierCurveTo(knee - radius, thigh * 1.38, wrist - ankle, shin - len * .09, wrist - ankle, shin);
    c.quadraticCurveTo(wrist - ankle, shin + len * .12, -ankle, len);
    c.lineTo(ankle, len);
    c.quadraticCurveTo(wrist + ankle, shin + len * .12, wrist + ankle, shin);
    c.bezierCurveTo(wrist + ankle, shin - len * .09, knee + radius, thigh * 1.38, knee + radius, thigh);
    c.bezierCurveTo(knee + radius, thigh * .68, shoulder, thigh * .48, shoulder, 0);
    if (far || !fore) c.bezierCurveTo(shoulder, -4.56, -shoulder, -4.56, -shoulder, 0);
    c.fillStyle = color;
    c.fill();
    if (!c.singleOutline) line(c, coat.ink, .86);
  }
  if (coat.id === 'tiger' || coat.id === 'bengal') {
    c.beginPath(); c.moveTo(knee - radius, thigh - 1.09);
    c.quadraticCurveTo(knee + .17, thigh + .11, knee + 1.14, thigh + .14);
    c.quadraticCurveTo(knee + .21, thigh + 1.08, knee - radius, thigh + .98);
    fill(c, coat.stripe);
  }
  if (fore && p.outfit) sleeve(c, p, 0, 0, shoulder, len, knee, far);
  c.restore();
  if (!leg.present) paw(c, p, coat, leg, x);
}

function paw(c, p, coat, leg, x) {
  c.save();
  c.translate(...leg.foot);
  c.anchor?.('foot', 0, 2.46, leg.planted);
  if (p.mittens && leg.fore) mitten(c, p, 0, 0, 2.67 + .31 * leg.open,
    leg.lift > .1 ? leg.roll : atan2(leg.root[0] - leg.foot[0], leg.foot[1] - leg.root[1]));
  else toes(c, coat, x, !leg.layer, leg.fore, leg.roll, leg.pad, leg.open);
  c.restore();
}

// Keep the midpoint reachable by both wrists. In coordinates along the
// target ray, the two shoulder offsets are mirrored. The farther shoulder
// sets the available length, including the spacing between the two pads.
function gripPoint(hub, root, tx, ty, span, offsetX, offsetY) {
  const dx = tx - hub[0], dy = ty - hub[1];
  const sx = root[0] - hub[0] - offsetX, sy = root[1] - hub[1] - offsetY;
  const along = abs(dx * sx + dy * sy) / max(.001, hypot(dx, dy));
  const across2 = sx * sx + sy * sy - along * along;
  const range = sqrt(max(0, span * span - across2)) - along;
  return limitReach(hub[0], hub[1], tx, ty, range);
}

// A pointer close to the face still specifies a direction. Project that
// direction to the outer reach before solving the wrists, so a short
// upward drag clears the brow too. Ease out the direction near zero.
export function reachPose(p) {
  if (p.action === 'speak' && !p.paw && !p.travel && !p.climb) {
    const accent = sin(PI * p.time) ** 2;
    return { ...p, paw: accent * (.86 + .14 * sin(4 * PI * p.time)) };
  }
  if (!(p.aimY < 0 && (p.paw || p.drag))) return p;
  const distance = hypot(p.aimX || 0, p.aimY);
  if (distance >= 23) return p;
  const scale = mix(1, 23 / max(5, distance), unit(-p.aimY / 2));
  return { ...p, aimX: (p.aimX || 0) * scale, aimY: p.aimY * scale };
}

// Even a level press takes the weight off both forefeet. A low target
// keeps some flex in the hind legs. Only a high catch lifts the shoulders
// all the way to the ears. Keep this independent of which paw leads.
export function standForReach(p, overhead) {
  if (p.action === 'dance') return .58 * p.paw;
  const down = unit((p.aimY || 0) / 18);
  const press = max(p.attack || 0, p.drag || 0) * (1 - (p.climb || 0));
  return overhead + max(0, press - overhead) * (.85 - .16 * down);
}

// In three-quarter view the raised hands meet beside the leading ear.
// For a centered lift the two elbows still open on opposite sides.
function catchSide(p) {
  const aim = (p.aimX || 0) + 11 * cos(p.facing);
  const turn = unit((abs(aim) - 3) / 9);
  return Math.sign(aim) * turn * turn * (3 - 2 * turn);
}

// A long reach draws the rib cage over the planted feet. The chin follows
// the shoulders on a high lift, then tucks clear of a sideways swipe.
export function leanForReach(p, chest, head, lean, overhead) {
  const strain = unit((hypot(p.aimX || 0, p.aimY || 0) - 9) / 14);
  const shift = lean * (2.74 + 3.14 * strain * strain * (3 - 2 * strain));
  chest[0] += shift;
  const side = catchSide(p);
  chest[0] += 1.41 * overhead * side;
  head[0] += shift * (.57 + .53 * overhead) + overhead * (3.22 * cos(p.facing) - 5.64 * side);
}

// Rotate both sockets with the rib cage. At profile their separation
// projects onto the vertical axis. The same axis separates the knuckles.
export function shoulder(hub, facing, side, radius) {
  return [hub[0] + side * radius * sin(facing), hub[1] - side * 1.38 * cos(facing)];
}

// In the frame from shoulder to pad, solve the two equal foreleg bones
// for the elbow's distance from their chord. A forward reach bends down,
// an overhead reach bends out around the cheek. The wrist follows a
// shorter arc and stays on the same side of the chord as the elbow.
export function forearm(root, foot, facing, side, lift, flex, around = 0, edge = 0) {
  const dx = foot[0] - root[0], dy = foot[1] - root[1];
  const span = max(.01, hypot(dx, dy));
  const spare = sqrt(max(0, 8.74 ** 2 - .25 * span * span));
  const arc = min(spare, 6.12 - 1.57 * lift, (.51 - .1 * lift) * span);
  const outward = side * sin(facing);
  const outside = outward + .92 * cos(facing) * unit(-dy / span);
  const bend = Math.tanh((2.43 * outside * dy - 1.14 * dx) / span);
  const walk = -cos(facing) * (1.84 + 1.38 * flex) + .42 * outward;
  // At profile a lifted elbow folds mainly in depth. This keeps the
  // nearer foreleg below the farther one as the wrists converge.
  const profile = abs(cos(facing)) * unit(-dy / span);
  let elbow = mix(min(arc, max(-arc, walk)), arc * bend * (1 - .32 * profile), lift);
  // The arm turns into the picture plane above the cheek. Guide its
  // projected elbow around the temple while leaving the pad fixed.
  if (around && dy < 0) {
    const offset = edge - mix(root[0], foot[0], .49);
    const projected = offset * span / min(-.58 * span, dy);
    elbow = mix(elbow, max(-14.6, min(14.6, projected)), around * unit(-dy / (.66 * span)));
  }
  return [elbow, elbow * (.36 + .13 * lift + .2 * around)];
}

// Let the upper arm emerge from the chest below the jaw, even when the
// socket is hidden behind the head. Resolve the grip before projecting it.
export function liftArm(root, tip, head, hip, chest, facing, side, wave, overhead, width) {
  const around = unit((head[1] - tip[1] + 1) / 9) * wave * unit(overhead * 4);
  if (!around) return { around: 0, edge: 0 };
  const lateral = tip[0] - head[0];
  const across = unit((abs(lateral) - 4) / 7);
  const outside = mix(Math.tanh(2.64 * (side * sin(facing) + .45 * cos(facing))),
    lateral < 0 ? -1 : 1, across);
  root[1] += max(0, head[1] + 9.57 - root[1]) * around;
  // Keep the root inside the ribs in oblique views. The closest point
  // on the spine follows the lean, including on narrow-bodied breeds.
  const dx = hip[0] - chest[0], dy = hip[1] - chest[1];
  const t = unit(((root[0] - chest[0]) * dx + (root[1] - chest[1]) * dy) / max(.01, dx * dx + dy * dy));
  const socket = limitReach(chest[0] + dx * t, chest[1] + dy * t, root[0], root[1], 5.36);
  root[0] = mix(root[0], socket[0], around);
  root[1] = mix(root[1], socket[1], around);
  const split = side * (sin(facing) + .83 * outside * cos(facing));
  return { around, edge: head[0] + (width + .4 + .97 * across) * outside + 2.17 * across * split };
}

// Both cats lift beside the cheek and then curl their wrists inward. For
// an overhead catch, the pads meet just above the brow. The first paw
// stays on target while the second one folds up from the chest.
export function forepaw(p, root, nose, foot, s, wave, rear, hub = root) {
  const attack = max(p.attack || 0, p.drag || 0);
  const both = !p.side || p.drag;
  const join = both ? supportWeight(p, -s) : 0;
  const ax = p.aimX || 0, ay = p.aimY || 0;
  const salute = p.action === 'wave' || p.action === 'dance';
  const span = (salute ? 14.34 : 12.72) + 3.61 * attack + 1.04 * rear;
  const high = unit((-ay - 4) / 14);
  const lateral = s * sin(p.facing), forward = cos(p.facing);
  const local = (out, ahead, up) => localHand(p, s, ...root, out, ahead, up);
  let [tx, ty] = local(4.2 + 3.2 * high, 3.8 + 4 * high, 2.76 - 9.6 * high);
  if (salute) {
    // Swing from the elbow. In profile the forearm projects forwards,
    // so the paw still clears the chest when the shoulders overlap.
    const greeting = p.action === 'wave';
    const sweep = greeting ? p.sweep ?? cos(13 * p.time) : s * sin(p.stride * .5);
    [tx, ty] = local((greeting ? 12.12 : 10.46) - 1.36 * sweep,
      4.6 + 9.04 * forward * forward, -6.7 - 2.86 * sweep);
    [tx, ty] = clearFace(...root, tx, ty, span, ...nose, 13.1, 10.27);
  } else if (p.action === 'speak') {
    [tx, ty] = local(6.46, 8.9, .63 + 1.2 * sin(4 * PI * p.time));
    [tx, ty] = clearFace(...root, tx, ty, span, ...nose, 13.1, 10.27);
  } else if (p.action === 'groom') {
    tx = nose[0] + lateral * 6.3 + 6.9 * forward;
    ty = nose[1] + 4.13;
  }
  let blend = 0, gripX = 0, gripY = 0;
  if (attack) {
    const room = unit((15 - abs(ax - nose[0])) / 9);
    // The leading cheek steers both wrists around the eye line. The
    // projected jaw is an ellipse, so a diagonal reach can graze it.
    const side = catchSide(p);
    const brow = mix(ax, nose[0] + 14.68 * side + .34 * (ax - nose[0]) * (1 - abs(side)),
      high * max(room, unit((18 - abs(ax)) / 6)));
    const clearance = unit((24 - abs(ax - nose[0])) / 21);
    const cheek = Math.tanh((ax + 3 * forward + 3.8) / 12);
    let center = mix(brow, nose[0] + 14.16 * cheek, sin(PI * high) * clearance);
    const low = max(ay - 18, mix(hub[1] + 1.48, nose[1] + 11.62, room));
    let height = mix(min(-5.72 - 2.28 * room, low), nose[1] - 15.26 + 2.8 * abs(side), high);
    const dx = center - nose[0], dy = height - nose[1];
    const clear = max(.42, hypot(dx / 14.2, dy / 10.66));
    if (clear < 1) {
      center = nose[0] + dx / clear;
      height = nose[1] + dy / clear;
    }
    const progress = unit(attack / wave);
    const curve = sin(PI * progress);
    // An unaimed tap in the gallery follows the selected shoulder.
    // A pointer drag already supplies the target in drawing coordinates.
    if (p.planned && !ax && !ay && (p.action === 'left' || p.action === 'right' || p.action === 'both')) {
      if (both) [center, height] = localHand(p, s, ...hub, 0, 12.7, 2.15);
      else [center, height] = local(10.36, 8.6, -1.94);
      [center, height] = clearFace(...root, center, height, span, ...nose, 13.1, 10.27);
    }
    tx = mix(tx, center + (lateral * 6.12 + forward * 1.5) * high ** 2, progress)
      + (lateral + forward * .68) * (1.82 + 3.6 * high) * curve;
    ty = mix(ty, height, progress) - 1.61 * curve;
    if (join) {
      const sx = lateral * 2.17, sy = -s * forward * 1.68;
      const pair = gripPoint(hub, root, center, height, span, sx, sy);
      blend = progress * join;
      gripX = pair[0] + sx;
      gripY = pair[1] + sy;
    }
  }
  // Both endpoints are already in reach. Applying the soft stop again
  // to the paired target would push the farther wrist off the cursor.
  const end = limitReach(root[0], root[1], tx, ty, span);
  foot[0] = mix(foot[0], mix(end[0], gripX, blend), wave);
  foot[1] = mix(foot[1], mix(end[1], gripY, blend), wave);
  // A joining paw starts under the chin. Arc it outside the eye instead
  // of interpolating straight through the face on its way to the grip.
  if (high && wave < 1) {
    const amount = sin(PI * wave) * high;
    const x = nose[0] + 14.72 * lateral + 11.63 * forward;
    const tip = limitReach(root[0], root[1], x, foot[1], span);
    foot[0] = mix(foot[0], tip[0], amount);
    foot[1] = mix(foot[1], tip[1], amount);
  }
}

export function catContact(p, left, right) {
  if (p.side) return p.side < 0 ? left : right;
  const a = supportWeight(p, -1), b = supportWeight(p, 1);
  // During pickup the second hand can still be a foreleg away. Only
  // transfer as much weight as the first pad can cover until they meet.
  const first = a >= b ? left : right, next = a >= b ? right : left;
  const gap = hypot(next[0] - first[0], next[1] - first[1]);
  const t = min(a, b) / (a + b);
  const amount = a === b ? t : min(t, 2.06 / max(.001, gap));
  return [mix(first[0], next[0], amount), mix(first[1], next[1], amount)];
}

// The free foreleg folds against the chest once the haunches bear weight.
export function foldPaw(root, foot, s, tuck) {
  foot[0] = mix(foot[0], root[0] + 1.25 * s, tuck);
  foot[1] = mix(foot[1], root[1] + 8.18, tuck);
}

// At full climb each turn of the follower's phase covers 72 native units.
// Reverse the planted phase on the wall so the pads stay fixed on ascent.
export function wallStep(p, root, foot, s, fore) {
  const step = pawStep(p.stride - (s > 0 ? PI : 0) - (fore ? 1.5 : 0), 72 / 2.36, .48);
  const x = cos(p.facing);
  const tx = x * ((fore ? 14.23 : 9.5) - 3.65 * step.lift) + 1.21 * s * sin(p.facing);
  const ty = (fore ? -25 : -7.2) - step.forward - .78 * x * s;
  const tip = limitReach(root[0], root[1], tx, ty, fore ? 17.3 : 16.25);
  foot[0] = mix(foot[0], tip[0], p.climb);
  foot[1] = mix(foot[1], tip[1], p.climb);
  return step.lift;
}

// A scarf sits on the chest. A shirt follows the long axis of the back.
export function dressCat(c, p, hip, chest, facing, bulk) {
  const dx = chest[0] - hip[0], dy = chest[1] - hip[1];
  const long = hypot(dx, dy);
  const scarf = p.outfit === 3;
  const angle = scarf ? .16 * cos(p.facing) : atan2(dx, max(2.34, -dy));
  const seat = (p.sit || 0) * (1 - p.sleep);
  garment(c, p, mix(hip[0], chest[0], scarf ? .87 : .51),
    mix(hip[1], chest[1], scarf ? .87 : .51) + (scarf ? 3.76 : .92 * seat),
    8.08 + bulk, (scarf ? 7.32 : 6.31 + .44 * long + 1.65 * seat) + bulk, angle, facing);
}

function skeleton(p, coat) {
  const { stride, travel, sprint, sleep, time, drag, curl, purr, paw, lift = 0,
    turn = 0, push = 0, jump = 0, climb = 0, strideDistance = 24 + 24 * sprint } = p;
  const x = cos(p.facing), z = sin(p.facing);
  const nest = max(curl, sleep);
  const tumble = p.dizzy ? unit((2.5 - p.dizzy) * 1.5) * unit(p.dizzy * 2.8) : 0;
  const stretch = p.stretch * (1 - nest);
  const attack = max(p.attack || 0, drag);
  const overhead = rise(p);
  const stand = standForReach(p, overhead);
  const wind = max(0, paw - attack) * (1 - climb);
  const guard = attack * unit((7 - (p.aimY || 0)) / 9);
  const crouch = attack * unit(((p.aimY || 0) - 2) / 14);
  const sit = p.sit * (1 - nest) * (1 - stretch) * (1 - .56 * attack);
  const gait = travel * (1 - nest) * (1 - climb);
  const run = sprint * gait;
  const sway = sin(stride) * gait;
  const breath = (.36 + .21 * sleep) * sin((2.35 - .19 * (coat.bulk || 0)) * time);
  // A gallop alternates stretched flight and gathered flight. Shoulder
  // and pelvis dip in turn as the corresponding pair takes the weight.
  const flex = -cos(stride + .41) * run;
  const rock = sin(stride + .41) * run;
  const bounce = cos(stride * 2 + .82) * gait;
  const heave = (.52 + .73 * sprint) * bounce + 1.03 * run + lift * (1 - attack);
  const length = (1 - .49 * sit - .47 * nest + .28 * flex + .1 * jump)
    * (1 - .73 * stand - .57 * climb);
  const lean = attack * (p.aimX || 0) / max(9, hypot(p.aimX || 0, p.aimY || 0));
  const turnIn = -turn * z;
  const leg = (coat.leg || 0) * (1 - nest) * (1 - .38 * sit - .69 * stretch);
  const joint = (along, height) => [x * along, .32 * z * along - height - heave - leg - 7.3 * curl];
  const hip = joint(-7.52 * length, 13.64 - 5.46 * sit - 6.53 * nest + 2.11 * stretch
    - 1.45 * rock - .8 * push + .54 * breath);
  const chest = joint(6.92 * length, 14.7 + breath - 7.47 * nest - 6.12 * stretch
    + 1.52 * rock + climb + 1.1 * push);
  const nose = joint(10.12 * length + 1.83 * stretch, 21.95 + 1.29 * sit + breath
    - 11.45 * nest + 3.61 * curl - 8.4 * stretch - 2.17 * run + .74 * climb + 1.34 * push + rock);
  hip[0] -= 1.65 * turnIn + 2.61 * sleep;
  chest[0] += turnIn + x * 1.24 * climb;
  chest[1] += 1.88 * crouch - 3.46 * climb;
  hip[1] += .56 * gait + 1.83 * climb;
  nose[0] += .38 * p.gazeX + z * .63 * sway - 4.85 * guard * x - 1.1 * wind * x
    + 2.4 * turnIn + 4.52 * sleep - 2.14 * x * climb;
  nose[1] += .58 * p.gazeY + purr * .78 * sin(9 * time) + 1.3 * crouch - 3.32 * guard - .72 * wind - 4.45 * climb;
  // Shift the shoulders toward the catch while the hind feet hold their
  // stance. The chin tucks away from the forearms as they come together.
  chest[1] -= stand * (10.14 - min(0, leg));
  hip[1] -= stand * .84;
  leanForReach(p, chest, nose, lean, overhead);
  nose[1] -= stand * (5.1 - min(0, leg)) - overhead * (1.07 + 1.3 * z * z);
  // The scapulae slide up and out with the raised rib cage. Moving
  // both together leaves the first paw in place during a handoff.
  const hub = [chest[0] + 1.79 * x * stand, chest[1] + 2.3 - 3.62 * overhead];
  const legs = [];
  for (const fore of [false, true]) for (const s of sides) {
    const lead = fore && s === (p.side || 1);
    const wave = fore ? max(drag, lead || !p.side ? paw : 0) * (1 - climb) * supportWeight(p, s) : 0;
    const tuck = fore ? unit(stand * 1.72) : 0;
    const near = (fore ? z : -z) - 1.33 * x * s > 0;
    const layer = near && !(fore && z < -.47) ? 1 : 0;
    // Four walking beats come together in pairs as speed increases.
    const phase = stride - (s > 0 ? PI - 2.39 * sprint : 0) - (fore ? 1.44 + 1.7 * sprint : 0);
    const step = pawStep(phase, strideDistance, .54 - .29 * sprint);
    const swing = step.lift * gait;
    const forward = step.forward * gait;
    const spread = fore ? 3.65 + 1.83 * curl : 5.06 + 1.82 * sit + .78 * stand;
    const across = s * (spread + .64 * swing + .76 * jump);
    const along = (fore ? 7.82 : -7.29) * (1 - .48 * sit - .58 * nest) + forward
      + (fore ? 8.71 * stretch + 3.71 * nest + 2.21 * jump : .92 * sit - 1.32 * jump + 3.92 * stand);
    const knead = fore ? purr * max(0, s * sin(10.8 * time)) : 0;
    const height = (4.04 + 1.97 * sprint + leg * .47) * swing + 3.71 * jump + 1.46 * knead;
    const depth = (z * (.33 * (along - forward) + .62 * forward) - .54 * x * across)
      * (1 - .5 * sit - .81 * nest - .29 * stretch);
    const foot = [x * along + z * across, depth - 2.46 - height - (fore ? 7.32 : 11.47) * curl];
    if (tumble) {
      const wriggle = s * cos(9.34 * time + (fore ? 0 : PI));
      foot[0] += tumble * (s * 1.13 + .91 * wriggle);
      foot[1] -= tumble * (2.57 + 1.79 * wriggle);
    }
    const root = fore ? shoulder(hub, p.facing, s, 3.36 + 1.4 * stand + 1.98 * overhead)
      : [hip[0] + z * s * (4.15 + .78 * sit), hip[1] + .96 - 1.08 * x * s];
    p.plant?.(fore, s, foot, step.lift);
    if (tuck) foldPaw(root, foot, s * z, tuck);
    if (wave) forepaw(p, root, nose, foot, s, wave, overhead, hub);
    const wall = climb ? wallStep(p, root, foot, s, fore) : 0;
    const { around, edge } = liftArm(root, foot, nose, hip, chest, p.facing, s, wave, overhead, 14.72 * (coat.width || 1));
    const bend = mix(x, min(1, max(-1, (foot[0] - root[0]) / 3)), wave);
    const open = max(wave, fore ? curl : 0, tumble);
    const clear = hypot((foot[0] - nose[0]) / (11.3 - 1.62 * unit(-2 * z)), (foot[1] - nose[1]) / 7.28);
    const extension = unit(hypot(foot[0] - root[0], foot[1] - root[1]) / 7);
    legs.push({
      root, foot, fore, layer, s, open, around, edge,
      present: fore && open > .15 && clear >= 1,
      lift: max(wave, tuck, climb), curl: x * extension * (1 - .4 * stand),
      flex: unit(swing + .65 * jump + .75 * wind + .39 * wave + tuck + wall * climb),
      roll: .64 * x * step.roll * gait * (1 - wave) + wave * (.42 * bend + .19 * s * z) - x * 1.24 * climb,
      pad: open * unit(z * 1.56) * (1 - wave * unit((foot[1] - root[1] - 5) / 7)),
      planted: (1 - unit(height / 3.5)) * (1 - wave) * (1 - curl) * (1 - tumble) * (1 - tuck) * (1 - climb),
    });
  }
  const contact = catContact(p, legs[2].foot, legs[3].foot);
  return { hip, chest, nose, legs, contact, x, z, sit, nest, sway, lean, flex, stand };
}

export function drawFeline(c, p, eyes, pet) {
  p = reachPose(p);
  const base = breeds[pet] || (pet === 'soot' ? (eyes ? comicSoot : soot) : (eyes ? comicTabby : tabby));
  const coat = paintedCoat(base, p.look?.coatColor);
  const { travel, sprint, sleep, purr, turn = 0 } = p;
  const { hip, chest, nose, legs, contact, x, z, sit, nest, sway, lean, flex, stand } = skeleton(p, coat);
  c.save();
  c.lineJoin = c.lineCap = 'round';
  c.strokeStyle = coat.ink;
  const back = z < -.47;
  if (!back && nest < .6) tail(c, p, coat, hip, x, z, nest);

  function face() {
    c.save();
    c.translate(...nose);
    c.rotate(.72 * p.tilt + .06 * sway + .22 * sleep - .13 * purr + .1 * x * sprint + .09 * lean);
    const size = (eyes ? 1.035 : 1) - .064 * sprint;
    c.scale(size * (coat.width || 1), size);
    const yaw = p.facing + .16 * turn + x * (.1 * sit + .06 * (1 - travel) + .26 * stand)
      + .13 * (x * p.gazeY - z * p.gazeX);
    head(c, p, coat, eyes, yaw);
    c.restore();
  }

  function feet(layer) {
    for (const leg of legs) if (leg.layer === layer && !leg.foreground) limb(c, p, coat, leg, x);
  }

  const near = x > 0 ? 2 : 3;
  const hands = [legs[5 - near], legs[near]];
  for (const leg of hands) leg.foreground = leg.layer && leg.present && leg.lift > .1;
  c.anchor?.('paw', contact[0], contact[1], 0);
  feet(0);
  if (back) face();
  torso(c, coat, hip, chest, sit, nest, x, z, 1.12 - 1.32 * flex);
  if (p.outfit && p.outfit !== 3) dressCat(c, p, hip, chest, z, coat.bulk || 0);
  feet(1);
  if (p.outfit === 3) dressCat(c, p, hip, chest, z, coat.bulk || 0);
  if (back || nest >= .6) tail(c, p, coat, hip, x, z, nest);
  if (!back) {
    if (coat.collar && !p.outfit && nest < .8 && z > .07) {
      c.save();
      c.globalAlpha = unit((.8 - nest) * 2) * unit((z - .07) * 6);
      const cx = mix(chest[0], nose[0], .37), cy = nose[1] + 8.42;
      oval(c, cx, cy, 6.88, 1.56, coat.collar, .64);
      const bell = cx + x * 4.9;
      oval(c, bell, cy + 2.14, 1.93, 1.93, coat.dark ? '#211b39' : '#ffc449', .56);
      if (!coat.dark) {
        oval(c, bell - .58, cy + 1.47, .57, .49, '#fff1a0');
        oval(c, bell, cy + 2.92, .42, .45, coat.ink);
      } else moon(c, bell, cy + 2.14, 1.46);
      c.restore();
    }
    face();
  }

  for (const leg of hands) if (leg.present) {
    if (leg.foreground) {
      c.save();
      protectFace(c, nose, 10.2 * (coat.width || 1), 7.86);
      limb(c, p, coat, leg, x);
      c.restore();
    }
    paw(c, p, coat, leg, x);
  }
  c.restore();
}
