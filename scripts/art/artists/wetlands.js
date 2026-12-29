import { pawStep } from './gait.js';
import { contactPoint } from './footing.js';
import { tint } from './look.js';
import { buttonEye, curve, fill, gesture, glaze, hand, hop, ink, oval } from './spring.js';
import { clearFace, limitReach, localHand, rise, supportWeight } from './reach.js';
import { garment, mitten } from './wardrobe.js';

const { abs, atan2, cos, hypot, max, min, PI, sin, sqrt } = Math;
const sides = [-1, 1];
const clamp = n => min(1, max(0, n));
const frog = { base: '#72c779', shade: '#37947c', spots: '#d9ef78', light: '#bcf787', foot: '#f3b552', sole: '#ef833e' };
const newt = { base: '#ffbac6', shade: '#e57a9d', spots: '#ed507b', light: '#fff0df', foot: '#ffb6ba' };

function skin(original, color) {
  if (!color) return original;
  const paint = value => tint(value, color, original.base);
  return {
    base: paint(original.base), light: paint(original.light), shade: paint(original.shade),
    spots: original.spots, sole: original.sole,
    foot: original === frog ? original.foot : paint(original.foot),
  };
}

// The forearms pass behind the head, while the rounded fingertips can
// overlap the cheek on the way to a high target.
function limb(c, x, y, tx, ty, bend, color, width) {
  const len = hypot(tx - x, ty - y);
  const elbow = bend * clamp(len / 7);
  c.save();
  c.translate(x, y);
  c.rotate(atan2(x - tx, ty - y));
  c.beginPath();
  c.moveTo(-width, 0);
  c.bezierCurveTo(elbow - width, len * .51, elbow - .86 * width, len * .61, -.64 * width, len);
  c.quadraticCurveTo(0, len + width, .64 * width, len);
  c.bezierCurveTo(elbow + .86 * width, len * .61, elbow + width, len * .51, width, 0);
  c.quadraticCurveTo(0, -width, -width, 0);
  fill(c, color, .77);
  c.restore();
}

function foot(c, coat, x, y, angle, size) {
  c.save();
  c.translate(x, y);
  c.rotate(angle);
  c.scale(size, size);
  // Scalloped toe pads share a web and one continuous ink contour.
  c.beginPath();
  c.moveTo(-2.34, -.24);
  c.bezierCurveTo(-2.1, -3.08, 2.1, -3.08, 2.34, -.24);
  c.bezierCurveTo(5, 1.34, 2.77, 3.52, 1.14, 1.73);
  c.bezierCurveTo(1.2, 3.59, -1.2, 3.59, -1.14, 1.73);
  c.bezierCurveTo(-2.77, 3.52, -5, 1.34, -2.34, -.24);
  fill(c, glaze(c, -2, 2, coat.light, coat.foot, coat.sole || coat.shade), .77);
  curve(c, -1.4, -.36, -.78, -1.25, .22, -.97, .56, '#fff6da');
  c.restore();
}

function eye(c, p, iris, coat, happy) {
  c.save();
  const size = p.look?.eyeSize || 1;
  if (size !== 1) c.scale(size, size);
  const closed = clamp(max(p.sleep * 1.5, happy * 1.55, p.blink));
  if (p.dizzy > .32 && p.dizzy < 2) {
    for (const s of sides) curve(c, -1.6, s * 1.6, 0, 0, 1.6, -s * 1.6, 1.1);
  } else if (closed > .86) {
    curve(c, -2, 0, 0, happy > .4 ? -2.8 : 2.1, 2, 0, 1.05);
  } else {
    c.scale(1, 1 - closed);
    if (coat === frog) oval(c, 0, 0, 3.55, 3.78, '#fffbd9', .64);
    c.translate(.73 * p.gazeX, .86 * p.gazeY);
    if (iris) {
      c.scale(2.36, 2.66);
      iris(c, p, coat === frog ? '#f0bb30' : '#679ada');
    } else {
      const w = coat === frog ? 2.42 : 1.68;
      buttonEye(c, p, w, w + .21);
      oval(c, -.51, -.74, .66, .66, '#fff');
      oval(c, .53, .8, .29, .29, '#ffe4ad');
    }
  }
  c.restore();
}

