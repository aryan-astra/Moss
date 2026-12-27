import { tint } from './look.js';
import { pawStep } from './gait.js';
import { contactPoint } from './footing.js';

const { PI, abs, cos, sin, sqrt, min, max } = Math;
const sides = [-1, 1];
const unit = t => max(0, min(1, t));
const mix = (a, b, t) => a + (b - a) * t;
const ink = '#332137';
const cream = '#fff3dd';
const capybara = { base: '#cf9058', shade: '#a05d3a', stripe: '#81462f', light: '#edb980' };
const hamster = { base: '#f7ad69', shade: '#d57846', stripe: '#a95336', light: '#ffd295' };
const hermit = { base: '#f66b49', shade: '#c33832', stripe: '#8d2734', light: '#ffac67' };
const coats = { capybara, hamster, hermit };

function pigments(source, color) {
  if (!color) return source;
  const dye = swatch => tint(swatch, color, source.base);
  return { base: color, shade: dye(source.shade), stripe: dye(source.stripe), light: dye(source.light) };
}

function paint(c, color, width = .94) {
  c.closePath();
  c.fillStyle = color;
  c.fill();
  if (width) {
    c.strokeStyle = ink;
    c.lineWidth = width;
    c.stroke();
  }
}

function oval(c, x, y, rx, ry, color, width = 0) {
  c.beginPath();
  c.ellipse(x, y, rx, ry, 0, 0, PI * 2);
  paint(c, color, width);
}

// Keep the closing edge part of the outline. A roundRect following
// subpath would leave a separate round dot at its top-left corner.
function roundBody(c, w, top, bottom, radius) {
  const r = min(w, (bottom - top) / 2, radius);
  c.moveTo(-w + r, top);
  c.lineTo(w - r, top);
  c.quadraticCurveTo(w, top, w, top + r);
  c.lineTo(w, bottom - r);
  c.quadraticCurveTo(w, bottom, w - r, bottom);
  c.lineTo(-w + r, bottom);
  c.quadraticCurveTo(-w, bottom, -w, bottom - r);
  c.lineTo(-w, top + r);
  c.quadraticCurveTo(-w, top, -w + r, top);
}

function arc(c, x, y, a, b, u, v, color, width = .81) {
  c.strokeStyle = color;
  c.lineWidth = width;
  c.beginPath();
  c.moveTo(x, y);
  c.quadraticCurveTo(a, b, u, v);
  c.stroke();
}

function coat(c, colors, h) {
  const wash = c.createLinearGradient(-.25 * h, -h, .25 * h, h);
  wash.addColorStop(0, colors.light);
  wash.addColorStop(.55, colors.base);
  wash.addColorStop(1, colors.shade);
  return wash;
}

function eye(c, p, iris, color, scale, sleepy) {
  c.save();
  scale *= p.look?.eyeSize ?? 1;
  c.scale(scale, scale);
  const joy = max(p.purr, p.stretch);
  const blink = max(p.blink, p.sleep, p.curl, joy);
  if (blink > .73) {
    arc(c, -2.19, 0, 0, joy > .65 ? -2.61 : 1.88, 2.19, 0, ink, 1.07);
  } else if (p.dizzy > .35 && p.dizzy < 1.85) {
    for (const s of sides) arc(c, -1.49, s * 1.46, 0, 0, 1.49, -s * 1.46, ink, 1.16);
  } else {
    c.translate(.42 * p.gazeX, .34 * p.gazeY);
    c.scale(1, 1 - blink);
    if (iris) {
      c.save();
      c.scale(2.76, 3.18);
      iris(c, p, color);
      c.restore();
      arc(c, -2.74, -.65, -.2, -4.96, 2.63, -1.1, ink, .8);
    } else {
      oval(c, 0, 0, 2.12, sleepy ? 1.85 : 2.62, '#231328');
      if (p.look?.eyeColor) {
        oval(c, 0, 0, 1.8, sleepy ? 1.56 : 2.24, p.look.eyeColor);
        oval(c, .06, -.12, .95, sleepy ? 1.04 : 1.42, '#231328');
      }
      oval(c, -.59, -.79, .72, .72, '#fff');
      oval(c, .74, .84, .44, .38, '#ffdaac');
      if (sleepy) arc(c, -2.48, -1.83, .09, -1.33, 2.35, -1.85, ink, .86);
    }
  }
  c.restore();
}

