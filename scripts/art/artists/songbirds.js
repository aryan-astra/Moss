import { border, tint } from './look.js';
import { pawStep } from './gait.js';
import { contactPoint } from './footing.js';
import { claspWing, featherWing, reachWing, wingContact, wingPose, wingStroke } from './pond.js';
import { garment } from './wardrobe.js';

const { PI, abs, atan2, cos, hypot, max, min, sin, sqrt } = Math;
const sides = [-1, 1];
const unit = n => max(0, min(1, n));
const mix = (a, b, t) => a + (b - a) * t;

// Ayush's natural plumage is gold in both styles. A custom coat is local to this drawing.
const ayush = {
  canary: true,
  ink: '#904711', crown: '#ffeb36', wing: '#ffd11c', tips: '#f4a917',
  belly: '#ffe13a', shine: '#fff791', blush: '#ffad27', iris: '#f79f22',
};
const lark = {
  ink: '#18243c', crown: '#73c9df', wing: '#438db9', tips: '#326798',
  belly: '#fff1d3', shine: '#c3eff3', blush: '#f59191', iris: '#8083ff',
};
const sky = { ...lark, crown: '#79dafe', wing: '#519fef', tips: '#466ac9', belly: '#fff6e4' };

function plumage(colors, color) {
  if (!color) return colors;
  const dye = swatch => tint(swatch, color, colors.crown);
  return {
    ...colors, crown: color, wing: dye(colors.wing), tips: dye(colors.tips),
    shine: dye(colors.shine), belly: colors.canary ? dye(colors.belly) : colors.belly,
  };
}

function paint(c, color, width = .94) {
  c.closePath();
  c.fillStyle = color;
  c.fill();
  border(c, width);
}

function oval(c, x, y, rx, ry, color, width = 0) {
  c.beginPath();
  c.ellipse(x, y, rx, ry, 0, 0, 2 * PI);
  paint(c, color, width);
}

// Follow the ellipse from one cheek to the other. Moving the seam around
// the rim lets the bib disappear in profile without a clipping mask.
function bib(c, colors, x, z, rx, ry, arc) {
  const half = arc * unit((z + .46) / 1.31);
  if (half < .01) return;
  const mid = Math.sign(x) * (arc - half);
  const start = PI / 2 - mid - half;
  c.beginPath();
  c.ellipse(0, 0, rx, ry, 0, start, start + 2 * half);
  c.quadraticCurveTo(rx * sin(mid) * .68, ry * (cos(arc) - .14), rx * cos(start), ry * sin(start));
  paint(c, colors.belly, 0);
}

// Ayush springs from both feet together. Lark keeps a light alternating
// tread until liftoff. Contact positions cancel the body's ground speed.
function feet(c, p, x, z, canary, scale, ground, hop, tuck, flight, wings, heave) {
  const distance = (p.strideDistance ?? 24 + 24 * p.sprint) / scale;
  const near = x < 0 ? 1 : -1;
  for (const s of [-near, near]) {
    const phase = canary || s > 0 ? p.stride : p.stride + PI;
    const step = pawStep(phase, distance, canary ? .41 : .51 - .22 * p.sprint);
    const lift = step.lift * ground;
    const hip = (3.87 - 1.36 * flight) * s * z;
    const kick = wings.carry * s * sin(p.time * (canary ? 18 : 14));
    const reach = step.forward * ground - 7.28 * flight + 1.62 * kick;
    const depth = (.62 * z * reach - .73 * x * s) * (1 - .72 * flight);
    const sole = -2.21 - lift * (canary ? 2.19 : 3.45) - hop - 7.11 * tuck -
      4.87 * flight + depth + heave + 1.4 * kick;
    const [tip, y] = contactPoint(p, 0, s, hip + x * (reach + 1), sole, max(tuck, step.lift), scale);
    const toe = tip - x;
    c.anchor?.('foot', tip, y + 2.14, (1 - tuck) * (1 - lift));
    const ankle = hip + .52 * (toe - hip) - 1.66 * x * lift;
    const leg = s * x > .46 ? '#e4861b' : '#ffb422';
    c.beginPath();
    c.moveTo(hip - .89, -10.82 - hop - wings.lift);
    c.quadraticCurveTo(ankle - 1.23, y - 2.49, toe - .95, y + .35);
    c.lineTo(toe + .95, y + .35);
    c.quadraticCurveTo(ankle + .78, y - 2.49, hip + .89, -10.82 - hop - wings.lift);
    paint(c, leg, .78);
    c.save();
    c.translate(toe, y);
    c.rotate(.11 * s * z + x * (.66 * tuck + .52 * flight + .54 * step.roll * ground) + .32 * kick);
    c.scale(1 - .27 * tuck, 1);
    c.beginPath();
    c.moveTo(-.86, -.4);
    c.quadraticCurveTo(-3.4 + x, 2.3, -1.15 + x, 1.6);
    c.quadraticCurveTo(x, 3.25, 1.15 + x, 1.6);
    c.quadraticCurveTo(3.4 + x, 2.3, .86, -.4);
    paint(c, leg, .78);
    c.restore();
  }
}

