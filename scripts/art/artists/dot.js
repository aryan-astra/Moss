import { gripWeights } from './bears.js';
import { hasPawTarget } from './gait.js';
import { tint } from './look.js';
import { localHand, rise } from './reach.js';
import { curve, fill, gesture, glaze, oval } from './spring.js';
import { wallHold } from './visitors.js';
import { garment, mitten } from './wardrobe.js';

const { atan2, cos, hypot, max, min, sin, sqrt } = Math;
const sides = [-1, 1];
const clamp = t => max(0, min(1, t));
const mix = (a, b, t) => a + (b - a) * t;
const black = '#180e1b', red = '#ef1232', coral = '#ff8b69';

// Light stays on the upper left while the face rolls underneath it.
function lacquer(c, p, coat) {
  const shell = c.createLinearGradient(-9, -15, 9, 15);
  shell.addColorStop(0, coat('#ff7562'));
  shell.addColorStop(.22, coat('#ff3239'));
  shell.addColorStop(.52, coat(red));
  shell.addColorStop(.84, coat('#cc0023'));
  shell.addColorStop(1, coat('#8f0728'));
  oval(c, 0, 0, 17.5, 17.5, shell, .95);
  const sheen = c.createLinearGradient(-7, -16, 0, 3);
  sheen.addColorStop(0, '#ffebca53');
  sheen.addColorStop(1, '#ffebca00');
  oval(c, -2.36, -5.61, 14.41, 10.34, sheen, 0, -.47);
  // A thin, warm reflection curls around the shaded side.
  c.beginPath();
  c.moveTo(-14.74, 7.34);
  c.bezierCurveTo(-4.86, 20.21, 14.04, 14.04, 16.46, -2.84);
  c.bezierCurveTo(18.92, 15.04, -5.22, 25.33, -14.74, 7.34);
  fill(c, coat('#fe4b36'), 0);
  curve(c, 13.41, 8.77, 12.07, 11.22, 9.03, 13.16, .69, coat('#ff9460'));
  const gleam = p.look?.earColor || coat(coral);
  const size = (p.look?.earSize || 1) * (1 + .16 * (p.beat || 0));
  c.save();
  c.translate(-11.32, -9.6);
  c.rotate(-.82);
  c.scale(size, size);
  oval(c, 0, 0, 4.12, 1.53, gleam);
  oval(c, .31, -.32, 2.62, .7, '#fff6cf');
  oval(c, -5.46, .58, .78, .66, '#fff6cf');
  c.restore();
  curve(c, -.97, -15.87, 4.42, -16.32, 8.31, -13.22, .7, gleam);
}

// Each white is a swept wedge. Its inner end holds the pupil even when
// looking to the side. Clip the iris to the lids through a blink.
function eye(c, p, eyes, s, yaw, rest) {
  const a = yaw - s * .42, depth = sin(a);
  if (depth <= 0) return;
  const size = p.look?.eyeSize || 1;
  const closed = max(p.blink, rest, p.purr);
  const happy = p.purr > .35 || p.action === 'dance';
  c.save();
  c.translate(13.58 * cos(a), -8.46 + 1.12 * closed);
  c.scale(size * clamp(depth * 1.24), size);
  if (p.dizzy > .35 && p.dizzy < 1.85) {
    for (const d of sides) curve(c, -2.1, 1.83 * d, 0, 0, 2.1, -1.83 * d, 1.29, black);
  } else if (closed >= .87) {
    curve(c, -3.16, 0, 0, happy ? -3.72 : 2.65, 3.16, 0, 1.21, black);
  } else {
    c.scale(s, (1 - closed) * (1 + .13 * (p.beat || 0)));
    c.beginPath();
    c.moveTo(-3.59, 1.03);
    c.quadraticCurveTo(-4.44, -.88, -3.39, -3.34);
    c.bezierCurveTo(-.41, -3.23, 2.98, -.14, 4.66, 2.43);
    c.quadraticCurveTo(.35, 1.23, -3.59, 1.03);
    c.closePath();
    c.fillStyle = glaze(c, -3.34, 1.93, '#c9b9d6', '#fffcf1', '#fff');
    c.fill();
    c.strokeStyle = black;
    c.lineWidth = 1.04;
    c.stroke();
    c.clip();
    c.translate(-1.75 + 1.24 * p.gazeX * s, -.61 + .62 * p.gazeY);
    c.scale(s, 1);
    if (eyes) {
      c.scale(2.14, 2.53);
      eyes(c, p, '#772b43');
    } else {
      oval(c, 0, 0, 1.73, 2.64, black);
      if (p.look?.eyeColor) {
        oval(c, 0, 0, 1.39, 2.27, p.look.eyeColor);
        oval(c, .18 * p.gazeX, 0, .82, 1.77, black);
      }
      oval(c, -.43, -.91, .46, .45, '#fff');
    }
  }
  c.restore();
}