// The little lily stays balanced on the forehead independently of ear flicks.
function lily(c, p, tilt) {
  c.save();
  c.rotate(tilt);
  oval(c, .13, .1, 5.96, 1.56, '#67b984', .78);
  for (const s of [1, -1, 0]) {
    c.save();
    c.rotate(.88 * s + .15 * (p.turn ?? 0));
    oval(c, 0, -2.12, 1.73, 2.71, s ? '#ec85a1' : '#ffb7ca', .7);
    c.restore();
  }
  oval(c, 0, -.46, 1.75, .98, '#ffd766', .5);
  c.restore();
}

function snout(c, p, small, x, z, munch, colors) {
  const visible = unit(1 + 1.62 * z);
  if (!visible) return;
  c.save();
  c.translate((small ? 11.02 : 11.46) * x, (small ? 3.33 : 2.15) + 1.28 * z + .65 * p.gazeY);
  c.scale(sqrt(visible) * (1 - .18 * abs(x)), sqrt(visible));
  if (small) {
    const lip = munch + .79 * p.paw;
    if (lip > .12) oval(c, 0, 1.88, 1.25, lip * 1.53, '#942945', .58);
    for (const s of sides) {
      arc(c, 0, .38, .88 * s, 2.99, 2.02 * s, 1.16, ink, .64);
      if (s * x > .53) continue;
      arc(c, 3.31 * s, 1.84, 6.79 * s, 1.98, 8.37 * s, 3.09, '#8c4b40', .54);
      arc(c, 3.9 * s, .52, 7.59 * s, -.33, 9.13 * s, -.19, '#8c4b40', .54);
    }
    c.beginPath();
    c.moveTo(-1.71, -.34);
    c.quadraticCurveTo(0, -1.44, 1.71, -.34);
    c.quadraticCurveTo(0, 2.34, -1.71, -.34);
    paint(c, '#fb838c', .65);
  } else {
    // The capybara's blunt nose projects past the cheek in profile.
    const nose = c.createLinearGradient(0, -3.34, 0, 4.95);
    nose.addColorStop(0, colors.shade);
    nose.addColorStop(1, colors.stripe);
    c.beginPath();
    roundBody(c, 6.13, -2.93, 5.48, 3.51);
    paint(c, nose, .81);
    for (const s of sides) {
      oval(c, 2.81 * s + .46 * x, -.67, .94, .73, '#361c27');
      oval(c, 4.27 * s, 1.63, .38, .29, colors.light);
      oval(c, 3.21 * s, 2.31, .28, .27, colors.light);
    }
    arc(c, 0, .52, 0, 1.55, 0, 2.31, ink, .64);
    arc(c, -2.19, 2.95, 0, 3.78 + munch, 2.19, 2.95, ink, .76);
    arc(c, -1.59, -1.81, -.3, -2.16, .82, -1.81, '#efb875', .55);
  }
  c.restore();
}

