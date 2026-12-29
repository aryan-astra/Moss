import { pawStep } from './gait.js';
import { contactPoint } from './footing.js';
import { tint } from './look.js';
import { curve, face, fill, gesture, glaze, ink, oval } from './spring.js';
import { clearFace, limitReach, localHand, rise, supportWeight } from './reach.js';
import { garment, mitten } from './wardrobe.js';

const { PI, abs, atan2, cos, hypot, max, min, sin, sqrt } = Math;
const sides = [-1, 1];
const clamp = n => min(1, max(0, n));
const mix = (a, b, t) => a + (b - a) * t;
const ease = n => .5 - .5 * cos(PI * clamp(n));

function star(c, x, y, angle) {
  c.save();
  c.translate(x, y);
  c.rotate(angle);
  c.beginPath();
  c.moveTo(0, -3.63);
  for (let i = 1; i < 10; i++) {
    const r = i % 2 ? 1.86 : 3.63;
    c.lineTo(r * sin(PI * i / 5), -r * cos(PI * i / 5));
  }
  c.closePath();
  fill(c, '#ffc747', .57);
  oval(c, -.56, -.69, .9, .54, '#fff6b0', 0, -.74);
  c.restore();
}

// The inner curve unfurls before the tip. Sample the same cubic for the
// suction cups so they follow the skin as the arm stretches or curls.
function tentacle(c, x, y, tx, ty, bend, color, pads, reach, paint, width, unfurl) {
  const dx = tx - x, dy = ty - y, len = hypot(dx, dy);
  const long = clamp((len - 12) / 22);
  const a = bend * (1 - .64 * unfurl);
  const b = bend * (.64 + .58 * unfurl);
  const tip = 2.44 - .66 * long;
  c.save();
  c.translate(x, y);
  c.rotate(atan2(-dx, dy));
  if (width !== 1) c.scale(width, 1);
  c.beginPath();
  c.moveTo(-3.72, 0);
  c.bezierCurveTo(a - 4.74, len / 3, b - tip - .52, len * 2 / 3, -tip, len);
  c.bezierCurveTo(-tip, len + 1.34 * tip, tip, len + 1.34 * tip, tip, len);
  c.bezierCurveTo(b + tip + .52, len * 2 / 3, a + 4.74, len / 3, 3.72, 0);
  c.quadraticCurveTo(.1, -4.51 + 1.28 * reach, -3.72, 0);
  fill(c, glaze(c, 0, len + 2, paint('#8152b0'), paint(color), paint('#dea1fb')), .83);
  if (pads) {
    const size = 1.18 + .52 * reach - .31 * long;
    oval(c, 0, len, size, size * .8, '#ffccde');
    oval(c, 0, len, size * .48, size * .38, '#ed9ec8');
    for (let i = 0; i < 4; ++i) {
      const t = 1 - (3.1 + i * (2.63 + long * .83)) / max(len, 1);
      const r = (.88 - i * .085) * ease((t - .21) / .24);
      if (r < .05) break;
      const u = 1 - t;
      oval(c, 3 * t * u * (u * a + t * b), t * len, r, r * .83, '#ffe2e2');
    }
  }
  c.restore();
}

const shoulders = [3, 8.2, 5.64, 1.93];
const armSpan = [6.88, 15.26, 10.45, 3.72];