function grin(c, p, turn, front, rest, speech) {
  const show = clamp(1 + 2.35 * front);
  if (show <= .02) return;
  const yawn = p.yawn || 0;
  const open = max(yawn, speech);
  const wide = 1 - max(.51 * rest, .59 * yawn) + .08 * p.purr;
  const corner = -2.85 + 5.51 * rest + 4.25 * yawn;
  const top = 7.92 - 2.7 * rest - 6.5 * open, bottom = 10.49 - 4.76 * rest + 2.26 * open;
  c.save();
  c.globalAlpha *= clamp(2 * show);
  c.translate(11.41 * turn, 0);
  c.scale((.39 + .61 * max(0, front) ** 2) * show * wide, 1);
  // The two curves meet at the dimples. Leave the right corner higher.
  c.beginPath();
  c.moveTo(-12.7, corner);
  c.bezierCurveTo(-7.33, top, -2.81, top, .59, top);
  c.bezierCurveTo(5.21, top, 9.63, top - 2.05, 12.62, corner - .87);
  c.bezierCurveTo(10.14, bottom - .41, 5.73, bottom, .83, bottom);
  c.bezierCurveTo(-4.46, bottom, -8.82, bottom - 2.68, -12.7, corner);
  c.closePath();
  c.fillStyle = c.strokeStyle = black;
  c.fill();
  c.lineWidth = 1.03;
  c.stroke();
  if (open > .04) {
    c.save();
    c.clip();
    oval(c, .82, bottom + .18, 6.85, 5.42 * open, '#ee5369');
    oval(c, -.79, bottom + .18 - 3.21 * open, 2.05, .78 * open, '#ff9e98');
    c.restore();
  }
  for (const s of sides) {
    const y = corner - (s > 0 ? .87 : 0);
    curve(c, 10.36 * s, y - .91, 12.95 * s, y - 1.26, 13.94 * s, y + 1.73, 1.13, black);
  }
  c.restore();
}

// A press pulls a bead of lacquer out of the shell. Keep the neck of the
// bead behind the sphere so a cross-body catch never cuts across the face.
function contact(c, p, g, s, x, y, rx, ry, coat) {
  const climb = p.climb || 0, beat = p.beat || 0;
  const [join, load] = gripWeights(p, s);
  const active = !p.side || p.side === s;
  const reach = active ? max(p.paw, p.drag) * join : 0;
  const hit = active ? g.hit * join : 0;
  const wave = p.action === 'wave', dance = p.action === 'dance';
  const swing = wave ? p.sweep || 0 : dance ? s * sin(p.stride) : 0;
  const homeX = x + .71 * rx * s, homeY = y + .59 * ry;
  const [u, v] = localHand(p, s, x, y, 21.7 + 3.37 * swing, 6 + 15 * cos(p.facing) ** 2,
    wave || dance ? -9.23 + 3.72 * swing : -6.62);
  let tx = homeX * (1 - reach) + u * (reach - hit);
  let ty = homeY * (1 - reach) + v * (reach - hit);
  if (hit && hasPawTarget(p)) {
    const gap = p.side ? 0 : gripWeights(p, -s)[1] * 2.09;
    const r = min(g.aim, 25);
    tx += hit * (g.dx * r - gap * s * g.dy);
    ty += hit * min(.4, -18 + g.dy * r + gap * s * g.dx);
  } else if (!wave && !dance) {
    const groom = p.action === 'groom';
    const [a, b] = localHand(p, s, x, y, groom ? 12 : 22, 8 + 14 * cos(p.facing) ** 2,
      groom ? -4 : 5.61);
    tx += hit * a;
    ty += hit * b;
  }
  let planted = false;
  if (climb) {
    const hold = wallHold({ p, wall: p.wallSide || 1, beat }, s, false);
    tx = mix(tx, hold.x, climb);
    ty = mix(ty, hold.y, climb);
    planted = hold.planted;
  }
  const angle = atan2(x - tx, ty - y);
  const length = hypot(tx - x, ty - y);
  const size = p.mittens ? 1 : max(climb, reach);
  if (size && length > min(rx, ry) - 2) {
    c.save();
    c.translate(x, y);
    c.rotate(angle);
    c.beginPath();
    c.moveTo(-8, 7);
    c.quadraticCurveTo(-2.38, length - 3.36, -2.27, length);
    c.lineTo(2.27, length);
    c.quadraticCurveTo(2.38, length - 3.36, 8, 7);
    c.closePath();
    fill(c, glaze(c, 9, length, coat('#c60031'), coat(red), coat('#fa3242')), .75);
    c.restore();
  }
  return { tx, ty, angle, size, planted, weight: active ? load : 0 };
}