function smile(c, p, coat, turn, depth, gape) {
  if (depth < -.12) return;
  c.save();
  c.translate(turn * 9.65, coat === frog ? 2.03 : 3.24);
  c.scale(clamp((depth + .12) * 2.3) * (1 - .47 * abs(turn)), 1);
  const wide = coat === frog ? 4.61 : 3.71;
  const bottom = 1.62 + 3.27 * gape;
  c.beginPath();
  c.moveTo(-wide, 0);
  c.quadraticCurveTo(.26 * p.gazeX, 1.62, wide, 0);
  c.quadraticCurveTo(0, bottom + 1.55 * gape, -wide, 0);
  fill(c, ink, .79);
  if (gape > .32) oval(c, 0, bottom * .54 - .05, 1.58 * gape, .68 * gape, '#ff8993');
  if (coat === frog) {
    for (const s of sides) oval(c, 1.12 * s, -1.72, .36, .53, '#357563', 0, -.4 * s);
  }
  c.restore();
}

function frogHead(c, p, iris, turn, depth, load, air, gape, coat) {
  const happy = max(p.purr, p.stretch);
  c.scale(1 + .1 * load, 1 + .1 * air - .12 * load - .16 * p.sleep);
  c.anchor?.('head', 0, -1.1, 12.54);
  const green = glaze(c, -10, 9, coat.light, coat.base, coat.shade);
  const ridge = p.look?.earColor ? skin(frog, p.look.earColor) : coat;
  const browPaint = ridge === coat ? green : glaze(c, -10, 9, ridge.light, ridge.base, ridge.shade);
  // Raise the ridges from the skull. A broad base leaves room for the
  // independently sized eyes even when the ridge control is at minimum.
  const size = p.look?.earSize || 1;
  const width = 1 + .32 * (size - 1);
  // Two eye turrets sink into the brow when asleep. Both remain part of
  // the silhouette as the pupils disappear around the far side.
  const brow = s => s * (2.93 + 4.67 * abs(depth)) + turn * 5.28;
  const bulb = s => 1 - clamp((s * turn - .75) * 4.2) * clamp(1.72 - 2.65 * abs(depth));
  const height = -6.7 + 2.81 * p.sleep - 6 * (size - 1);
  for (const s of sides) {
    const r = bulb(s);
    if (r > 0) oval(c, brow(s), height * r, 5.26 * r * width, 5.66 * r * width, browPaint, .91);
  }
  c.beginPath();
  c.moveTo(-13.86, .16);
  c.bezierCurveTo(-13.24, -10.91, 13.24, -10.91, 13.86, .16);
  c.bezierCurveTo(14.84, 11.21, -14.84, 11.21, -13.86, .16);
  fill(c, green);
  for (const s of turn < 0 ? sides : [1, -1]) {
    c.save();
    const r = bulb(s);
    c.translate(brow(s), height * r);
    c.scale(r, r);
    c.save();
    if (width !== 1) c.scale(width, width);
    oval(c, 0, .13, 4.69, 5.24, browPaint);
    curve(c, -3.34, -2.67, -2.62, -4.02, -.95, -4.31, .72, tint('#efffac', p.look?.earColor, frog.base));
    c.restore();
    const show = clamp((depth - s * turn * .56 + .23) * 1.72);
    if (show) {
      c.translate(turn * 1.35, .24);
      c.scale(sqrt(show), 1);
      eye(c, p, iris, frog, happy);
      oval(c, 0, 5.17 - p.sleep, 2.27, 1.08, iris ? '#ff8b93' : '#f6ad76');
    }
    c.restore();
    oval(c, s * 11.45, 2.14, 1.18, .82, frog.spots, 0, -.62 * s);
    oval(c, s * 9.61, 3.89, .57, .52, frog.spots);
  }
  const throat = .33 * sin(3.72 * p.time) + 1.54 * gape + 1.55 * (p.beat || 0);
  const front = clamp(1 + 2 * depth);
  if (front) oval(c, turn * 2.89, 5.24 + throat * .58, 8.66 * front, 2.72 + throat * .56,
    glaze(c, 3, 10, '#ffffca', '#fbed93', '#d6c267'));
  smile(c, p, frog, turn, depth, gape);
  if (iris) {
    // A little water lily floats between the eye ridges.
    c.save();
    const growth = clamp(4 * (max(size, p.look?.eyeSize || 1) - 1));
    c.translate((-2.16 + 7.44 * growth) * turn, -9.14 + p.sleep - growth * (1.12 + 2.12 * abs(turn)));
    if (growth) c.scale(1 - .28 * growth, 1 - .2 * growth);
    c.rotate(.24 * sin(p.time * 2.54) - .19 * air);
    oval(c, -.52, .32, 3.73, 1.19, '#338462', .6, -.23);
    for (let s = -1; s <= 1; s++) oval(c, 1.44 * s, -1.53 + .66 * abs(s), 1.22, 1.92, '#ffa8c2', .51, .79 * s);
    oval(c, 0, -.12, 1.15, .83, '#ffda65', .42);
    c.restore();
  }
}