function rodentHead(c, p, v, iris) {
  const { small, colors, yaw, rest, munch, idle } = v;
  const x = cos(yaw), z = sin(yaw);
  const w = small ? 13.37 : 11.95;
  c.anchor?.('head', 0, 0, w - .74);
  for (const s of sides) {
    const flick = idle * sin(16 * p.time + s);
    const angle = yaw - .97 * s;
    c.save();
    c.translate((small ? 10.91 : 9.31) * cos(angle), -8.72 + 1.86 * sin(angle) + .65 * rest);
    c.rotate(.27 * s + .36 * flick);
    const size = p.look?.earSize ?? 1;
    c.scale((small ? 1 : .71) * size, (small ? 1 : .8) * size);
    oval(c, 0, 0, 3.84, 4.54, p.look?.earColor || colors.shade, .91);
    const inside = small ? '#ffacac' : '#643731';
    oval(c, 0, .29, 2.61, 3.14, tint(inside, p.look?.earColor, coats[small ? 'hamster' : 'capybara'].shade));
    c.restore();
  }
  const surface = coat(c, colors, 10);
  if (small) {
    const cheeks = w + .92 * munch;
    c.beginPath();
    c.moveTo(0, -10.53);
    c.bezierCurveTo(9.08, -10.53, 11.26, -4.3, cheeks, 2.14);
    c.bezierCurveTo(cheeks + .97, 9.09, 8.31, 10.23, 0, 10.23);
    c.bezierCurveTo(-8.31, 10.23, -cheeks - .97, 9.09, -cheeks, 2.14);
    c.bezierCurveTo(-11.26, -4.3, -9.08, -10.53, 0, -10.53);
  } else {
    c.beginPath();
    roundBody(c, w, -10.27, 9.98, 9.66);
  }
  paint(c, surface, 1.09);
  c.save();
  c.clip();
  if (small && z > -.57) {
    c.save();
    c.translate(x * w, 0);
    c.scale(.72 + .28 * z, 1);
    c.beginPath();
    c.moveTo(-16, 4.75);
    c.bezierCurveTo(-9.5, -1.6, -6.32, 6.23, -2.01, -2.06);
    c.quadraticCurveTo(0, -6.21, 2.01, -2.06);
    c.bezierCurveTo(6.32, 6.23, 9.5, -1.6, 16, 4.75);
    c.lineTo(16, 11);
    c.lineTo(-16, 11);
    paint(c, cream, 0);
    c.restore();
  }
  arc(c, -7.43, -6.69, -5.93, -8.45, -3.31, -8.32, colors.light, .98);
  c.restore();
  for (const s of sides) {
    const a = yaw - (small ? .53 : .73) * s;
    const visible = sin(a);
    if (visible <= .015) continue;
    c.save();
    c.translate((small ? 11.27 : 10.3) * cos(a), (small ? .61 : -1.28) - .34 * sin(a));
    c.scale(sqrt(visible), 1);
    oval(c, 1.55 * s, 3.24, small ? 2.24 : 1.51, .88, small ? '#ff9ca1' : '#ed846c');
    eye(c, p, iris, small ? '#b383f1' : '#52ceb6', small ? 1.11 : .91, !small);
    c.restore();
  }
  snout(c, p, small, x, z, munch, colors);
  if (!small) {
    c.save();
    c.translate(1.43 * x, -10.15 + .29 * sin(p.time * 3.14));
    lily(c, p, -.62 * p.tilt + .12 * v.sway);
    c.restore();
  } else if (iris) {
    c.save();
    c.translate(-8.6 * sin(yaw + .42), -7.24);
    c.rotate(-.37 + .15 * v.sway);
    for (const s of sides) oval(c, 2.13 * s, 0, 2.25, 2.52, '#f25982', .74);
    oval(c, 0, 0, 1.56, 1.58, '#ffd767', .6);
    c.restore();
  }
}