function down(c, colors, h) {
  const surface = c.createLinearGradient(-1.8, -h, 2.1, h);
  surface.addColorStop(0, colors.shine);
  surface.addColorStop(.42, colors.crown);
  surface.addColorStop(1, colors.wing);
  return surface;
}

function tail(c, colors, x, z, rise, fan) {
  // At profile the base sits flush with the flank. It follows the back
  // around the turn while the ends of the feathers keep their full reach.
  const base = -x * (4 + 6.62 * x * x);
  const root = 1.03 + 1.97 * abs(z);
  for (const s of [-1, 1, 0]) {
    const length = (colors.canary ? 13 : 16) + 4.15 * fan - abs(s) * 3;
    const across = s * (4 + 4.81 * fan);
    const dx = across * z - x * (length + 4) - base;
    const dy = rise - z * (7 + 3.51 * fan) - x * s * (2.5 + 1.75 * fan) - 2 * abs(s);
    c.save();
    c.translate(base, 1);
    c.rotate(atan2(dy, dx));
    const reach = hypot(dx, dy);
    c.beginPath();
    c.moveTo(0, -3.5);
    c.bezierCurveTo(reach, -3.3, reach + 3, -1.15, reach, 1.05);
    c.quadraticCurveTo(reach * .65, 3.7, 0, 3.5);
    c.bezierCurveTo(-root, 3.5, -root, -3.5, 0, -3.5);
    paint(c, s ? colors.wing : colors.tips);
    if (!s && !colors.canary) oval(c, reach * .72, 0, reach * .16, .66, colors.wing);
    c.restore();
  }
}

function pin(c, canary, yaw) {
  const angle = yaw + (canary ? .92 : -.92);
  const visible = unit(2 * sin(angle) + .65);
  if (!visible) return;
  c.save();
  c.translate(8.65 * cos(angle), -7.55 + .9 * sin(angle));
  c.scale(visible, visible);
  c.rotate(.3 * cos(angle));
  c.beginPath();
  c.moveTo(0, -1.65);
  for (let i = 0; i < 5; i++) {
    c.rotate(PI / 5);
    if (canary) {
      c.bezierCurveTo(-2.9, -3.8, 2.9, -3.8, .97, -1.34);
    } else {
      c.quadraticCurveTo(0, -4.9, .97, -1.34);
    }
    c.rotate(PI / 5);
  }
  paint(c, canary ? '#fff295' : '#ffcf4c', .7);
  if (canary) oval(c, 0, 0, 1.22, 1.22, '#ff9c12', .55);
  else oval(c, -.48, -.64, .71, .58, '#fff9dc');
  c.restore();
}

