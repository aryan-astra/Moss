import { pawStep } from './gait.js';
import { contactPoint } from './footing.js';
import { tint } from './look.js';
import { limitReach, rise, supportWeight } from './reach.js';
import { garment, mitten } from './wardrobe.js';

const { PI, abs, atan2, cos, hypot, max, min, sin, sqrt } = Math;
const tau = 2 * PI;
export const ink = '#2d1e32';
const cream = '#fff0c8';
const sides = [-1, 1];
const leftLast = [1, -1];
const clamp = n => min(1, max(0, n));
const mix = (a, b, t) => a + (b - a) * t;

// A raised hand leads the body. At impact it stays at the pointer while
// the shoulders follow through. The native canvas uses the last paw anchor.
export function gesture(p) {
  const tap = p.action !== 'wave' && p.action !== 'dance' && !p.climb;
  const lift = max(tap ? p.paw : 0, p.drag);
  const hit = min(lift, max(p.drag, p.attack ?? clamp((p.paw - .39) * 1.92)));
  const wind = lift - hit;
  const aim = hypot(p.aimX || 0, p.aimY || 0);
  const dx = aim > 1 ? p.aimX / aim : p.gazeX;
  const dy = aim > 1 ? p.aimY / aim : p.gazeY * 2.4;
  const lean = (.64 * dx + p.side * .21) * hit - p.side * wind;
  const angle = PI / 2 - .63 * dx - p.facing;
  const yaw = p.facing + .7 * lift * atan2(sin(angle), cos(angle));
  return { hit, wind, aim, dx, dy, lean, yaw, order: p.side < 0 ? leftLast : sides };
}

export function hand(p, g, s, x, y, span) {
  const active = !p.side || p.side === s;
  // Drag decays continuously after release. A withdrawing hand can still
  // animate without pulling the next single-paw contact off target.
  const contact = !p.attack || active;
  const drag = p.drag > .01 ? p.drag : 0;
  const reach = active ? max(p.paw, drag) : drag;
  if (!reach) return { x, y, reach, contact };
  const hit = active ? g.hit : drag;
  const both = !p.side || (!p.attack && drag > 0);
  const radius = min(span, max(16, g.aim));
  const gap = both ? 4 : 0;
  // Project a two-paw grip onto the tangent at the contact point.
  // The cursor coordinates are relative to the pivot above the ground.
  const tx = g.aim > 1 ? radius * g.dx - s * gap * g.dy
    : (span - 2) * s + 2.72 * g.dx;
  const ty = g.aim > 1 ? -18 + radius * g.dy + s * gap * g.dx
    : -13 + 10 * g.dy;
  const wave = p.action === 'wave' || p.action === 'dance';
  const high = -19.4 - p.paw * 2.24 - (wave ? 3.5 * sin(9 * p.time + s) : 0);
  const highX = s * (span - 4.45) + (wave ? 2.8 * cos(9 * p.time + s) : 0);
  return {
    x: mix(x, highX, reach) + hit * (tx - highX),
    y: mix(y, high, reach) + hit * (max(-37, min(.42, ty)) - high),
    reach, contact,
  };
}

export function glaze(c, top, bottom, light, body, shade) {
  const gradient = c.createLinearGradient(-3, top, 2, bottom);
  gradient.addColorStop(0, light);
  gradient.addColorStop(.55, body);
  gradient.addColorStop(1, shade);
  return gradient;
}

export function fill(c, color, width = .9) {
  c.fillStyle = color;
  c.fill();
  if (width) {
    c.lineWidth = width;
    c.stroke();
  }
}

export function oval(c, x, y, w, h, color, width = 0, angle = 0) {
  c.beginPath();
  c.ellipse(x, y, w, h, angle, 0, tau);
  fill(c, color, width);
}

// The original style has a single ink eye. Keep its dark pupil and rim
// when adding a colored iris, with the existing catchlights drawn above.
export function buttonEye(c, p, w, h) {
  const color = p.look?.eyeColor;
  oval(c, 0, 0, w, h, ink);
  if (color) {
    oval(c, 0, 0, .84 * w, .84 * h, color);
    oval(c, .12 * w * p.gazeX, h * (.1 * p.gazeY - .08), .46 * w, .55 * h, ink);
  }
}

export function curve(c, x, y, mx, my, ex, ey, width = .75, color = ink) {
  c.beginPath();
  c.moveTo(x, y);
  c.quadraticCurveTo(mx, my, ex, ey);
  c.strokeStyle = color;
  c.lineWidth = width;
  c.stroke();
  c.strokeStyle = ink;
}