// Three independently flexing gill branches on each side. The serrated
// edges and red veins bend in the same local frame as their attachment.
function frills(c, p, turn, depth, wave) {
  const size = p.look?.earSize || 1;
  const color = value => tint(value, p.look?.earColor, '#ff7798');
  const light = color('#ffb2a8'), base = color('#ff7798'), dark = color(newt.spots);
  const vein = color('#bf396c'), shine = color('#ffe2cc');
  for (const s of sides) {
    c.save();
    c.translate(s * (8.83 + .64 * abs(depth)) - turn * 2.61, -.6);
    if (size !== 1) c.scale(size, size);
    c.scale(s * (1 - .39 * max(0, s * turn)), 1);
    for (let i = 0; i < 3; i++) {
      c.save();
      const flutter = .12 * sin(p.time * 4.1 + i + s) + .11 * wave
        + .15 * p.travel * sin(p.stride - .33 * i - .4) - .23 * (p.beat || 0);
      c.rotate(-1.05 + .69 * i + flutter
        + .51 * p.sleep - .23 * p.stretch + .18 * s * (p.turn || 0));
      c.scale((1.17 - .15 * i) * (1 - .24 * p.curl), 1);
      c.beginPath();
      c.moveTo(0, -1.28);
      c.quadraticCurveTo(2.27, -4.16, 3.88, -2.25);
      c.quadraticCurveTo(5.86, -4.15, 6.37, -2.31);
      c.bezierCurveTo(10.82, -4.53, 11.08, .82, 6.62, 1.2);
      c.quadraticCurveTo(5.38, 3.07, 4.1, 1.93);
      c.quadraticCurveTo(1.96, 3.72, 0, 1.42);
      fill(c, glaze(c, -3, 3, light, base, dark), .78);
      curve(c, .37, .41, 4.05, .5, 7.52, -1.14, .69, vein);
      oval(c, 8.04, -1.72, .78, .43, shine, 0, -.36);
      c.restore();
    }
    c.restore();
  }
}

function axolotlHead(c, p, iris, turn, depth, wave, gape, coat) {
  frills(c, p, turn, depth, wave);
  c.scale(1 + .06 * p.sleep, 1 - .14 * p.sleep + .02 * wave);
  c.anchor?.('head', 0, 0, 11.95);
  c.beginPath();
  c.moveTo(0, -9.71);
  c.bezierCurveTo(8.92, -9.71, 12.79, -4.91, 12.79, 1.37);
  c.bezierCurveTo(12.79, 11.66, -12.79, 11.66, -12.79, 1.37);
  c.bezierCurveTo(-12.79, -4.91, -8.92, -9.71, 0, -9.71);
  fill(c, glaze(c, -9, 10, coat.light, coat.base, coat.shade));
  oval(c, -4.91, -6.19, 2.26, .89, '#fff9e9', 0, -.39);
  oval(c, -1.84, -7.22, .71, .57, '#fff9e9');
  for (const s of sides) {
    const a = atan2(depth, turn) - .58 * s;
    const show = clamp(sin(a) * 1.72);
    if (!show) continue;
    c.save();
    c.translate(10.8 * cos(a) - .61 * turn, .29 + p.gazeY);
    c.scale(sqrt(show), 1);
    eye(c, p, iris, newt, max(p.purr, p.stretch));
    const blush = max(0, (p.look?.eyeSize || 1) - 1) * 3;
    oval(c, (1.17 + blush) * s, 2.97 + blush, 2.15, 1.07, '#f88396');
    for (const d of sides) oval(c, (1.1 + blush) * s + .65 * d, 2.8 + blush, .3, .32, '#fff4ce');
    c.restore();
  }
  smile(c, p, newt, turn, depth, gape);
  if (iris && depth > -.58) {
    c.save();
    c.scale(clamp((depth + .58) * 2), 1);
    for (let i = -1; i <= 1; i++) {
      oval(c, 2.25 * i + 3 * turn, -3.44 - .88 * abs(i), .61, .89, '#ffecb3', .32, .31 * i);
    }
    c.restore();
  }
}