// A receding spire sits behind the opening of the shell. Its spiral
// follows the shell's own axes, so it rocks with each sideways step.
function shell(c, p, v, iris) {
  c.save();
  c.translate(-v.x * 7.46, -4.51 - 2.4 * v.z);
  c.rotate(.21 * v.x + .13 * v.sway - .19 * v.turn);
  const lilac = { base: '#a389d9', shade: '#65529d', light: '#ffe1dc' };
  const glaze = coat(c, lilac, 13);
  oval(c, -v.x * 7.17, -6.21, 8.31, 7.63, '#9280ca', 1.02);
  oval(c, 0, 0, 13.79, 13.16, glaze, 1.07);
  c.save();
  c.translate(-1.23 * v.x, -1.83);
  c.scale(1 - .37 * abs(v.x), 1);
  c.beginPath();
  c.moveTo(4.14, 9.83);
  c.bezierCurveTo(15.21, 2.19, 8.26, -9.78, -.24, -8.55);
  c.bezierCurveTo(-11.04, -7.71, -11.19, 6.25, -2.91, 6.51);
  c.bezierCurveTo(4.21, 7.57, 7.25, -2.51, .38, -3.09);
  c.bezierCurveTo(-3.95, -3.89, -4.21, 2.29, -.62, 1.04);
  c.strokeStyle = '#675090';
  c.lineWidth = 1.38;
  c.stroke();
  arc(c, -6.83, -4.85, -3.79, -9.31, .38, -8.55, '#fff2db', 1.11);
  c.restore();
  for (const s of sides) {
    oval(c, s * 10.79, -4.42, .94, 1.16, '#fbd5db');
    oval(c, s * 11.46, -1.92, .51, .54, '#fff1df');
  }
  if (iris) {
    c.save();
    c.translate(-v.x * 6.31, -11.16);
    c.rotate(-.26 * v.x);
    c.beginPath();
    for (let i = 0; i < 10; ++i) {
      const r = i % 2 ? 2.23 : 4.46;
      const a = PI * .2 * i;
      if (!i) c.moveTo(0, -r);
      else c.lineTo(r * sin(a), -r * cos(a));
    }
    paint(c, '#ffcd4a', .78);
    oval(c, -.43, -.86, 1.06, .58, '#fffac6');
    c.restore();
  }
  c.restore();
}

function crabHead(c, p, v, iris) {
  const x = cos(v.yaw), z = sin(v.yaw);
  c.anchor?.('head', 0, -1.49, 10.8);
  const near = x < 0 ? 1 : -1;
  const size = p.look?.earSize ?? 1;
  const stalk = p.look?.earColor || v.colors.base;
  for (const s of [-near, near]) {
    const a = v.yaw - s * .73;
    const glance = .47 * sin(6.31 * p.time + s) * v.idle;
    const xx = 9.67 * cos(a) + s * (2.1 * size + glance) + .53 * p.gazeX;
    const yy = -7.48 - 5.72 * (size - 1) - 1.74 * s * x + glance + 3.34 * v.rest;
    arc(c, 5.95 * cos(a), 1.63, xx, -5.87, xx, yy, ink, 1.67 + 3.16 * size);
    arc(c, 5.95 * cos(a), 1.63, xx, -5.87, xx, yy, stalk, 3.16 * size);
    // The stalk's rim is visible even when its shaft is hidden by the shell.
    const rim = p.look?.earColor;
    oval(c, xx, yy, 4.18, 4.61, rim || (sin(a) <= -.5 ? v.colors.light : cream), .99);
    if (rim && sin(a) > -.5) oval(c, xx, yy, 3.59, 4.02, cream);
    if (sin(a) <= -.5) continue;
    c.save();
    c.translate(xx + .84 * x, yy + .11);
    c.scale(sqrt(unit(.58 + sin(a))), 1);
    eye(c, p, iris, '#3eb9e0', 1.03, false);
    c.restore();
  }
  oval(c, 0, 1.48, 11.62, 6.83, coat(c, v.colors, 7.91), 1.04);
  for (const s of sides) {
    oval(c, 7.41 * s, 1.59, 2.12, 1.17, '#ffada0');
    oval(c, 7.41 * s, 1.21, .51, .44, '#ffead0');
    oval(c, 8.53 * s, .01, .44, .41, '#ffce97');
  }
  if (z > -.47) {
    const grin = max(p.paw, p.purr, p.stretch);
    c.save();
    c.translate(x * 7.43, 2.22);
    c.scale(unit(1 + z * 2.11), 1);
    if (grin > .22) {
      oval(c, 0, .37, 2.28, 2.13 * grin, '#712033', .76);
      oval(c, .04, .36 + grin, 1.38, .81 * grin, '#ff9292');
    } else {
      arc(c, -2.17, 0, 0, 2.52, 2.17, 0, ink, 1.07);
    }
    c.restore();
  }
}