// The cheeks and eyes turn independently around the face. Fade the far
// cheek first, then narrow the far eye as it rounds the silhouette.
export function face(c, p, iris, pet, yaw, radius, color) {
  const turn = cos(yaw), front = sin(yaw);
  const bean = pet === 'moss', rabbit = pet === 'clover';
  const happy = max(p.purr, p.stretch);
  const speak = p.action === 'speak' || p.action === 'yawn';
  const voice = speak ? .55 + .45 * sin(p.time * 14) : 0;
  const lid = clamp(max(p.blink, p.sleep * 1.65, happy * 2.1));
  const breath = sin(p.time * 3);
  const curious = bean ? max(p.action === 'sniff' ? p.stretch * 2 : 0,
    p.sit * max(0, sin(1.46 * p.time)) ** 13) * (1 - p.sleep) : 0;
  c.save();
  c.translate(0, p.gazeY * 1.8 - .55 * happy - .46 * curious);
  for (const s of sides) {
    const a = yaw - s * .48;
    const visible = sin(a);
    if (visible <= .005) continue;
    c.save();
    const profile = s * turn > 0 ? (rabbit ? -.24 : -1.8) : (rabbit ? 1.84 : 1.25);
    c.translate(radius * cos(a) - turn ** 3 * profile, .38 - .6 * visible);
    c.scale(sqrt(visible), 1);
    const blush = clamp(visible * 2);
    oval(c, s * 1.35, 2.58, (1.62 + .46 * happy) * blush, .86, iris ? '#ff8da2' : '#f69987');
    if (iris) {
      for (const offset of [-.4, .4]) {
        const x = s * 1.35 + offset;
        curve(c, x + .16, 2.25, x, 2.6, x - .16, 2.88, .31, '#fff2cf');
      }
    }
    if (bean && !iris) {
      for (let i = 0; i < 2; i++) {
        oval(c, s * (2.02 + .81 * i), 1.25 - .58 * i, .29, .27, '#db8859');
      }
    }
    c.translate(.55 * p.gazeX, -.26 * curious);
    const size = p.look?.eyeSize || 1;
    if (size !== 1) c.scale(size, size);
    if (p.dizzy > .35 && p.dizzy < 1.85) {
      for (const d of sides) curve(c, -1.4, d * 1.4, 0, 0, 1.4, -d * 1.4, .92);
    } else if (lid > .83) {
      curve(c, -1.8, 0, 0, happy > .4 ? -2.25 : 1.68, 1.8, 0, .98);
    } else {
      c.scale(1, 1 - lid);
      if (iris) {
        curve(c, s * 1.45, -1.3, s * 2.6, -1.64, s * 2.72, -2.35, .65);
        c.scale(bean ? 2.17 : 2.39, bean ? 2.55 : 2.82);
        iris(c, p, color);
      } else {
        buttonEye(c, p, bean ? 1.73 : 1.54, 1.92 + .24 * p.paw + .19 * curious);
        if (bean && !p.look?.eyeColor) {
          curve(c, -.87, 1.09, -.28, 1.67, .59, 1.22, .43, '#a96443');
        }
        oval(c, -.44, -.65, bean ? .68 : .54, bean ? .68 : .54, '#fff');
        oval(c, .42, .86, .25, .25, '#f9dad4');
      }
    }
    c.restore();
  }
  const show = clamp((front + .15) * 2.32);
  if (show) {
    c.save();
    c.translate(turn * (radius + (rabbit ? -.43 : 1.04)), 1.9 + .12 * breath);
    c.scale(show, 1);
    if (speak || (p.stretch > .48 && !p.purr)) {
      const open = max(.4, voice, .9 * p.stretch);
      oval(c, 0, .46, 1.08 + .35 * open, 1.76 * open, ink, .48);
      oval(c, -.09, .46 + .77 * open, .78, .59 * open, '#ff98a2');
    } else if (rabbit) {
      const listen = p.action === 'sniff' ? min(1, 3 * p.stretch) : 0;
      const sniff = max(listen, max(0, sin(2.35 * p.time)) ** 6) * sin(23 * p.time) * (1 - p.sleep);
      c.translate(0, .43 * sniff);
      for (const s of sides) oval(c, s * 1.18, .41, 1.53, 1.36, '#fffaf0');
      for (const s of sides) curve(c, 0, .2, .86 * s, 1.75, s * 1.87, .49);
      oval(c, 0, -.24, .97, .64, '#ed8995', .51);
    } else if (curious > .58 && !p.paw) {
      oval(c, 0, .53, .83, .62 + .58 * curious, ink);
      oval(c, -.08, 1.06, .48, .31, '#ff9c93');
    } else if (p.sleep > .44 || (bean && (p.purr > .35 || p.drag || p.sit * breath < -.55)) || (!bean && p.purr < .2 && p.paw < .4)) {
      curve(c, -1.25, 0, 0, 1.54, 1.25, 0, .8);
    } else {
      const gape = 1 + .28 * p.paw + .14 * breath;
      c.scale(1, gape);
      c.beginPath();
      c.moveTo(-1.68, 0);
      c.quadraticCurveTo(0, .29, 1.68, 0);
      c.bezierCurveTo(1.35, 2.53, -1.35, 2.53, -1.68, 0);
      fill(c, ink, .55);
      oval(c, 0, 1.32, .79, .4, '#ff8d91');
    }
    c.restore();
  }
  c.restore();
}

// A separate contact interval lets the body compress before pushing off.
export function hop(p, stance) {
  const cycle = p.stride / tau;
  const u = cycle - Math.floor(cycle);
  const t = clamp((u - stance) / (1 - stance));
  const load = sin(PI * clamp(u / stance)) ** 2 * p.travel + (p.squash || 0);
  const air = 4 * t * (1 - t) * p.travel;
  return { load, air, rise: sin(tau * t) * air, lift: p.lift || 0 };
}