function fin(c, p, x, y, turn, depth, wave, coat) {
  // The broad base follows the hip, while the end of the fin trails it.
  const wag = sin(p.time * 2.47) * (1 - max(p.sleep, p.doze || 0)) + 1.26 * p.travel * sin(p.stride - 1.32);
  const back = -turn * 17 + depth * (7 * wag - 4 * (p.turn || 0)) + max(0, -depth) * 8.54;
  const up = -3.48 - 3.2 * wag - 5 * depth + 3 * p.sleep - 1.23 * (p.beat || 0);
  c.save();
  c.translate(x, y);
  c.rotate(atan2(up, back));
  const len = min(19, hypot(back, up)) * (1 - p.curl * .55);
  const bend = 4.11 * turn * cos(p.time * 2.47 - .5) + 4.4 * wave;
  c.beginPath();
  c.moveTo(0, -4);
  c.bezierCurveTo(len * .41, bend - 8.9, len * .8, 2.36, len, 0);
  c.bezierCurveTo(len * .76, 7.63, len * .39, bend + 4.63, 0, 4.14);
  c.quadraticCurveTo(-2, 0, 0, -4);
  fill(c, glaze(c, -6, 5, tint('#ff7696', p.look?.coatColor, newt.base), coat.base, coat.shade), .86);
  curve(c, 0, .49, len * .53, bend, len * .82, 1.46, 1.18, '#fff2c9');
  c.restore();
}