export function drawInky(c, p, iris, pet) {
  c.save();
  c.strokeStyle = ink;
  c.lineJoin = c.lineCap = 'round';
  const g = gesture(p);
  const { stride, travel, time, sprint, drag, sleep, curl, stretch, purr } = p;
  const grip = p.climb || 0, lift = p.lift || 0, jump = p.jump || 0;
  const high = rise(p), beat = p.beat || 0;
  const wall = p.wallSide || p.side || 1;
  const wave = sin(stride) * travel, pulse = sin(2 * stride - .7) * travel;
  const breath = sin(2.52 * time);
  const idle = p.sit * (1 - max(sleep, p.doze || 0)) * max(0, sin(1.26 * time)) ** 9;
  // The mantle leads the change of heading. The skirt keeps paddling
  // through the turn and the tips of the outer arms trail behind.
  const heading = p.planned ? p.facing : g.yaw;
  const facing = heading + .25 * cos(heading) - .07 * p.gazeX;
  const towardWall = PI / 2 - .49 * wall - facing;
  const yaw = facing + grip * atan2(sin(towardWall), cos(towardWall));
  const turn = cos(yaw), depth = sin(yaw);
  const waving = p.action === 'wave', dancing = p.action === 'dance';
  const x = 1.68 * wave + turn * (2.21 + 1.2 * (p.push || 0)) + 1.54 * drag * sin(time * 6) + 1.76 * g.lean
    + 1.66 * g.dx * g.hit - .84 * wall * grip;
  const y = -20.6 - 1.38 * pulse - .65 * breath + 7.12 * sleep + 1.42 * p.sit - 1.29 * idle
    - 1.69 * stretch - 1.92 * lift + 1.09 * purr + 1.85 * curl + 1.61 * g.hit - 1.47 * g.wind
    - 3.67 * high - grip * (1.75 + 1.33 * sin(2 * stride - 1.08)) + .52 * beat + .64 * (p.nod || 0);
  const violet = iris ? '#c990ff' : '#bc92df';
  const coat = color => tint(color, p.look?.coatColor, violet);
  const feeler = p.look?.earColor ? color => tint(color, p.look.earColor, '#9465ba') : coat;
  const tips = [];
  let contactX = 0, contactY = 0, weight = 0, held;
  for (let pair = 0; pair < 4; pair++) {
    for (const s of g.order) {
      const phase = stride + pair * 1.48 + (s < 0 ? PI : 0);
      const ripple = sin(time * 2.84 + pair * 1.18 + s) * (1 - .63 * sleep);
      const paddle = sin(phase) * travel;
      const stroke = pawStep(phase, p.strideDistance || 24 * (1 + sprint), .42 + .035 * pair);
      const support = supportWeight(p, s);
      const active = pair === 2 && (!p.side || p.side === s);
      const extension = dancing ? .55 + .39 * s * cos(stride) : max(p.paw, drag);
      const raise = active && !grip ? extension * support : 0;
      const size = pair === 1 ? p.look?.earSize || 1 : 1;
      const across = armSpan[pair] + (armSpan[pair] - shoulders[pair]) * (size - 1);
      const push = stroke.forward * travel * (pair >= 2 ? 1 : .62);
      let tx = s * (across * (1 - .25 * curl - .14 * drag - .18 * jump + .12 * sleep)
        + .91 * ripple + 2.44 * stretch + .84 * pulse) + turn * push
        + drag * 2 * sin(time * 6 - 1.3) - (p.turn || 0) * (3.5 - .65 * pair);
      let ty = -9.73 + 2.39 * pair - stroke.lift * travel * 4.86 - .41 * ripple
        - 3.06 * curl - 2.47 * lift + 1.2 * drag - 1.95 * purr - 2 * jump
        - (pair === 1 ? idle * (s < 0 ? 2.45 : 8.72) + beat * 1.74 : 0);
      ty = min(-2.37, ty + .62 * depth * push);
      const tuck = high * (1 - raise) * (pair === 2 ? 1 : 0);
      tx -= 2.78 * s * tuck;
      ty -= 3.6 * tuck;
      if (pair >= 2 && p.plant)
        [tx, ty] = contactPoint(p, pair, s, tx, ty, stroke.lift, 1, raise + tuck > 0);

      // Two arms share the lip on the wall side. During a hold the tip
      // moves down exactly as far as Excursion moves the body up. Reverse
      // the same stroke on descent. The other six arms gather underneath.
      const climbing = grip && s === wall && (pair === 1 || pair === 2);
      let loaded = false, unfurl = 0;
      if (grip) {
        let gx = x + s * across * .87, gy = y + 15 + pair * 1.72 + ripple;
        if (climbing) {
          const hold = pawStep(stride + (pair === 1 ? PI : 0), 53 / 2.36, .57);
          const upper = p.planned ? -42 : -36;
          gx = wall * (33 / 2.36 + 5.15 * hold.lift);
          gy = upper - hold.forward + 14.5 * hold.lift + 3 * beat / 2.36;
          loaded = hold.lift === 0;
          unfurl = 1 - hold.lift;
        }
        tx = mix(tx, gx, grip);
        ty = mix(ty, gy, grip);
      }
      if (raise) {
        const hit = g.hit * support;
        const gap = p.side ? 0 : 2.66 * supportWeight(p, -s);
        const distance = min(38.3, max(9, g.aim - 2.1));
        const aimed = g.aim > 1;
        const [endX, endY] = aimed ? [distance * g.dx - s * gap * g.dy,
          -17 + distance * g.dy + s * gap * g.dx] : localHand(p, s, x, y, 29, 19, 4.5);
        // A greeting follows the turning mantle. Keep the same flexible
        // stroke and full extension for an actual pointer or climbing hold.
        const beat = waving ? p.sweep ?? 0 : dancing ? s * cos(stride) : cos(6 * time + s);
        const up = waving || dancing ? -6.5 + 2.6 * beat : -2 - 4.62 * sin(6 * time + s) - 5.2 * high;
        const [u, v] = localHand(p, s, x, y, 19 + 2.6 * beat, 6 + 12.5 * turn * turn, up);
        const [liftX, liftY] = clearFace(x, y, u, v, 32, x, y, 16.5, 13.5);
        // Sweep the joining arm around the mantle, clear of the eyes.
        const sweep = 10.2 * high * sin(PI * support) ** 2;
        tx = mix(tx, liftX, raise) + hit * (endX - liftX) + s * sweep;
        ty = mix(ty, liftY, raise) + hit * (max(-53, endY) - liftY);
        unfurl = hit;
      }
      const reach = climbing ? grip : raise;
      const side = mix(s, max(-1, min(1, (tx - x) / 8)), clamp(abs(tx - x) / 13));
      const shoulder = x + mix(s * shoulders[pair], 8.13 * side, reach);
      const joint = y + mix(7.71 - 3 * sleep, 8.6, reach);
      [tx, ty] = limitReach(shoulder, joint, tx, ty, 47);
      const up = clamp((joint - ty - 3) / 11);
      const arc = min(7.7 + 5.85 * up + 1.36 * ripple, .81 * hypot(tx - shoulder, ty - joint));
      const bend = mix(s * (1.73 + 1.81 * ripple + 1.92 * paddle + 2.7 * jump), -side * arc, reach);
      const color = pair < 2 ? '#9465ba' : pair === 2 && !raise ? '#b37ce4' : violet;
      tentacle(c, shoulder, joint, tx, ty, bend, color, pair >= 2 || climbing, reach,
        pair === 1 ? feeler : coat, size, unfurl);
      if (pair >= 2 && !raise && !grip)
        c.anchor?.('foot', tx, ty + 2.48, clamp(1 + (ty + 2.48) * .51 - jump));
      if (loaded) held = [tx, ty];
      if (active) {
        // Keep the first suction cup pinned while the second uncoils.
        // Only transfer load over the last fifth of that long stroke.
        const pressure = ease((support - .8) / .2);
        contactX += tx * pressure;
        contactY += ty * pressure;
        weight += pressure;
      }
      if (pair === 2 || climbing) tips.push({ tx, ty, reach, angle: atan2(shoulder - tx, ty - joint) });
    }
  }
  if (held) c.anchor?.('paw', held[0], held[1], 0);
  else if (weight) c.anchor?.('paw', contactX / weight, contactY / weight, 0);

  c.save();
  c.translate(x, y);
  c.rotate(.8 * p.tilt + .1 * wave + .09 * turn + .12 * drag * sin(time * 6) + .12 * g.lean + .19 * idle);
  const h = 1 - .23 * sleep + .067 * pulse + .081 * drag + .05 * stretch - .09 * curl
    + .029 * breath + .1 * jump - .06 * g.hit - .58 * (p.squash || 0) + .08 * high - .04 * beat;
  c.scale(1 / sqrt(h), h);
  c.anchor?.('head', 0, 0, 12.42);
  c.beginPath();
  c.moveTo(-9.78, 8.63);
  c.bezierCurveTo(-16.76, 1.54, -12.62, -13.53, 0, -13.53);
  c.bezierCurveTo(12.62, -13.53, 16.76, 1.54, 9.78, 8.63);
  c.bezierCurveTo(6.05, 12.39, -6.05, 12.39, -9.78, 8.63);
  fill(c, glaze(c, -13.53, 10.9, coat(iris ? '#f6c7ff' : '#e1bffd'), coat(violet), coat(iris ? '#a464ee' : '#9161c4')));
  c.beginPath();
  c.moveTo(-11.93, 2.63);
  c.bezierCurveTo(-10.61, 9.97, -5.25, 10.96, .34, 10.87);
  c.quadraticCurveTo(9.58, 10.82, 11.44, 4.45);
  c.quadraticCurveTo(-1.06, 13.57, -11.93, 2.63);
  fill(c, coat(iris ? '#b67bef' : '#a279cc'), 0);
  oval(c, -7.97, -5.92, 2.12, 1.19, coat('#ead1ff'), 0, -.79);
  oval(c, -4.9, -8.57, .81, .73, coat('#faeaff'));
  curve(c, 2.84, -11.68, 5.42, -11.1, 6.84, -9.08, .76, coat('#e7c5fa'));
  oval(c, 8.27, -6.26, .72, 1.32, coat('#e7c5fa'), 0, -.78);
  oval(c, 9.84, -3.66, .67, .67, coat('#e7c5fa'));
  for (const s of sides) {
    const show = clamp(.23 - .83 * (depth + s * turn));
    if (show) {
      oval(c, s * 6.37 + 2.57 * turn, .74, 1.52 * show, 1.39 * show, coat('#e7c4f6'));
      oval(c, s * 8.74 + 2.57 * turn, 2.93, .82 * show, .79 * show, coat('#f3d3ff'));
      oval(c, s * 4.66 + 2.57 * turn, 3.54, .62 * show, .66 * show, coat('#dbb3ee'));
    }
  }
  if (iris && depth > -.72) {
    c.save();
    const size = clamp((depth + .72) * 1.4);
    c.translate(-7.86 + 2.89 * turn, -7.09);
    c.scale(size, size);
    star(c, 0, 0, -.37 + .17 * wave + .17 * breath);
    c.restore();
  }
  if (p.outfit) garment(c, p, 0, 9.35, 10.48, 3.8, 0, depth);
  c.translate(0, 1.93);
  const look = grip || g.aim > 1 ? {
    ...p,
    gazeX: mix(p.gazeX, grip ? wall * .75 : g.dx, grip || p.paw),
    gazeY: mix(p.gazeY, grip ? -.66 : g.dy, grip || p.paw)
  } : p;
  face(c, look, iris, 'inky', yaw, 9.93, '#ff77ad');
  c.restore();
  // Roll the near pad ahead of the cheek without crossing the eyes with
  // the entire arm. The mitten follows the pad, never the shoulder.
  for (const { tx, ty, reach, angle } of tips) {
    const cover = clamp((14.4 - hypot(tx - x, ty - y)) / 3) * reach;
    if (p.mittens) mitten(c, p, tx, ty, 2.73, angle);
    else if (cover) {
      c.save();
      c.globalAlpha = cover;
      oval(c, tx, ty, 2.59, 2.72, coat(violet), .75);
      oval(c, tx, ty, 1.65, 1.48, '#ffccde');
      oval(c, tx, ty, .84, .67, '#ed9ec8');
      c.restore();
    }
  }
  c.restore();
}