// The two halves of the claw hinge around a shared knuckle. Open wide
// on the backswing, pinch at contact, then keep a gentle hold on drags.
function claw(c, p, v, side, raise, press) {
  const width = side < 0 ? 1.16 : .94;
  const open = .09 + .51 * (raise - press) + .24 * p.drag +
    .18 * v.idle * (.5 + .5 * sin(14 * p.time + side));
  c.save();
  c.scale(side * width, width);
  c.translate(-1.62, 2.26);
  c.rotate(.38 + .29 * v.sway);
  for (const s of sides) {
    c.save();
    c.rotate(open * s);
    c.beginPath();
    c.moveTo(-s * .24, 2.91);
    c.bezierCurveTo(5.32 * s, 3.89, s * 5.69, -2.88, 2.01 * s, -5.71);
    c.quadraticCurveTo(.51 * s, -6.49, .87 * s, -3.11);
    c.lineTo(.25 * s, -2.11);
    c.lineTo(.69 * s, -1.21);
    c.lineTo(-s * .24, .35);
    paint(c, s > 0 ? v.colors.base : tint('#ff8252', p.look?.coatColor, hermit.base), .87);
    arc(c, s * 3.29, -2.29, s * 3.81, -1.25, s * 3.54, -.35, '#ffd68e', .72);
    c.restore();
  }
  oval(c, -.15, 1.42, 2.96, 1.45, v.colors.shade);
  c.restore();
}

function crabLegs(c, p, v) {
  for (const s of sides) {
    for (let i = -1; i <= 1; ++i) {
      const step = pawStep(p.stride + PI * (i + (s > 0 ? 1 : 0)), v.distance, .53 - .24 * p.sprint);
      const reach = v.walk * step.forward;
      const root = v.bx + s * 7.98 + i * v.x * 3.57;
      const [foot, y] = contactPoint(p, i + 1, s, s * (15.55 - i * 2.37) + reach * v.x,
        -1.18 + 1.55 * i + .62 * v.z * reach - 4.13 * step.lift * v.walk - 5 * v.tuck, step.lift);
      c.anchor?.('foot', foot, y + 1.44, (1 - v.tuck) * (1 - step.lift * v.walk));
      const knee = s * (15.86 - i * 2.88) + v.x * .47 * reach;
      const joint = v.by + i * 2.36 - 1.17 - .73 * step.lift * v.walk;
      for (const outline of [true, false]) {
        const color = outline ? ink : i === 1 ? v.colors.base : v.colors.shade;
        const extra = outline ? 1.69 : 0;
        arc(c, root, v.by + 4.56, .5 * (root + knee), joint, knee, joint, color, 2.68 + extra);
        arc(c, knee, joint, knee + 2.06 * s, y - 3.35, foot, y, color, 1.83 + extra);
      }
      oval(c, knee, joint - .29, .97, .47, v.colors.light);
    }
  }
}

function foot(c, s, x, y, color, small, roll) {
  c.save();
  c.translate(x, y);
  c.rotate(roll);
  c.scale(s, 1);
  oval(c, 0, 0, small ? 2.72 : 3.32, small ? 1.92 : 2.19, color, .87);
  for (const toe of sides) arc(c, .88 * toe, .79, toe, 1.29, toe, 1.67,
    small ? '#ce6775' : '#562e2d', .54);
  c.restore();
}