function sprout(c, p, turn, air, load, high) {
  const leaf = color => tint(color, p.look?.earColor, '#b5dc4c');
  const size = p.look?.earSize || 1;
  const swing = sin(p.stride - .7) * p.travel;
  const beat = p.beat || 0;
  const flick = sin(2.5 * p.time) * .09 + .21 * (p.turn || 0) + .1 * beat;
  // The stalk bows on impact. The leaf tips catch up as the body uncoils.
  const settle = load - .43 * sin(p.stride - .47) * p.travel;
  c.save();
  const fold = -high * (p.side || 1 + 2 * min(0, p.supportPaw || 0));
  c.translate(-turn * 1.8 + 3.1 * fold, -12.61);
  c.scale(1, 1 - .12 * p.travel - .12 * p.drag);
  c.rotate(.27 * swing - .52 * turn * p.travel + flick - .62 * p.sleep - .54 * p.curl + .68 * fold);
  const bend = -.32 - turn * (1.21 * air + .91 * (p.push || 0)) - .81 * p.sleep;
  curve(c, 0, .6, .16, -1.4, bend, -3.16, 1.21);
  c.translate(bend, -2.94);
  if (size !== 1) c.scale(size, size);
  for (const s of sides) {
    c.save();
    c.scale(s * (1 - .2 * max(0, turn * s)), 1);
    const flutter = sin(p.stride - 1.35 + .32 * s) * p.travel;
    c.rotate(-.49 - s * .22 + .29 * flutter - .52 * s * flick + .41 * settle - beat * (.21 + s * .06)
      - .25 * (p.jump || 0) + .33 * p.sleep + .18 * p.purr * sin(13 * p.time + s));
    c.beginPath();
    c.moveTo(0, 0);
    c.bezierCurveTo(1.65, -4.08, 6.48, -4.53, 10.55, -.77);
    c.bezierCurveTo(8, 2.61, 3.72, 3.4, 0, 0);
    fill(c, glaze(c, -3.5, 2.6, leaf('#effc89'), leaf('#b5dc4c'), leaf('#71a238')));
    c.beginPath();
    c.moveTo(.79, .17);
    c.quadraticCurveTo(4.18, -1.11, 9.55, -.79);
    c.quadraticCurveTo(5.58, 2.69, .79, .17);
    fill(c, leaf(s < 0 ? '#8cba37' : '#71a238'), 0);
    curve(c, .1, .03, 4.04, -1.55, 7.75, -.8, .52, leaf('#577c2a'));
    curve(c, 4.55, -.79, 5.26, -.43, 5.94, .43, .36, leaf('#577c2a'));
    curve(c, 3, -1.74, 4.4, -2.76, 6.65, -2.11, .58, leaf('#f5ff9d'));
    c.restore();
  }
  c.restore();
}

function daisy(c, x, y) {
  c.save();
  c.translate(x, y);
  for (let i = 0; i < 5; i++) {
    oval(c, 0, -1.81, 1.18, 1.64, '#fffdf0', .36);
    c.rotate(tau / 5);
  }
  oval(c, 0, 0, 1.32, 1.32, '#ffb52c', .48);
  oval(c, -.33, -.33, .46, .39, '#fff9b0');
  c.restore();
}

// Resolve the turn toward the viewer before applying the pointer angle.
// Otherwise a rear-facing animal flips as aim crosses directly overhead.
function gardenGesture(p) {
  const g = gesture(p);
  const side = p.side || p.supportPaw || 0;
  g.lean = (.64 * g.dx + side * .21) * g.hit - side * g.wind;
  const front = atan2(cos(p.facing), sin(p.facing));
  const yaw = p.facing + .7 * (g.hit + g.wind) * (front - .63 * g.dx);
  g.yaw = mix(yaw, p.facing + front, p.climb || 0);
  return g;
}

// Keep spring's shared hand path for the lift, then constrain the wrist to
// the actual shoulder. A second palm slides into place as it joins the hold.
function reachTip(p, g, s, x, y, span, offset = 0, spacing = 4) {
  const weight = supportWeight(p, s);
  const tip = hand(p, g, s, x, y, span);
  const close = !p.side && g.aim > 1 ? 4 - spacing * supportWeight(p, -s) : 0;
  const gripX = s * g.dy * close;
  const gripY = -s * g.dx * close;
  tip.x = mix(x, tip.x + gripX * g.hit, weight);
  tip.y = mix(y, tip.y + (gripY + offset) * g.hit, weight);
  tip.reach *= weight;
  tip.weight = tip.contact ? weight : 0;
  if (p.climb) {
    const phase = pawStep(p.stride + (s > 0 ? PI : 0), p.strideDistance || 24, .55);
    tip.x = mix(x, 11.52 * s, p.climb);
    tip.y = mix(y, -21.52 - .62 * phase.forward, p.climb);
    tip.reach = p.climb;
  }
  return tip;
}

function contact(c, tips) {
  let x = 0, y = 0, count = 0;
  for (const tip of tips) {
    x += tip.x * tip.weight;
    y += tip.y * tip.weight;
    count += tip.weight;
  }
  if (count) c.anchor?.('paw', x / count, y / count, 0);
}