export function drawDot(c, p, eyes, pet) {
  // Transfer the lean from the tapping side as the second bead arrives.
  const g = gesture(p.supportPaw && !p.side ? { ...p, side: p.supportPaw } : p);
  const high = rise(p);
  const { time, stride, travel, sprint, purr, stretch, curl } = p;
  const climb = p.climb || 0, beat = p.beat || 0, jump = p.jump || 0;
  const rest = max(p.doze || 0, clamp(p.sleep * 1.42));
  const speech = p.action === 'speak' ? .54 + .46 * sin(14 * time) : p.speech || 0;
  const breath = sin(time * (2.61 - 1.17 * rest));
  const step = travel * (1 - climb), swish = step * sin(stride);
  const bounce = step * (.5 - .5 * cos(2 * stride));
  const squish = step * max(0, cos(2 * stride)) ** 3;
  const height = 1 + .019 * breath - .22 * max(.45 * rest, p.sleep) - .1 * purr - .08 * curl - .06 * beat
    + .11 * stretch + .074 * jump + .11 * high + .048 * bounce - .091 * squish
    - .046 * g.wind - .048 * g.hit + .026 * speech;
  const rx = 18.42 / sqrt(height), ry = 17.12 * height;
  const hop = (1.69 + 3.81 * sprint) * bounce + (p.action === 'dance' ? 2.53 * bounce : 0);
  const x = swish * 1.36 + 2.78 * g.lean + .72 * (p.turn || 0) - 2.68 * climb * (p.wallSide || 1);
  const y = -ry - hop - 1.17 * climb;
  const yaw = p.facing + .15 * cos(p.facing) - .086 * p.gazeX;
  const turn = cos(yaw), front = sin(yaw);
  const roll = p.tilt + (.18 + .16 * sprint) * swish + .12 * beat + .08 * g.lean - .19 * rest;
  const coat = color => tint(color, p.look?.coatColor, red);
  c.save();
  c.strokeStyle = '#530f25';
  c.lineCap = c.lineJoin = 'round';
  c.anchor?.('foot', x, y + ry, clamp(1 - .43 * hop - jump - (p.lift || 0)));
  c.anchor?.('head', x, y, .5 * (rx + 1.11 * ry), turn);
  const tips = sides.map(s => contact(c, p, g, s, x, y, rx, ry, coat));
  c.save();
  c.translate(x, y);
  c.scale(rx / 17.5, ry / 17.5);
  lacquer(c, p, coat);
  c.save();
  c.beginPath();
  c.arc(0, 0, 17.45, 0, 2 * Math.PI);
  c.clip();
  c.rotate(roll);
  c.translate(0, .83 * p.gazeY + .35 * (p.nod || 0) - .65 * speech);
  if (p.outfit) c.scale(.95, .84);
  for (const s of sides) eye(c, p, eyes, s, yaw, rest);
  grin(c, p, turn, front, rest, speech);
  c.restore();
  if (p.outfit) garment(c, p, 0, 12.38, 13.24, 5.47, .18 * roll, front);
  c.restore();

  for (const { tx, ty, size, angle } of tips) {
    if (!size) continue;
    if (p.mittens) mitten(c, p, tx, ty, 3.4, angle);
    else {
      const r = 3.13 * size;
      c.save();
      c.translate(tx, ty);
      const paint = glaze(c, -r, r, coat('#ff7254'), coat(red), coat('#950526'));
      oval(c, 0, 0, r, r, paint, .68 * size);
      oval(c, -.31 * r, -.4 * r, .38 * r, .22 * r, '#fff1c8', 0, -.56);
      c.restore();
    }
  }
  const held = tips[0].planted ? tips[0] : tips[1].planted ? tips[1] : null;
  const [a, b] = tips[0].weight >= tips[1].weight ? tips : [tips[1], tips[0]];
  const distance = hypot(b.tx - a.tx, b.ty - a.ty);
  const share = min(b.weight / (a.weight + b.weight), 2.4 * a.size / max(.01, distance));
  c.anchor?.('paw', held ? held.tx : mix(a.tx, b.tx, share), held ? held.ty : mix(a.ty, b.ty, share), 0);
  c.restore();
}