function eyes(c, colors, p, yaw, iris) {
  for (const s of sides) {
    const angle = yaw - s * .54;
    const visible = sin(angle);
    if (visible < .015) continue;
    c.save();
    c.translate(9.35 * cos(angle), 1.2 - visible * .62 + .86 * p.gazeY);
    c.scale(sqrt(visible), 1);
    oval(c, .57 * s, iris ? 3.45 : 2.72, 1.72, .77, colors.blush);
    if (iris) {
      oval(c, .86 * s, 3.32, .23, .36, colors.shine);
      oval(c, 1.54 * s, 3.28, .21, .32, colors.shine);
    }
    const size = p.look?.eyeSize ?? 1;
    c.scale(size, size);
    c.strokeStyle = '#231726';
    if (p.blink > .77 || p.sleep > .45 || p.purr > .15 || p.stretch > .55) {
      c.beginPath();
      c.moveTo(-2, .25);
      c.quadraticCurveTo(0, p.purr || p.stretch ? -2.6 : 2.3, 2, .25);
      c.lineWidth = .88;
      c.stroke();
    } else if (p.dizzy > .35 && p.dizzy < 1.85) {
      c.beginPath();
      c.moveTo(-1.35, -1.35);
      c.lineTo(1.35, 1.35);
      c.moveTo(1.35, -1.35);
      c.lineTo(-1.35, 1.35);
      c.lineWidth = 1;
      c.stroke();
    } else {
      c.translate(p.gazeX * .38, 0);
      c.scale(1, 1 - p.blink);
      if (iris) {
        c.beginPath();
        c.moveTo(s * 1.92, -1.55);
        c.quadraticCurveTo(s * 3.48, -1.72, s * 3.48, -2.94);
        c.lineWidth = .9;
        c.stroke();
        c.scale(2.88, 3.16);
        iris(c, p, colors.iris);
      } else {
        oval(c, 0, 0, 2.26, 2.57, '#171320');
        if (p.look?.eyeColor) {
          oval(c, 0, .08, 1.92, 2.19, p.look.eyeColor);
          oval(c, .16 * p.gazeX, -.14, 1.08, 1.39, '#171320');
        } else {
          oval(c, .14, 1.36, 1.34, .64, colors.canary ? '#734417' : '#495486');
        }
        oval(c, -.67, -.96, .78, .78, '#fff');
        oval(c, .86, .88, .38, .38, '#fff1c3');
      }
    }
    c.restore();
  }
}

function beak(c, x, z, open) {
  c.save();
  c.translate(x * 10.65, 3.05 + z * .85);
  c.scale(1.03 + .26 * abs(x), 1);
  c.beginPath();
  c.moveTo(-1.65, 0);
  c.quadraticCurveTo(x, 4.1 + 2.9 * open, 1.65, 0);
  paint(c, open > .25 ? '#b35217' : '#f57f15', .69);
  c.beginPath();
  c.moveTo(-1.96, .22);
  c.quadraticCurveTo(-x, -3.08, 1.96, .22);
  c.quadraticCurveTo(x, 1.9, -1.96, .22);
  paint(c, '#ffb321', .75);
  oval(c, -.46, -.59, .56, .24, '#ffe989');
  c.restore();
}

function head(c, colors, p, iris, yaw, flick, sing) {
  const canary = colors.canary;
  const x = cos(yaw), z = sin(yaw);
  c.anchor?.('head', 0, 0, 10.5);
  c.save();
  c.translate(-x * 1.95, -8.34 - .89 * abs(x));
  c.rotate(flick - (canary ? .18 : .38) * x);
  const size = p.look?.earSize ?? 1;
  c.scale(size, size);
  c.beginPath();
  c.moveTo(-2.08, 1.4);
  if (canary) {
    c.bezierCurveTo(-3.2, -1.72, -8.9, -3.95, -3.6, -3.1);
    c.bezierCurveTo(-7.6, -6.9, .6, -5.6, 3.72, .5);
  } else {
    c.bezierCurveTo(-3.91, -1.23, -6.82, -7.42, -2.76, -4.66);
    c.quadraticCurveTo(-3.73, -8.57, -.12, -5.45);
    c.quadraticCurveTo(.47, -7.36, 2.88, .6);
  }
  paint(c, p.look?.earColor || (canary ? colors.crown : colors.wing));
  c.restore();
  const front = unit((z + .23) / .36);
  if (front < 1) beak(c, x, z, sing);
  oval(c, 0, 0, 11.15, 10.04, down(c, colors, 10.04), .96);
  bib(c, colors, x, z, 10.62, 9.5, 1.16);
  c.save();
  c.rotate(-.48);
  oval(c, -.4, -8.1, 1.65, .66, colors.shine);
  oval(c, -2.83, -7.61, .47, .42, colors.shine);
  c.restore();
  eyes(c, colors, p, yaw, iris);
  if (front) {
    c.save();
    c.globalAlpha *= front;
    beak(c, x, z, sing);
    c.restore();
  }
  if (iris) pin(c, canary, yaw);
}