// Contour both sides around one elbow. As the wrist extends, the elbow
// straightens. The rolled palm and cuff are painted in front of the cheek.
function forearm(c, s, rootX, rootY, tip, pelt) {
  const bean = !pelt;
  const span = bean ? 11.75 : 15.7;
  if (tip.reach) {
    [tip.x, tip.y] = limitReach(rootX, rootY, tip.x, tip.y, span);
  }
  const { x, y, reach } = tip;
  const len = hypot(x - rootX, y - rootY);
  tip.angle = atan2(rootX - x, y - rootY);
  if (len < 2.25) return;
  const high = clamp((rootY - y - 3) / 9);
  const side = mix(clamp(.5 + (x - rootX) * .22) * 2 - 1, s, high);
  const bow = min(len * .58, 2.4 + (span - len) * .47);
  const bend = -reach * (bow + (bean ? .12 : .66) * high * len) * side;
  const color = bean ? cream : pelt(fur);
  c.save();
  c.translate(rootX, rootY);
  c.rotate(tip.angle);
  c.beginPath();
  c.moveTo(-2.5, 0);
  c.quadraticCurveTo(bend - 2.97, len * .51, -1.99, len);
  c.lineTo(1.99, len);
  c.quadraticCurveTo(bend + 2.97, len * .51, 2.5, 0);
  c.quadraticCurveTo(0, -3.58, -2.5, 0);
  fill(c, glaze(c, 0, len, bean ? '#e9a960' : pelt(shade), color, bean ? '#fff8d9' : pelt('#fff9ee')), .81);
  c.restore();
}

function palm(c, p, tip, pelt) {
  const { reach, x, y, angle } = tip;
  const bean = !pelt;
  const w = bean ? 3.46 : 2.94 + .55 * reach;
  const h = bean ? 3.19 : 2.54 + .57 * reach;
  if (p.mittens) return mitten(c, p, x, y, h, angle);
  c.save();
  c.translate(x, y);
  c.rotate(angle);
  const top = bean ? '#fffdf0' : pelt('#fffdf0');
  const color = bean ? cream : pelt(fur);
  oval(c, 0, 0, w, h, glaze(c, -h, h, top, color, bean ? '#f8c384' : pelt(shade)), .84);
  if (bean) {
    oval(c, -.7, -1.23, 1.23, .71, '#fffada');
    for (const toe of sides) curve(c, toe * .85, h - .16, toe * .88, h - .68, toe * .64, h - 1.08, .5, '#c58658');
  } else if (reach > .12) {
    oval(c, 0, -.47, 1.58 * reach, 1.17 * reach, '#ff98aa');
    for (let i = -1; i <= 1; i++) oval(c, i * 1.48, 1.64 - .43 * abs(i), .55 * reach, .65 * reach, '#ff98aa');
  } else {
    for (const toe of sides) curve(c, .91 * toe, 2, .88 * toe, 1.43, .64 * toe, .88, .43, '#ae7e78');
  }
  c.restore();
}