export function drawWetland(c, p, iris, pet) {
  const jumping = pet === 'frog';
  const coat = skin(jumping ? frog : newt, p.look?.coatColor);
  const g = gesture(p);
  const { travel, stride, sprint, sleep, stretch, sit, curl, time, purr } = p;
  const stance = .43 - .16 * sprint;
  const { load, air, rise: launch, lift } = hop(p, stance);
  const high = rise(p), wall = p.climb || 0;
  const landing = jumping ? max(0, -launch) : 0;
  const local = !wall && g.aim <= 1;
  // Turn toward a live catch without choosing opposite half-turns as the
  // pointer crosses the back. Studio gestures keep the selected heading.
  const heading = p.facing + (local ? 0 : .7 * (g.hit + g.wind) * cos(p.facing + .63 * g.dx));
  const yaw = heading + .2 * cos(heading);
  const turn = cos(yaw), depth = sin(yaw);
  const wave = jumping ? 0 : travel * sin(stride - .34);
  const jump = p.jump || 0;
  const leap = jumping ? (4.7 + 2.47 * sprint) * air : 0;
  const bounce = leap + lift * 1.55 + curl * 3.7;
  const hip = -turn * (jumping ? 4.2 + 2.8 * air : 6.33) - depth * wave * 2.16;
  const chest = turn * (jumping ? 2.2 : 3.81) + 1.47 * g.lean + 2.05 * g.hit * g.dx
    + 1.51 * depth * wave + (jumping ? 1.54 * turn * air : 0);
  const breath = sin(time * 3.54) * .51;
  const body = -9.11 + 1.46 * sleep + .8 * sit + (jumping ? load : -.48 * wave) - bounce - 5.82 * high;
  const x = chest + turn * (2.25 + stretch) + .81 * p.gazeX + g.lean - 3.9 * high * g.dx;
  const y = body - (jumping ? 10.16 : 8.57) + 4.83 * sleep + 1.16 * purr
    + 1.52 * g.hit - 1.42 * g.wind + breath + 2.21 * curl + 1.47 * stretch + 1.12 * high
    + (jumping ? 1.63 * load - 1.56 * launch : -.39 * wave) + (p.nod || 0);
  const gape = p.action === 'speak' || p.action === 'yawn'
    ? p.yawn ?? (.61 + .37 * sin(time * 14)) : max(.66 * g.hit, purr, .52 * stretch, p.speech || 0);
  const distance = p.strideDistance || 24 * (1 + sprint);
  const planted = clamp(1 - jump - lift - curl - leap * .4);
  const pads = [];
  const dance = p.action === 'dance', greeting = p.action === 'wave';
  let contactX = 0, contactY = 0, weight = 0;
  c.save();
  c.lineCap = c.lineJoin = 'round';
  c.strokeStyle = ink;
  if (!jumping && depth >= -.45) fin(c, p, hip, body, turn, depth, wave, coat);
  for (const s of sides) {
    const kick = pawStep(stride + (jumping ? 0 : s * PI / 2), distance, jumping ? stance : .54);
    const push = jumping ? max(0, launch) : 0;
    const forward = kick.forward * travel - 4 * jump - 3.38 * push;
    const thigh = hip + s * (jumping ? 8.05 : 5.89) * (.6 + .4 * abs(depth));
    const [heel, floor] = contactPoint(p, 0, s, thigh + 2.51 * s + turn * (forward - 2),
      -2.44 - bounce - 2.44 * curl - 2.33 * kick.lift * travel - 2 * jump
        + .62 * depth * forward + 4.05 * push,
      jumping ? max(kick.lift, air) : kick.lift, 1, false);
    limb(c, thigh, body + .8, heel, floor, -s * (3 - 2.42 * push), coat.shade, jumping ? 2.86 : 1.89);
    if (jumping) {
      oval(c, thigh, body + 1.8, 4.94 - push, 5.98 - load + push, coat.base, .85, s * .45 + turn * push);
      oval(c, thigh + 2 * s, body, 1.53, .87, coat.spots, 0, -.6 * s);
    }
    foot(c, coat, heel, floor, -s * .6 + turn * .42 * air, jumping ? 1.05 : .82);
    c.anchor?.('foot', heel, floor + 2.53, planted * clamp(1 - 3.5 * kick.lift * travel));
  }
  const back = clamp(-2.5 * depth);
  oval(c, .45 * hip, body, 9.51 + 2.8 * abs(turn), 7.45,
    glaze(c, body - 7, body + 7, coat.light, coat.base, coat.shade), .95);
  if (back < 1) oval(c, chest + turn * 2.01, body + .72, 7.37 * (1 - back), 6.38,
    jumping ? '#fff1b5' : '#ffe5d4');
  if (p.outfit) garment(c, p, .45 * hip, body + .67, 9.65 + 2.65 * abs(turn), 7.13, .09 * wave, depth);
  for (const s of g.order) {
    // Forearms reach ahead before touchdown. The hind legs fold later.
    const step = pawStep(stride + (jumping ? .42 : -s * PI / 2), distance, jumping ? stance : .54);
    const forward = step.forward * travel + 3.56 * stretch + 3.78 * landing;
    const support = supportWeight(p, s);
    const partner = p.side ? 0 : supportWeight(p, -s);
    const tuck = high * (p.side && p.side !== s ? 1 : 1 - support);
    const root = chest + (4.22 + 1.68 * high) * s * (local ? depth : 1);
    const joint = body - 1.5 - 2.34 * high;
    const spread = local ? 5.6 * depth : 3.33 + 2.27 * abs(depth);
    const homeX = chest + s * (spread - 1.67 * tuck) + turn * (3.2 + forward);
    const homeY = -2.46 - bounce - 2 * jump - 2.89 * step.lift * travel - 2.37 * curl - 1.7 * purr
      + .62 * depth * forward + 4.2 * landing - 6.24 * tuck;
    const tip = hand(p, g, s, homeX, homeY, 21.55);
    const sweep = greeting ? p.sweep ?? 0 : dance ? s * cos(stride) : 0;
    if (local && (tip.reach || dance)) {
      // A webbed hand fans out at the wrist. Only the shoulder and upper
      // arm carry the greeting around the body as the animal turns.
      if (dance) tip.reach = .5 + .44 * s * sin(stride);
      const [upX, upY] = localHand(p, s, root, joint, 13.36 + 1.83 * sweep,
        9.17 + 1.41 * sweep, -10.3 + 1.38 * sweep);
      const [outX, outY] = localHand(p, s, root, joint, 12.24, 11.5, -1.58);
      const hit = min(tip.reach, g.hit);
      tip.x = homeX + (upX - homeX) * tip.reach + (outX - upX) * hit;
      tip.y = homeY + (upY - homeY) * tip.reach + (outY - upY) * hit;
    }
    if (!p.side && g.aim > 1) {
      const close = 4 * s * g.hit * (1 - partner);
      tip.x += close * g.dy;
      tip.y -= close * g.dx;
    }
    tip.x = homeX + support * (tip.x - homeX);
    tip.y = homeY + support * (tip.y - homeY);
    tip.reach *= support;
    // Cock one wrist outside the eye ridge. When the second hand joins,
    // keep the elbows wide and close the webbed fingertips overhead.
    const overhead = high * tip.reach * (1 - abs(g.dx)) ** 2;
    const arc = 10.75 * high * sin(PI * support) ** 2;
    tip.x += s * (arc + overhead * (9.05 - 9.52 * partner));
    tip.y -= overhead;
    if (wall) {
      const hold = pawStep(stride + (s < 0 ? PI : 0), 53 / 2.36, .56);
      tip.x = homeX + wall * ((p.wallSide || 1) * (13.98 + 2.1 * hold.lift) - homeX);
      tip.y = homeY + wall * (-16.5 - hold.forward + 4.43 * hold.lift - homeY);
      tip.reach = wall;
    }
    if (p.plant) [tip.x, tip.y] = contactPoint(p, 1, s, tip.x, tip.y,
      jumping ? max(step.lift, air) : step.lift, 1, tip.reach + tuck > 0);
    const span = local && tip.reach ? 17.8 : jumping ? 20.3 : 19.86;
    [tip.x, tip.y] = local && tip.reach
      ? clearFace(root, joint, tip.x, tip.y, span, x, y - (jumping ? 1.5 : 0), 16.14, 10.3)
      : limitReach(root, joint, tip.x, tip.y, span);
    const bend = s * (local ? depth : 1) * (2.71 + 1.36 * load - 1.84 * landing - 6.35 * tip.reach
      - (5.91 + 2.27 * partner) * overhead);
    const far = local && (depth < -.3 || s * turn > .45);
    const visible = max(1 - back, tip.reach);
    if (visible) limb(c, root, joint, tip.x, tip.y, bend, coat.base,
      (jumping ? 2.29 : 1.93) * visible);
    if (tip.contact && (!p.side || p.side === s)) {
      // A lifted hand shares the load only when its pads reach the grip.
      const pressure = support ** 5;
      contactX += tip.x * pressure;
      contactY += tip.y * pressure;
      weight += pressure;
    }
    if (tip.reach) {
      const angle = -.18 * s - (2.84 + .41 * sweep) * s * tip.reach;
      const palm = () => {
        foot(c, coat, tip.x, tip.y, angle, 1 + .18 * tip.reach);
        if (p.mittens) mitten(c, p, tip.x, tip.y, 3.62, angle);
      };
      if (far) palm();
      else pads.push(palm);
    } else if (visible) {
      foot(c, coat, tip.x, tip.y, -.18 * s, visible);
      if (p.mittens) mitten(c, p, tip.x, tip.y, 3.21 * visible, -.18 * s);
      c.anchor?.('foot', tip.x, tip.y + 2.53, visible * planted * clamp(1 - 3.5 * step.lift * travel - purr));
    }
  }
  if (weight) c.anchor?.('paw', contactX / weight, contactY / weight, 0);
  if (!jumping && depth < -.45) fin(c, p, hip, body + 2.11, turn, depth, wave, coat);
  c.save();
  c.translate(x, y);
  c.rotate(.81 * p.tilt + .12 * g.lean + .12 * turn * (p.push || 0) + .1 * wave
    + .18 * sleep - .19 * turn * launch * (jumping ? 1 : 0));
  const look = g.aim > 1 ? { ...p, gazeX: p.gazeX + p.paw * (g.dx - p.gazeX),
    gazeY: p.gazeY + p.paw * (g.dy - p.gazeY) } : p;
  if (jumping) frogHead(c, look, iris, turn, depth, load, air, gape, coat);
  else axolotlHead(c, look, iris, turn, depth, wave, gape, coat);
  c.restore();
  for (const palm of pads) palm();
  c.restore();
}