function hindLeg(c, p, v, s) {
  const { x, z, small, colors, walk, sit, rest, tuck } = v;
  const step = pawStep(v.phase + (s < 0 ? PI : 0), v.distance, .54 - .25 * p.sprint);
  const forward = (small ? -3.67 : -6.22) * (1 - sit - rest) + 1.38 * sit + walk * step.forward;
  const hip = -x * (small ? 2.77 : 5.03) + s * z * 4.98;
  const [tx, ty] = contactPoint(p, 0, s, x * forward + s * z * (small ? 5.91 : 6.37),
    -2.04 + .62 * z * (walk * step.forward) - s * x * 1.37 -
    4.47 * walk * step.lift - tuck * 5.76, step.lift);
  const color = s * x > 0 ? colors.shade : colors.base;
  const knee = v.by + (small ? 5.68 : 3.77);
  const r = small ? 4.53 : 5.16;
  c.beginPath();
  c.moveTo(hip - r, knee - 1.53);
  c.quadraticCurveTo(hip - r - 1.36, knee + 1.4, tx - 2.32, ty);
  c.lineTo(tx + 2.31, ty);
  c.quadraticCurveTo(hip + r + 1.52, knee + 1.4, hip + r, knee - 1.53);
  c.bezierCurveTo(hip + r, knee - 6.6, hip - r, knee - 6.6, hip - r, knee - 1.53);
  paint(c, color);
  c.anchor?.('foot', tx, ty + 2.14, (1 - tuck) * (1 - walk * step.lift));
  foot(c, s, tx, ty, small ? '#ffb9b2' : colors.stripe, small, x * step.roll * walk * .45);
}

function forelimb(c, p, v, s) {
  const { x, z, small, crab, colors, bx, by, walk, tuck, sit } = v;
  const hand = z < 0 ? -s : s;
  const first = s === v.arm;
  const side = first ? v.lead : -v.lead;
  const show = p.action === 'dance' || p.action === 'wave';
  const reach = max(p.drag, first || !p.side ? p.paw : 0);
  const tap = show ? 0 : reach;
  const press = tap ? min(tap, max(p.drag, p.attack ?? 0)) : 0;
  const stretch = max(p.stretch, v.jump, p.climb ?? 0);
  const wave = p.action === 'wave' ? p.paw * (hand === 1 ? 1 : .15) :
    p.action === 'dance' ? .5 + .47 * hand * sin(p.stride) : 0;
  const open = max(stretch, wave);
  const lift = max(open, tap);
  const step = pawStep(v.phase + (s > 0 ? PI : 0) + .18, v.distance, .52 - .24 * p.sprint);
  const stride = walk * step.forward;
  const shoulder = (small ? 6.7 : 7.12) * s * z + x * (small ? 4.45 : 6.38);
  const root = bx + mix(shoulder, side * 6.33, tap);
  const joint = by + (crab ? 4.28 : -1.03) + 1.55 * min(1, -s * x);
  let tx = x * ((small ? 4.68 : 6.26) + stride) + s * z * (small ? 4.43 : 5.45);
  let ty = -2.23 + .62 * z * stride - s * x * 1.17 - 4.63 * step.lift * walk - 5.16 * tuck;
  if (!crab && p.plant) [tx, ty] = contactPoint(p, 1, s, tx, ty, step.lift);
  if (crab) {
    tx = bx + hand * (15.55 + 1.49 * v.sway) + x * 3.45;
    ty = by - .18 + hand * v.sway * 2 - 2.57 * v.idle;
  } else if (small) {
    const hold = max(sit, v.munch, p.purr);
    tx = mix(tx, bx + x * 7.33 + hand * 2.18, hold);
    ty = mix(ty, by - .59 - v.munch * 1.91, hold);
  }
  tx = mix(tx, bx + hand * (16.33 + 2.32 * wave), open);
  ty = mix(ty, by - 7.1 - 5.26 * wave + sin(p.time * 14) * 2.41 * wave, open);
  tx = mix(tx, bx + side * 16.1, tap);
  ty = mix(ty, by - 8.61, tap);
  const aimX = p.aimX ?? 0, aimY = p.aimY ?? 0;
  tx = mix(tx, aimX - (first ? 0 : v.lead * (crab ? 6.62 : 4.33)), press);
  ty = mix(ty, aimY - 18 + (first ? 0 : 2.57), press);
  const high = unit((joint - ty) / 17);
  const elbow = 8.46 * high * lift * side + mix(root, tx, .43) + (crab ? hand * 3.76 : -x * 1.82) + 2.44 * lift * side;
  const mid = mix(joint, ty, .48) + 3.52 * lift + (crab ? 4.11 : 0);
  const r = crab ? 2.99 : small ? 3.53 : 5.25;
  arc(c, root, joint, elbow, mid, tx, ty, ink, r + 1.8);
  arc(c, root, joint, elbow, mid, tx, ty, s * x > .4 && !lift ? colors.shade : colors.base, r);
  if (crab) {
    c.save();
    c.translate(tx, ty);
    claw(c, p, v, hand, lift, press);
    c.restore();
  } else {
    const load = 1 - max(tuck, lift, small ? max(sit, v.munch, p.purr) : 0);
    c.anchor?.('foot', tx, ty + 2.14, load * (1 - walk * step.lift));
    foot(c, s, tx, ty, small ? '#ffb9b2' : colors.stripe, small, hand * -.57 * lift + x * walk * step.roll * .4);
  }
  if (first) c.anchor?.('paw', tx, ty, 0);
}