function moss(c, p, iris) {
  const g = gardenGesture(p);
  const high = rise(p);
  const { air, load, rise: spring, lift } = hop(p, .24);
  const { sleep, drag, sit, stretch, travel, sprint, purr, curl } = p;
  const yaw = g.yaw + .22 * cos(g.yaw);
  const turn = cos(yaw), front = sin(yaw);
  const sway = sin(p.stride) * travel;
  const tuck = p.jump || 0;
  const sniff = max(0, sin(p.time * 1.46)) ** 13 * sit * (1 - sleep);
  const height = max(.52, 1 + .028 * sin(p.time * 2.7) - .055 * sit - .27 * sleep - .24 * load
    + .094 * spring + .073 * stretch + .04 * drag - .085 * purr - .14 * curl - .045 * g.hit + .19 * high
    + .059 * sniff + .088 * tuck);
  const jump = max((4.64 + 2.27 * sprint) * air, 1.8 * lift, curl * 5);
  const centerX = 1.46 * sway * front + purr * sin(p.time * 9) + 2.86 * g.lean + turn * 1.21 * spring;
  const centerY = -13.1 * height - jump - .92 * g.wind;
  const tilt = p.tilt * .6 + .1 * sway + turn * (.13 * travel - .18 * spring + .13 * (p.push || 0))
    + .045 * sin(p.time * 7) * drag + .13 * g.lean - .15 * sniff;
  c.save();
  c.translate(centerX, centerY);
  c.rotate(tilt);
  c.scale(1 / sqrt(height), height);
  c.anchor?.('head', 0, 0, 12.7);
  sprout(c, p, turn, air, load, high);
  // Overlapping cushions of moss frame the cream face.
  c.beginPath();
  c.moveTo(-13.45, 4.44);
  c.bezierCurveTo(-15.73, 3.1, -15.7, .15, -14, -1.46);
  c.quadraticCurveTo(-14.85, -5.32, -11.52, -7.04);
  c.bezierCurveTo(-11.19, -10.44, -8.78, -11.57, -6.52, -10.76);
  c.bezierCurveTo(-5.8, -13.15, -2.56, -14.25, -.4, -12.46);
  c.bezierCurveTo(1.82, -13.88, 5.05, -13.66, 6.09, -11.21);
  c.quadraticCurveTo(10.46, -11.35, 11.61, -7.43);
  c.bezierCurveTo(14.9, -6.3, 15.67, -4.17, 14.23, -2.12);
  c.quadraticCurveTo(15.94, 1.42, 13.65, 4.42);
  c.quadraticCurveTo(13.9, 8.04, 10.66, 9.14);
  c.quadraticCurveTo(8.56, 12.7, 4.59, 11.98);
  c.quadraticCurveTo(.29, 14, -3.94, 12.35);
  c.quadraticCurveTo(-8.64, 12.56, -10.44, 9.3);
  c.quadraticCurveTo(-13.84, 8.56, -13.45, 4.44);
  const green = iris ? '#9acd51' : '#9ac551';
  const coat = color => tint(color, p.look?.coatColor, green);
  const base = coat(green), shade = coat(iris ? '#68a449' : '#60973f');
  fill(c, glaze(c, -13, 13, coat(iris ? '#ddf87a' : '#dcee79'), base, shade));
  c.beginPath();
  c.moveTo(-13.31, -2);
  c.quadraticCurveTo(-10.18, -1.24, -10.87, 1.7);
  c.quadraticCurveTo(-6.62, 1.57, -6.22, 5.88);
  c.quadraticCurveTo(-1.09, 4.59, 1.38, 7.98);
  c.quadraticCurveTo(9.29, 9.87, 13.11, 4.75);
  c.bezierCurveTo(10.5, 14.57, -14.84, 15.63, -13.31, -2);
  fill(c, glaze(c, 0, 13, base, shade, coat(iris ? '#4b8442' : '#45723e')), 0);
  // Little banks of moss overlap around the opening. Keep the texture
  // attached to the silhouette even while the face rolls out of view.
  c.beginPath();
  c.moveTo(-13.82, .81);
  c.quadraticCurveTo(-12.32, -2.21, -9.75, -1.68);
  c.quadraticCurveTo(-10.41, -5.51, -6.04, -5.83);
  c.quadraticCurveTo(-4.64, -9.07, -1.03, -7.81);
  c.quadraticCurveTo(2.26, -10.32, 5.09, -6.73);
  c.quadraticCurveTo(9.74, -7.54, 10.36, -2.6);
  c.quadraticCurveTo(12.92, -2.14, 13.68, 1.93);
  c.bezierCurveTo(11.32, 13.38, -12.52, 14.85, -13.82, .81);
  fill(c, glaze(c, -8, 10, coat('#b6d958'), base, shade), 0);
  curve(c, -10.26, -7.46, -9.52, -9.81, -6.42, -9.08, 1.13, coat('#eff999'));
  curve(c, -5.35, -9.63, -3.91, -12.13, -1.75, -11.22, .88, coat('#f6ffb7'));
  curve(c, 5.12, -8.39, 8.41, -9.53, 9.11, -6.21, .79, coat('#c4e769'));
  oval(c, 2.38, -10.25, 1.22, .62, coat('#eefe95'), 0, .21);
  // A dew bead catches the light on the edge of the crown.
  const dew = clamp(.63 + .55 * front + .3 * turn);
  if (dew && !iris) {
    oval(c, -9.84, -6.11, 1.31 * dew, 1.52 * dew, coat('#7aa940'), 0, .32);
    oval(c, -9.94, -6.42, 1.11 * dew, 1.25 * dew, '#d4f9c3', 0, .32);
    oval(c, -10.19, -6.91, .46 * dew, .45 * dew, '#fffef7');
  }
  for (const s of sides) {
    oval(c, s * 11.6, -3.11, 1.27, .78, coat('#d8ea83'), 0, .49 * s);
    oval(c, s * 10.03, -4.88, .53, .53, coat('#e9f694'));
    const exposed = clamp(.34 + .97 * (-front - s * turn));
    if (exposed) {
      c.save();
      c.translate(7.24 * s + 1.96 * turn, .11 + s * 2.91);
      c.scale(exposed, exposed);
      curve(c, -2.17, 1.3, -2, -.09, -.38, .1, .89, coat('#739137'));
      curve(c, -.38, .1, .81, -1.69, 2.09, -.52, .89, coat('#739137'));
      oval(c, -1.04, -1.04, .81, .54, coat('#e5f594'), 0, -.4);
      oval(c, 1.56, -2.37, .49, .49, coat('#edfb94'));
      c.restore();
    }
  }

  if (p.outfit) garment(c, p, 0, p.outfit === 3 ? 10.43 : 8.79, 12.88,
    p.outfit === 3 ? 6.36 : 5.24, 0, front);
  const show = min(clamp(.53 + 1.05 * front), (13.23 - 7.17 * abs(turn)) / 10.45);
  if (show) {
    c.save();
    c.translate((7.17 + 3.7 * max(0, -front)) * turn, 1.23 - .6 * high - (p.outfit ? .99 : 0));
    c.scale(show, 1);
    c.beginPath();
    c.moveTo(0, -7.77);
    c.bezierCurveTo(5.35, -8.7, 10.81, -4.57, 10.41, .49);
    c.bezierCurveTo(10.92, 10.28, -10.95, 10.51, -10.44, .35);
    c.bezierCurveTo(-10.87, -4.28, -5.58, -8.7, 0, -7.77);
    fill(c, glaze(c, -8, 8, '#fffae1', '#fff2cb', '#ffce95'), 0);
    // A warm recessed rim under the leafy hood.
    c.beginPath();
    c.moveTo(-10.41, .22);
    c.bezierCurveTo(-10.74, -4.26, -5.38, -8.6, 0, -7.77);
    c.bezierCurveTo(5.35, -8.7, 10.8, -4.58, 10.41, .49);
    c.bezierCurveTo(9.07, -8.65, -8.16, -7.65, -10.41, .22);
    fill(c, '#fad399', 0);
    c.restore();
    c.save();
    c.translate(0, .89 - .73 * high - (p.outfit ? .99 : 0));
    face(c, p, iris, 'moss', yaw, 9.11, '#80c640');
    c.restore();
  }
  if (iris && front > -.72) {
    c.save();
    c.translate(-6.45 + turn * 4.66, -6.51);
    c.rotate(.17 * sway + .12 * sin(p.time * 2.72));
    const size = clamp((front + .72) * 2);
    c.scale(size, sqrt(size));
    daisy(c, 0, 0);
    c.restore();
  }
  c.restore();
  const tips = [];
  for (const s of g.order) {
    const home = 6.18 * s * (.22 + .78 * front) + (8.74 - 3.32 * front) * turn;
    const u = (mix(home, 14.4 * s, stretch * .81) + s * (1.14 * purr + 2.56 * air
      + 1.81 * tuck + 1.38 * load) - turn * (.91 * spring + 2.26 * air)) / sqrt(height);
    const v = (9.58 - 8.98 * stretch - 3.43 * air - 2.61 * tuck + 1.08 * s * sway
      - 2.24 * purr - 1.26 * sniff - 2.21 * high) * height;
    const px = centerX + cos(tilt) * u - sin(tilt) * v;
    const py = min(-2.63, centerY + sin(tilt) * u + cos(tilt) * v);
    // Draw the soft inner edges together as the sprout bends clear.
    const tip = reachTip(p, g, s, px, py, 21.58, 0, 3.22 - 1.04 * high);
    tip.y = min(tip.y, -1.41);
    const visible = max(tip.reach, clamp((.31 + front - .71 * turn * s) * 1.79));
    tips.push(tip);
    if (visible <= .08) continue;
    c.save();
    c.globalAlpha = clamp(1.7 * visible);
    if (tip.reach > .01) {
      // The little arms grow out from under the hood. Slide along its
      // elliptical rim, just inside the leafy edge, as the wrist rises.
      const dx = tip.x - centerX, dy = tip.y - centerY;
      const rim = 1 / max(1, hypot(dx * sqrt(height) / 11.9, dy / (11.3 * height)));
      const wrap = .82 * high * (1 - abs(g.dx));
      const shoulderX = mix(dx * rim, 7.62 * s, wrap);
      const shoulderY = mix(dy * rim, -6.03 * height, wrap);
      forearm(c, s, centerX + shoulderX, centerY + shoulderY, tip);
      palm(c, p, tip);
    } else {
      c.translate(px, py);
      const h = (3.19 - .61 * load) * sqrt(visible);
      c.anchor?.('foot', 0, h, visible * clamp(1 + .52 * (py + h)) * (1 - max(tuck, high, air)));
      oval(c, -.53, -.5, 3.68 * visible, h, '#3d622e52', 0, tilt);
      if (p.mittens) mitten(c, p, 0, 0, h, tilt + .17 * s);
      else {
        oval(c, 0, 0, (3.46 + .48 * load) * visible, h,
          glaze(c, -3, 3, '#fffdf0', cream, '#f8c384'), .81, tilt);
        oval(c, -.7, -1.23, 1.23 * visible, .71, '#fffada');
        curve(c, s * .78, h - .36, s * .82, h - .87, s * .65, h - 1.26, .43, '#ce925e');
      }
    }
    c.restore();
  }
  if (g.hit && !p.side) {
    // The bottom of the bean supports it when both hands leave the floor.
    c.anchor?.('foot', centerX, 0, g.hit * clamp(1 - jump - tuck));
  }
  contact(c, tips);
}