export function drawSongbird(c, p, iris, pet) {
  const canary = pet === 'ayush';
  const colors = plumage(canary ? ayush : iris ? sky : lark, p.look?.coatColor);
  const { time, stride, travel, sleep, stretch, purr, curl, aimX = 0, aimY = 0 } = p;
  const motion = wingPose(p, pet);
  const { reach: tap, hit, high, lift, carry, music, left, right } = motion;
  const x = cos(p.facing), z = sin(p.facing);
  const rest = max(sleep, curl);
  const sit = p.sit * (1 - stretch) * (1 - rest);
  const turn = p.turn ?? 0, push = p.push ?? 0, jump = p.jump ?? 0;
  const lead = p.side || 1;
  const wind = tap - hit;
  const lean = hit * aimX / 23 - .45 * wind * p.side * z;

  const stroke = wingStroke(p, pet, rest, tap);
  const flight = stroke?.flight ?? 0;
  const heave = flight * (stroke?.heave ?? 0);
  const fan = max(stroke?.fan ?? 0, .45 * carry);
  const ground = travel * (1 - max(flight, jump, rest, carry));
  const hop = ground * (canary ? pawStep(stride, 0, .41).lift : .5 - .5 * cos(2 * stride));
  const breath = .37 * sin(time * (canary ? 3.35 : 2.64));
  const rise = hop * (canary ? 4.35 : 2.25) + flight * 4.63 - 1.31 * heave + wind * 1.6;
  const chirp = max(0, sin(time * (canary ? 1.91 : 1.27) - 1.2)) ** 8 * (1 - max(rest, travel, tap, p.doze || 0));
  const song = max(chirp, p.action === 'speak' ? 1 : 0);
  const trill = canary ? .59 + .25 * sin(24 * time) + .16 * sin(12 * time) : .64 + .27 * sin(14 * time);
  const sing = max(song * (.52 + .48 * sin(24 * time)), purr, p.paw * mix(1, trill, high), stretch, p.yawn || p.speech || 0);
  const sway = ground * sin(stride);
  const wag = .88 * sin(time * 3.66) + .86 * sway + chirp * 2 - 2 * hit +
    1.24 * heave - 2.39 * turn - .97 * push - 1.55 * music + carry * motion.flutter;
  const headTurn = p.facing + .21 * (p.gazeY * x - p.gazeX * z) + .25 * turn +
    chirp * (canary ? .08 : .28) + (.29 * hit + .49 * high) * x;
  const scale = canary ? .94 : 1;
  const bx = z * sway + 3.21 * lean;
  const by = -14.25 - rise + 1.22 * sit + 4.3 * rest + breath + .95 * hit * (1 - high) - lift;
  const tilt = .075 * sway * z + x * (.24 * flight + .12 * push) + .14 * lean + .18 * z * turn;

  c.save();
  c.lineCap = c.lineJoin = 'round';
  c.strokeStyle = colors.ink;
  c.scale(scale, scale);
  feet(c, p, x, z, canary, scale, ground, canary ? hop * 4.35 : 0,
    max(rest, jump, flight, carry), flight, motion, heave);
  c.translate(bx, by);
  c.rotate(tilt);
  const back = unit(-z * 3);
  if (back < 1) tail(c, colors, x, z, wag, fan);

  // Contact is solved in body space after the bank and the bob. When
  // carrying, the supporting wing cradles the target from the other side.
  let leftTip, rightTip;
  function wings(layer) {
    for (const s of sides) {
      const hand = flight && !tap && z < 0 ? -s : s;
      const side = s * z;
      const reach = tap * (hand < 0 ? left : right);
      const front = unit((.61 - x * s) / .21);
      const open = max(stretch, jump);
      const active = reach > 0;
      const top = active || (open > .25 && front > .5);
      if (top !== (layer === 'reach')) continue;
      if (layer === 'far' && front === 1 || layer === 'near' && front === 0) continue;
      const span = 2.4 + 4.86 * hop + 1.34 * music;
      const sweep = 6.6 + 2.33 * hop;
      let shoulder = mix((7.6 + 1.35 * flight) * side, 9.67 * hand, open);
      let height = -2.4 - 1.55 * s * x + flight * 1.48 - (stroke?.shoulder ?? 0) + 1.61 * open;
      let dx = mix(side * span - x * sweep, hand * 13.4 - x * 3, open);
      let dy = mix(7.4 - 3.6 * hop - 1.7 * music, -11, open);
      let bend = -side * open * 1.8;
      let spread = max(reach, stroke?.spread ?? 0, open);
      if (motion.display)
        [dx, dy, bend, spread] = motion.flourish(s, shoulder, height, dx, dy, bend);
      if (stroke) [dx, dy, bend] = stroke.project(x, side, s * x, dx, dy, bend);

      if (active) {
        const target = motion.target(hand, bx * scale, by * scale, tilt, scale, scale);
        const joint = reachWing(p, target, shoulder, height, dx, dy, canary ? 20.1 : 21.2);
        ({ ax: shoulder, ay: height, dx, dy } = joint);
        bend = mix(bend, joint.bend, reach);
        const tip = [shoulder + dx, height + dy];
        if (hand < 0) leftTip = tip;
        else rightTip = tip;
        if (claspWing(c, p, colors, target, joint)) continue;
      } else if (high) {
        dx = mix(dx, hand * (3.2 + 1.24 * motion.flutter), high);
        dy = mix(dy, 5.8, high);
      }
      c.save();
      if (layer === 'near') c.globalAlpha = front;
      const contact = !tap && hand === lead && (top || layer === (front ? 'near' : 'far'));
      featherWing(c, p, colors, shoulder, height, dx, dy, bend, spread, flight, s * x, contact);
      c.restore();
    }
  }

  wings('far');
  const width = 9.56 + (canary ? 1.28 : 2.49) * abs(x) + .89 * flight;
  const height = 9.91 - 1.33 * flight + .57 * rest;
  oval(c, 0, 0, width, height, down(c, colors, height), .96);
  bib(c, colors, x, z, width - .64, height - .64, 2.03);
  if (p.outfit) garment(c, p, 0, 0, width, height, 0, z);
  if (back) {
    c.save();
    c.globalAlpha = back;
    tail(c, colors, x, z, wag, fan);
    c.restore();
  }
  wings('near');
  c.save();
  const dodge = hit * unit(-aimY / 17);
  c.translate((3.54 + 2.35 * flight + rest - .88 * hit) * x * (1 - .54 * dodge) +
    .55 * p.gazeX - .88 * lean - 5.34 * dodge * (right - left) * z,
    -11.12 + breath + .86 * sway + 5.1 * rest - stretch + 1.4 * purr + flight - .62 * heave - .56 * hit -
    .82 * sing + 1.69 * high + .56 * music + (p.nod || 0));
  c.rotate(p.tilt + .14 * sway + .4 * rest + chirp * (canary ? -.09 : -.22) - .13 * turn * z -
    .08 * x * sing - high * (.15 * (right - left) + .084 * motion.flutter) + .09 * music - .17 * x * flight);
  if (iris) c.scale(1.05, 1.05);
  head(c, colors, p, iris, headTurn, .18 * sway - .33 * x * flight - .29 * purr - .31 * lean +
    .34 * turn + .25 * music + .19 * carry * motion.flutter, sing);
  c.restore();
  wings('reach');
  if (tap) wingContact(c, motion, leftTip, rightTip);
  c.restore();
}