function barrel(c, p, v, iris) {
  const { small, colors, x, z, sit, rest, sway, breath } = v;
  c.save();
  c.translate(v.bx, v.by);
  c.rotate(v.lean);
  const w = small ? 10.76 + 1.57 * abs(x) : 10.6 + 4.08 * abs(x) * (1 - .55 * sit);
  const h = (small ? 10.31 : 9.59) + 1.38 * sit - rest * 1.77;
  const tail = () => oval(c, -x * 11.12, 2.93 - z * 2.28 + .44 * sway, 2.95, 2.65, cream, .87);
  if (small && z >= 0) tail();
  c.scale(1 - .03 * breath + .068 * rest, 1 + .04 * breath);
  const color = coat(c, colors, h);
  c.beginPath();
  roundBody(c, w, -h, h, small ? 10.18 : 9.57);
  paint(c, color, 1.03);
  c.save();
  c.clip();
  const front = unit(1.15 + z * 1.62);
  if (front) oval(c, x * (w - 2.76), h * .51, w * .71 * front, h * .87,
    small ? cream : tint('#ebb67c', p.look?.coatColor, capybara.base));
  c.restore();
  if (!small && abs(x) > .58) {
    for (let i = 0; i < 3; i++) {
      const a = (3.81 + i * 2.19) * -x;
      arc(c, a, -.91 + i % 2, a + x, -1.34 + i % 2, a + x * 1.23, -1.87 + i % 2, colors.shade, .67);
    }
  }
  if (small && z < 0) tail();
  if (iris && !small) {
    oval(c, x * 4.46, -4.63, 9.28, 3.99, '#279684', .86);
    if (z > -.22) {
      oval(c, x * 10.11, -1.74, 2.16, 2.15, '#ffcc49', .8);
      oval(c, x * 10.11 - .51, -2.37, .71, .58, '#fffbd4');
    }
  }
  c.restore();
}