const fur = '#fff5e9';
const shade = '#efd8d0';

function ear(c, p, s, turn, depth, air, load) {
  const size = p.look?.earSize || 1;
  const outside = color => tint(color, p.look?.earColor || p.look?.coatColor, fur);
  const inside = color => tint(color, p.look?.earColor, fur);
  const listen = (p.action === 'sniff' ? 2.5 * p.stretch : .29 * p.sit)
    * (1 - p.sleep) * max(0, sin(3.32 * p.time + .54 * s));
  const twitch = max(0, sin(1.97 * p.time + 1.76 * s)) ** 24 + .47 * (p.beat || 0);
  const lag = sin(p.stride - .93 + s * .25) * p.travel;
  const sweep = turn * (.63 * air + .27 * p.travel + .31 * p.sleep + .23 * (p.push || 0));
  const droop = .19 + .25 * twitch + .29 * listen + .41 * load + 1.02 * p.sleep + .84 * p.curl + .25 * (p.jump || 0);
  const bend = -1.16 * s * twitch - 1.43 * listen - turn * (2.5 * air + 1.93 * lag)
    - 2.4 * (p.turn || 0) + 1.3 * s * p.sleep;
  c.save();
  c.translate(s * (2.47 + 1.54 * abs(depth)) - .86 * turn, -5.43);
  if (size !== 1) c.scale(size, size);
  c.rotate(s * droop - sweep - .06 * sin(p.time * 3 + s) - .15 * lag);
  c.scale(1 - .11 * max(0, s * turn), 1 - .14 * air - .15 * p.curl - .07 * p.drag - .04 * (p.lift || 0));
  c.beginPath();
  c.moveTo(-2.71, .31);
  c.bezierCurveTo(-5.2, -7.97, bend - 2.84, -15.59, bend + .21, -15.59);
  c.bezierCurveTo(bend + 3.49, -15.59, 4.38, -6.26, 2.54, .31);
  c.closePath();
  fill(c, glaze(c, -15, 0, outside('#fffefb'), outside(s * turn > .5 ? shade : fur), outside('#e6c3bc')));
  if (depth > -.48) {
    const w = clamp(depth + .48), top = .87 * bend;
    c.beginPath();
    c.moveTo(-1.42 * w, -.73);
    c.bezierCurveTo(-3.23 * w, -7.82, top - 1.31 * w, -13.67, top, -13.67);
    c.bezierCurveTo(top + 1.77 * w, -13.67, 2.29 * w, -6, 1.14 * w, -.73);
    fill(c, glaze(c, -13.67, -.73, inside('#ef859d'), inside('#ffa5ab'), inside('#ffd2bd')), 0);
    curve(c, .58 * top - .93, -9.01, .81 * top - .66, -11.22, top, -11.98, .55 * w, inside('#ffdfca'));
  }
  c.restore();
}