export function drawShore(c, p, iris, pet) {
  const colors = pigments(coats[pet], p.look?.coatColor);
  const small = pet === 'hamster', crab = pet === 'hermit';
  const { stride, time, travel, sprint, stretch, sleep, drag, purr, gazeX, gazeY } = p;
  const x = cos(p.facing), z = sin(p.facing);
  const near = x < 0 ? 1 : -1;
  const turn = p.turn ?? 0, push = p.push ?? 0, jump = p.jump ?? 0;
  const rest = max(sleep, p.curl);
  const tuck = max(rest, jump, .43 * drag, .52 * (p.climb ?? 0));
  const walk = travel * (1 - max(rest, jump));
  const sit = p.sit * (1 - max(stretch, rest, p.paw, walk));
  const idle = (1 - max(rest, stretch, travel, p.paw, drag, purr)) *
    max(0, sin(time * (small ? 1.91 : 1.24) - 1.04)) ** 6;
  const munch = idle * (.5 + .5 * sin(time * (small ? 21 : 9)));
  const cycles = small ? 2 : 1;
  const phase = cycles * stride;
  const sway = walk * sin(phase);
  const hop = walk * (.5 - .5 * cos(2 * phase));
  const breath = sin(time * (small ? 3.77 : 2.71));
  const lead = p.side || (p.aimX < 0 ? -1 : 1);
  const arm = z < 0 ? -lead : lead;
  const hit = max(p.attack ?? 0, drag);
  const reach = hit * (p.aimX ?? 0) / 23;
  const wind = p.paw - hit;
  const bx = z * sway * (crab ? 1.83 : 1.07) + 2.84 * reach - .93 * wind * lead;
  const by = (crab ? -11.56 : small ? -12.64 : -12.23) - hop * (small ? 2.61 : 1.33) +
    (crab ? 3.84 : 4.64) * rest + .42 * breath + .54 * purr - 1.32 * wind + .61 * hit;
  const lean = .081 * sway * z + x * (.085 * sprint + .12 * push) + .15 * reach + .14 * z * turn;
  const yaw = p.facing + .26 * (gazeY * x - gazeX * z) + .22 * turn - .18 * reach * z +
    idle * (small ? .08 : .34) * sin(5 * time);
  const v = { small, crab, colors, x, z, walk, sit, tuck, rest, jump, turn, lean, bx, by,
    yaw, sway, breath, hop, idle, munch, arm, lead, phase, distance: (p.strideDistance ?? 24 + 24 * sprint) / cycles };

  c.save();
  c.lineCap = c.lineJoin = 'round';
  if (crab) {
    crabLegs(c, p, v);
  } else {
    hindLeg(c, p, v, -near);
    hindLeg(c, p, v, near);
  }
  const raised = s => p.drag > .01 || stretch > .01 || jump > .01 ||
    p.paw > .01 && (s === arm || !p.side);
  const behind = s => !raised(s) && (z < -.36 || s * x > .42) && !crab;
  for (const s of sides) if (behind(s)) forelimb(c, p, v, s);
  const drawShell = () => {
    c.save();
    c.translate(bx, by);
    c.rotate(lean);
    shell(c, p, v, iris);
    c.restore();
  };
  if (!crab) barrel(c, p, v, iris);
  else if (z > -.42) drawShell();
  for (const s of sides) {
    if (!behind(s) && !raised(s)) forelimb(c, p, v, s);
  }
  c.save();
  const dodge = hit * unit(-(p.aimY ?? 0) / 17);
  const neck = crab ? 6.63 : (small ? 5.12 : 8.38) * (1 - .57 * sit) + 1.84 * sprint;
  const drop = crab ? .43 : (small ? -10.34 : -9.74) - 2.36 * sit +
    6.16 * rest - 1.85 * stretch + 1.07 * purr + .83 * munch;
  c.translate(bx + neck * x + .85 * gazeX - 4.72 * lead * dodge,
    by + drop + .51 * breath + .48 * gazeY + .67 * walk * sin(2 * stride - .71));
  c.rotate(p.tilt + .45 * lean + .38 * rest + idle * (small ? -.2 : .16) - .07 * sway);
  if (iris) c.scale(1.055, 1.055);
  if (crab) crabHead(c, p, v, iris);
  else rodentHead(c, p, v, iris);
  c.restore();
  if (crab && z <= -.42) drawShell();
  for (const s of [-arm, arm]) if (raised(s)) forelimb(c, p, v, s);
  c.restore();
}