function bow(c, x, y, angle) {
  c.save();
  c.translate(x, y);
  c.rotate(angle);
  for (const s of sides) {
    c.save();
    c.scale(s, 1);
    c.beginPath();
    c.moveTo(.36, -.72);
    c.bezierCurveTo(5.2, -6.78, 6.73, 4.33, .36, .68);
    fill(c, '#fa6592', .69);
    curve(c, 2.49, -1.35, 3.27, -2.14, 3.61, -1.25, .51, '#ffbfcd');
    c.restore();
  }
  oval(c, 0, 0, 1.41, 1.39, '#ed497d', .57);
  c.restore();
}

function clover(c, p, iris) {
  const g = gardenGesture(p);
  const climb = p.climb || 0;
  const pelt = color => tint(color, p.look?.coatColor, fur);
  const { time, travel, sprint, sleep, stretch, sit, curl, drag } = p;
  const stance = .39 - .11 * sprint;
  const high = rise(p);
  const { air, load, rise: spring, lift } = hop(p, stance);
  const jump = p.jump || 0;
  const distance = p.strideDistance || 24 * (1 + sprint);
  const turn = cos(g.yaw), depth = sin(g.yaw);
  const yaw = g.yaw + .18 * turn;
  const bounce = (3.87 + sprint * 1.92) * air * (1 - climb);
  const hopY = bounce + 1.42 * lift + 3.41 * curl;
  const sway = sin(p.stride) * travel;
  const breath = .37 * sin(3.33 * time);
  const tuck = max(curl, sleep);
  const long = 1 - .44 * sit + .54 * air - .24 * curl;
  const hip = -4.52 * long * turn;
  const chest = 2.18 * turn * long + 3.77 * g.lean;
  const headX = turn * (5.22 * long + 2 * stretch + 1.24 * (p.push || 0))
    + .64 * p.gazeX + 1.44 * sway * depth + 3.12 * g.lean;
  const headY = -20.89 - breath + 2.91 * load + 9.72 * sleep + 4.94 * curl
    + 3.44 * stretch - 1.15 * spring - .63 * drag + .62 * p.gazeY + 1.47 * p.purr
    + 1.04 * g.hit - .82 * g.wind - 1.84 * high;
  const bodyY = -9.73 + 1.33 * load + 1.72 * tuck + .74 * sit + 1.49 * spring;
  c.translate(0, -hopY);

  const tail = () => {
    const x = hip - turn * 6.82;
    const y = bodyY - 1.21 + 3.85 * max(0, -depth) + .84 * sin(4.83 * time) - 1.8 * sway;
    oval(c, x, y, 3.93, 3.77, glaze(c, y - 4, y + 4, '#ffffff', pelt(fur), pelt(shade)), .87);
    curve(c, x - 2.16, y + .17, x - .53, y + 2.53, x + 1.39, y + 1.49, .95, pelt(shade));
  };
  if (depth >= -.14) tail();
  const coat = glaze(c, bodyY - 7, bodyY + 7, pelt(fur), pelt('#f6e0d8'), pelt('#dcafa6'));
  oval(c, .63 * hip, bodyY, 8.26 + 1.19 * abs(turn) * long, 8.07, coat, .92);
  const breastY = bodyY - .46 - 2.49 * high;
  oval(c, chest, breastY, 6.57, 7.96 + 2.16 * high,
    glaze(c, breastY - 7, bodyY + 7, pelt(shade), pelt('#fffdf5'), pelt(fur)));
  if (depth > 0) {
    c.save();
    c.translate(chest, breastY);
    c.scale(depth, 1);
    c.beginPath();
    c.moveTo(-5.56, -3.64);
    c.quadraticCurveTo(-5.63, -.48, -3.17, .04);
    c.quadraticCurveTo(-1.89, 3.16, .14, 2.32);
    c.quadraticCurveTo(3.16, 2.21, 3.35, -.44);
    c.quadraticCurveTo(5.37, -.85, 5.41, -4.66);
    fill(c, pelt('#fffdf7'), 0);
    c.restore();
  }
  // Forefeet land first. The rear pair stays planted through the push
  // and sweeps back under the haunches just before the next touchdown.
  for (const s of turn < 0 ? sides : leftLast) {
    const far = clamp(s * turn);
    const step = pawStep(p.stride - .38 + .13 * s, distance, stance);
    const haunch = hip + s * (1.33 + 4.91 * abs(depth)) + .92 * turn;
    let heel = haunch + turn * (1.15 + step.forward * travel - 1.55 * air + 1.52 * sit - jump * 2.4);
    const swing = step.lift * travel;
    let y = -2.48 - 2.6 * swing - 1.85 * curl - 1.34 * lift - .96 * far - 1.56 * jump
      + bounce * (1 - clamp(3.7 * swing)) + .21 * depth * step.forward * travel;
    if (climb) {
      const wall = pawStep(p.stride + (s < 0 ? PI : 0), distance, .55);
      heel = mix(heel, 6.1 * s, climb);
      y = mix(y, -5.61 - .62 * wall.forward, climb);
    }
    if (p.plant) [heel, y] = contactPoint(p, 0, s, heel, y, max(step.lift, air), 1, false);
    const joint = bodyY + 2.2 + .42 * spring;
    const shin = hypot(heel - haunch, y - joint);
    if (shin > 4) oval(c, (haunch + heel) / 2, (joint + y) / 2, shin * .59, 2.48, coat, .73, atan2(y - joint, heel - haunch));
    oval(c, haunch, joint, 4.33, 5.57 - .63 * load, coat, .83, .35 * turn);
    const heelRoll = -.18 * s * depth + turn * (.52 * step.roll * travel + .32 * jump);
    c.anchor?.('foot', heel, y + 2.47, clamp(1 - 4 * swing - jump - curl - lift));
    c.save();
    c.translate(heel, y);
    c.rotate(heelRoll);
    oval(c, 0, 0, 3.48 + 1.04 * abs(turn), 2.47, pelt(far > .5 ? shade : fur), .84);
    curve(c, s * 1.65, 1.73, s * 1.57, .99, s * 1.21, .7, .44, '#ae7e78');
    c.restore();
  }

  if (p.outfit) garment(c, p, .45 * (hip + chest), breastY, 8.23 + 1.25 * abs(turn), 8.34 + 1.14 * high, .13 * g.lean, depth);
  const pads = [], tips = [];
  for (const s of g.order) {
    const active = (drag > .01 || (p.paw > .01 && (!p.side || p.side === s))) && supportWeight(p, s) > .01;
    const visible = max(clamp((depth + .53) * 3.6), active ? max(p.paw, drag) : 0);
    const base = s * (1.55 + 2.62 * abs(depth)) + 4.75 * turn;
    const step = pawStep(p.stride + .32 - .16 * s, distance, stance - .04);
    const swing = step.lift * travel;
    let x = base + turn * (3.23 * air + step.forward * travel + 4.03 * stretch + 1.8 * jump);
    let y = -2.58 - 2.82 * swing - 1.64 * lift - 3.18 * curl - 2.1 * jump
      - 1.63 * p.purr + bounce * (1 - clamp(3.7 * swing)) + .21 * depth * step.forward * travel;
    if (p.plant) [x, y] = contactPoint(p, 1, s, x, y, max(step.lift, air), 1, active || high > 0);
    x = mix(x, chest + 4.15 * s, high);
    y = mix(y, breastY + 4.4, high);
    const tip = reachTip(p, g, s, x, y, 21.18, hopY);
    tips.push(tip);
    if (!visible) continue;
    c.save();
    c.globalAlpha = visible;
    const across = max(-1, min(1, (tip.x - chest) / 8));
    const cheek = mix(across, s, clamp((-tip.y - 16) / 15) * (1 - abs(g.dx) * g.hit));
    const shoulder = mix(3.53 * s, (4.99 + 1.21 * high) * cheek, tip.reach);
    forearm(c, s, chest + shoulder, breastY - 1.27 - 4.47 * high * tip.reach, tip, pelt);
    if (tip.reach > .01) pads.push(tip);
    else palm(c, p, tip, pelt);
    if (!active) c.anchor?.('foot', x, y + 2.54, visible * clamp(1 - 4 * swing - jump - curl - lift - high));
    c.restore();
  }
  contact(c, tips);
  if (depth < -.14) tail();

  c.save();
  c.translate(headX, headY);
  c.rotate(p.tilt * .78 - .19 * turn * spring + .21 * sleep + .12 * drag * sin(time * 5.5)
    + .13 * g.lean + .11 * p.purr * sin(9.2 * time));
  for (const s of turn < 0 ? sides : leftLast) ear(c, p, s, turn, depth, air, load);
  c.scale(1 + .06 * load + .06 * sleep, 1 - .07 * load - .1 * sleep);
  c.anchor?.('head', 0, 0, 9.6);
  c.beginPath();
  c.moveTo(0, -9.49);
  c.bezierCurveTo(6.54, -9.49, 10.4, -5.63, 10.62, .59);
  c.bezierCurveTo(12.31, 4.31, 9.31, 8.12, 5.18, 8.51);
  c.quadraticCurveTo(-.11, 10.38, -5.12, 8.51);
  c.bezierCurveTo(-9.14, 8.24, -12.31, 4.29, -10.62, .59);
  c.bezierCurveTo(-10.4, -5.63, -6.54, -9.49, 0, -9.49);
  fill(c, glaze(c, -10, 10, pelt('#fffef8'), pelt(fur), pelt('#f6ded3')));
  c.beginPath();
  c.moveTo(-9.74, 2.58);
  c.bezierCurveTo(-7.55, 10.61, 6.67, 10.74, 9.5, 3.44);
  c.quadraticCurveTo(-.59, 10.13, -9.74, 2.58);
  fill(c, pelt(shade), 0);
  curve(c, -6.92, -5.31, -5.24, -7.17, -2.94, -7.26, 1.04, pelt('#ffffff'));
  if (iris) bow(c, 4.92 + .98 * turn, -8.58, .17 + .16 * sway + .22 * turn);
  c.translate(0, 2.04);
  face(c, p, iris, 'clover', yaw, 8.67, '#ef6895');
  c.restore();
  for (const pad of pads) palm(c, p, pad, pelt);
}

export function drawSpring(c, p, iris, pet) {
  c.save();
  c.strokeStyle = ink;
  c.lineJoin = c.lineCap = 'round';
  if (pet === 'moss') moss(c, p, iris);
  else clover(c, p, iris);
  c.restore();
}
