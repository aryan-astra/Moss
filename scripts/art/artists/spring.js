import { pawStep } from './gait.js';
import { contactPoint } from './footing.js';
import { tint } from './look.js';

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
function face(c, p, iris, pet, yaw, radius, color) {
  const turn = cos(yaw), front = sin(yaw);
  const bean = pet === 'moss', rabbit = pet === 'clover';
  const happy = max(p.purr, p.stretch);
  const speak = p.action === 'speak' || p.action === 'yawn';
  const voice = speak ? .55 + .45 * sin(p.time * 14) : 0;
  const lid = clamp(max(p.blink, p.sleep * 1.65, happy * 2.1));
  const breath = sin(p.time * 3);
  c.save();
  c.translate(0, p.gazeY * 1.8 - .55 * happy);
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
    c.translate(.55 * p.gazeX, 0);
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
        buttonEye(c, p, 1.54, 1.92 + .24 * p.paw);
        oval(c, -.44, -.65, .54, .54, '#fff');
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
      const sniff = max(0, sin(2.35 * p.time)) ** 6 * sin(22 * p.time) * (1 - p.sleep);
      c.translate(0, .31 * sniff);
      for (const s of sides) curve(c, 0, .2, .86 * s, 1.75, s * 1.87, .49);
      oval(c, 0, -.24, .97, .64, '#ed8995', .51);
    } else if (p.sleep > .44 || (!bean && p.purr < .2 && p.paw < .4)) {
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

function sprout(c, p, turn, air, load) {
  const leaf = color => tint(color, p.look?.earColor, '#b5dc4c');
  const size = p.look?.earSize || 1;
  const swing = sin(p.stride - .7) * p.travel;
  const flick = sin(2.5 * p.time) * .1 + .21 * (p.turn || 0);
  c.save();
  c.translate(-turn * 1.8, -12.61);
  c.scale(1, 1 - .12 * p.travel - .12 * p.drag);
  c.rotate(.27 * swing - .52 * turn * p.travel + flick - .62 * p.sleep - .54 * p.curl);
  const bend = -.32 - turn * (1.21 * air + .91 * (p.push || 0)) - .81 * p.sleep;
  curve(c, 0, .6, .16, -1.4, bend, -3.16, 1.21);
  c.translate(bend, -2.94);
  if (size !== 1) c.scale(size, size);
  for (const s of sides) {
    c.save();
    c.scale(s * (1 - .2 * max(0, turn * s)), 1);
    const flutter = sin(p.stride - 1.35 + .32 * s) * p.travel;
    c.rotate(-.49 - s * .22 + .29 * flutter - .52 * s * flick + .34 * load
      - .25 * (p.jump || 0) + .33 * p.sleep + .18 * p.purr * sin(13 * p.time + s));
    c.beginPath();
    c.moveTo(0, 0);
    c.bezierCurveTo(1.65, -4.08, 6.48, -4.53, 10.55, -.77);
    c.bezierCurveTo(8, 2.61, 3.72, 3.4, 0, 0);
    fill(c, glaze(c, -3.5, 2.6, leaf('#effc89'), leaf('#b5dc4c'), leaf('#71a238')));
    curve(c, .1, .03, 4.04, -1.55, 7.75, -.8, .58, leaf('#688d31'));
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

// Bend from the shoulder into a rounded palm. The underside rolls into
// view near the top of the swing and stays visible during a two-hand drag.
function forearm(c, s, rootX, rootY, tip, pelt, pads) {
  const { x, y, reach, contact } = tip;
  const len = hypot(x - rootX, y - rootY);
  const high = clamp((rootY - y - 4) / 10);
  const side = max(-1, min(1, (x - rootX) * .42 + .81 * s));
  const bend = -reach * min(5.6 + high * 9, len * .68) * mix(side, s, high);
  const bean = !pelt;
  const color = bean ? cream : pelt(fur);
  c.save();
  c.translate(rootX, rootY);
  const angle = atan2(rootX - x, y - rootY);
  c.rotate(angle);
  if (len > 2.7) {
    c.beginPath();
    c.moveTo(-2.58, 0);
    c.quadraticCurveTo(bend - 3.2, len * .53, -2.18, len);
    c.lineTo(2.18, len);
    c.quadraticCurveTo(bend + 3.2, len * .53, 2.58, 0);
    if (bean) c.quadraticCurveTo(0, -3.61, -2.58, 0);
    fill(c, glaze(c, 0, len, bean ? color : pelt(shade), color, bean ? '#fff9ee' : pelt('#fff9ee')), .81);
  }
  c.translate(0, len);
  if (contact) c.anchor?.('paw', 0, 0, 0);
  if (pads && reach > .01) pads.push({ x, y, reach, angle });
  else palm(c, reach, pelt);
  c.restore();
}

function palm(c, reach, pelt) {
  const bean = !pelt;
  const color = bean ? cream : pelt(fur);
  const w = bean ? 3.46 : 2.94 + .55 * reach;
  const h = bean ? 3.19 : 2.54 + .57 * reach;
  const top = bean ? '#fffdf0' : pelt('#fffdf0');
  oval(c, 0, 0, w, h, glaze(c, -h, h, top, color, bean ? '#f8c384' : pelt(shade)), .84);
  if (bean) {
    oval(c, -.7, -1.23, 1.23, .71, '#fffada');
    if (reach) {
      for (const toe of sides) curve(c, toe * .85, h - .16, toe * .88, h - .68, toe * .64, h - 1.08, .52 * reach, '#c58658');
    }
  } else if (reach > .12) {
    oval(c, 0, -.47, 1.58 * reach, 1.17 * reach, '#ff98aa');
    for (let i = -1; i <= 1; i++) oval(c, i * 1.48, 1.64 - .43 * abs(i), .55 * reach, .65 * reach, '#ff98aa');
  } else {
    for (const toe of sides) curve(c, .91 * toe, 2, .88 * toe, 1.43, .64 * toe, .88, .43, '#ae7e78');
  }
}

function moss(c, p, iris) {
  const g = gesture(p);
  const { air, load, rise, lift } = hop(p, .24);
  const { sleep, drag, sit, stretch, travel, sprint, purr, curl } = p;
  const yaw = g.yaw + .22 * cos(g.yaw);
  const turn = cos(yaw), front = sin(yaw);
  const sway = sin(p.stride) * travel;
  const tuck = p.jump || 0;
  const sniff = max(0, sin(p.time * 1.46)) ** 13 * sit * (1 - sleep);
  const height = max(.52, 1 + .028 * sin(p.time * 2.7) - .055 * sit - .27 * sleep - .24 * load
    + .094 * rise + .073 * stretch + .083 * drag - .085 * purr - .14 * curl - .072 * g.hit
    + .059 * sniff + .088 * tuck);
  const jump = max((4.64 + 2.27 * sprint) * air, 1.8 * lift, curl * 5);
  const centerX = 1.46 * sway * front + purr * sin(p.time * 9) + 1.71 * g.lean + turn * 1.21 * rise;
  const centerY = -13.1 * height - jump - .92 * g.wind;
  const tilt = p.tilt * .6 + .1 * sway + turn * (.13 * travel - .18 * rise + .13 * (p.push || 0))
    + .12 * sin(p.time * 7) * drag + .11 * g.lean - .15 * sniff;
  c.save();
  c.translate(centerX, centerY);
  c.rotate(tilt);
  c.scale(1 / sqrt(height), height);
  c.anchor?.('head', 0, 0, 12.7);
  sprout(c, p, turn, air, load);
  // Overlapping cushions of moss frame the cream face.
  c.beginPath();
  c.moveTo(-13.45, 4.44);
  c.quadraticCurveTo(-15.74, 1.6, -14, -1.46);
  c.quadraticCurveTo(-14.85, -5.32, -11.52, -7.04);
  c.quadraticCurveTo(-10.52, -10.96, -6.52, -10.76);
  c.quadraticCurveTo(-3.95, -13.86, -.4, -12.46);
  c.quadraticCurveTo(3.08, -14.04, 6.09, -11.21);
  c.quadraticCurveTo(10.46, -11.35, 11.61, -7.43);
  c.quadraticCurveTo(14.9, -5.68, 14.23, -2.12);
  c.quadraticCurveTo(15.94, 1.42, 13.65, 4.42);
  c.quadraticCurveTo(13.9, 8.04, 10.66, 9.14);
  c.quadraticCurveTo(8.56, 12.7, 4.59, 11.98);
  c.quadraticCurveTo(.29, 14, -3.94, 12.35);
  c.quadraticCurveTo(-8.64, 12.56, -10.44, 9.3);
  c.quadraticCurveTo(-13.84, 8.56, -13.45, 4.44);
  const green = iris ? '#9acd51' : '#a6bd4c';
  const coat = color => tint(color, p.look?.coatColor, green);
  const base = coat(green), shade = coat(iris ? '#68a449' : '#809639');
  fill(c, glaze(c, -13, 13, coat(iris ? '#ddf87a' : '#d9ec71'), base, shade));
  c.beginPath();
  c.moveTo(-13.31, -2);
  c.quadraticCurveTo(-10.18, -1.24, -10.87, 1.7);
  c.quadraticCurveTo(-6.62, 1.57, -6.22, 5.88);
  c.quadraticCurveTo(-1.09, 4.59, 1.38, 7.98);
  c.quadraticCurveTo(9.29, 9.87, 13.11, 4.75);
  c.bezierCurveTo(10.5, 14.57, -14.84, 15.63, -13.31, -2);
  fill(c, glaze(c, 0, 13, base, shade, coat(iris ? '#4b8442' : '#647734')), 0);
  curve(c, -8.68, -7.54, -7.71, -9.09, -5.42, -8.35, .94, coat('#d7e977'));
  curve(c, -5.42, -8.35, -4.16, -11.17, -1.05, -10.2, 1, coat('#d7e977'));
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

  const show = min(clamp(.53 + 1.05 * front), (13.23 - 7.17 * abs(turn)) / 10.45);
  if (show) {
    c.save();
    c.translate((7.17 + 3.7 * max(0, -front)) * turn, 1.61);
    c.scale(show, 1);
    c.beginPath();
    c.moveTo(0, -7.77);
    c.bezierCurveTo(5.35, -8.7, 10.81, -4.57, 10.41, .49);
    c.bezierCurveTo(10.92, 10.28, -10.95, 10.51, -10.44, .35);
    c.bezierCurveTo(-10.87, -4.28, -5.58, -8.7, 0, -7.77);
    fill(c, glaze(c, -8, 8, '#fffbe0', cream, '#ffd89c'), 0);
    c.restore();
    c.save();
    c.translate(0, 1.18);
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
  for (const s of g.order) {
    const home = 6.18 * s * (.22 + .78 * front) + (8.74 - 3.32 * front) * turn;
    const u = (mix(home, 14.4 * s, stretch * .81) + s * (1.14 * purr + 2.56 * air
      + 1.81 * tuck + 1.38 * load) - turn * (.91 * rise + 2.26 * air)) / sqrt(height);
    const v = (9.58 - 8.98 * stretch - 3.43 * air - 2.61 * tuck + 1.08 * s * sway
      - 2.24 * purr - 1.26 * sniff) * height;
    const px = centerX + cos(tilt) * u - sin(tilt) * v;
    const py = min(-2.63, centerY + sin(tilt) * u + cos(tilt) * v);
    const tip = hand(p, g, s, px, py, 20.42);
    // Keep a downward press tucked against the lower rim.
    tip.y = min(tip.y, -.94);
    const { reach } = tip;
    const visible = max(reach, clamp((.31 + front - .71 * turn * s) * 1.79));
    if (visible <= .08) {
      if (!p.attack) c.anchor?.('paw', px, py, 0);
      continue;
    }
    c.save();
    c.globalAlpha = clamp(1.7 * visible);
    if (reach > .05) {
      // The bean's tiny hands emerge from its mossy rim, even if the
      // pointer crosses behind it during a held press.
      const dx = tip.x - centerX, dy = tip.y - centerY;
      const rim = min(1, 11.62 / max(1, hypot(dx, dy)));
      forearm(c, s, centerX + dx * rim, centerY + dy * rim, tip);
    } else {
      if (!p.attack) c.anchor?.('paw', px, py, 0);
      c.translate(px, py);
      const h = (3.19 - .61 * load) * sqrt(visible);
      c.anchor?.('foot', 0, h, visible * clamp(1 + .52 * (py + h)) * (1 - tuck));
      oval(c, 0, 0, (3.46 + .48 * load) * visible, h,
        glaze(c, -3, 3, '#fffdf0', cream, '#f8c384'), .81, tilt);
      oval(c, -.7, -1.23, 1.23 * visible, .71, '#fffada');
    }
    c.restore();
  }
}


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

// The two sides of each taper share a moving elbow and wrist. Drawing
// in shoulder-to-pad coordinates keeps the suckers on the bending arm.
function tentacle(c, x, y, tx, ty, bend, color, pads, reach, paint, width) {
  const dx = tx - x, dy = ty - y;
  const len = hypot(dx, dy);
  c.save();
  c.translate(x, y);
  c.rotate(atan2(-dx, dy));
  if (width !== 1) c.scale(width, 1);
  const elbow = len * .36, wrist = len * .88;
  c.beginPath();
  c.moveTo(-3.72, 0);
  c.bezierCurveTo(bend - 4.82, elbow, bend * .73 - 3.13, wrist, -2.44, len);
  c.bezierCurveTo(-2.04, len + 3.41, 2.04, len + 3.41, 2.44, len);
  c.bezierCurveTo(bend * .73 + 3.19, wrist, bend + 4.66, elbow, 3.72, 0);
  c.quadraticCurveTo(.1, -4.51 + 1.28 * reach, -3.72, 0);
  fill(c, glaze(c, 0, len + 2, paint('#8152b0'), paint(color), paint('#dea1fb')), .83);
  if (pads) {
    oval(c, 0, len, 1.19 + .55 * reach, .92 + .45 * reach, '#ffccde');
    oval(c, 0, len - .12, .58 + .26 * reach, .43 + .22 * reach, '#ed9ec8');
    oval(c, .36 * bend, len - 2.9, .86, .67, '#ffe2e2');
    if (len > 8) oval(c, .54 * bend, len - 5.31, .57, .42, '#ffe2e2');
  }
  c.restore();
}

const shoulders = [3, 8.2, 5.64, 1.93];
const armSpan = [6.88, 15.26, 10.45, 3.72];

function inky(c, p, iris) {
  const g = gesture(p);
  const { stride, travel, time, sprint, drag, sleep, curl, stretch, purr } = p;
  const grip = p.climb || 0, lift = p.lift || 0, jump = p.jump || 0;
  const wave = sin(stride) * travel, pulse = sin(2 * stride - .7) * travel;
  const breath = sin(2.52 * time);
  const idle = p.sit * (1 - sleep) * max(0, sin(1.26 * time)) ** 9;
  // The mantle leads the change of heading. The skirt keeps paddling
  // through the turn and the tips of the outer arms trail behind.
  const yaw = g.yaw + .25 * cos(g.yaw) - .07 * p.gazeX;
  const turn = cos(yaw), depth = sin(yaw);
  const x = 1.68 * wave + turn * (2.21 + 1.2 * (p.push || 0)) + 1.54 * drag * sin(time * 6) + 1.76 * g.lean;
  const y = -20.6 - 1.38 * pulse - .65 * breath + 7.12 * sleep + 1.42 * p.sit - 1.29 * idle
    - 1.69 * stretch - 1.92 * lift + 1.09 * purr + 1.85 * curl + 1.61 * g.hit - 1.47 * g.wind;
  const violet = iris ? '#c990ff' : '#bc92df';
  const coat = color => tint(color, p.look?.coatColor, violet);
  const feeler = p.look?.earColor ? color => tint(color, p.look.earColor, '#9465ba') : coat;
  const tips = [];
  // Each pair lags the preceding pair by a quarter beat. At a wall,
  // adjacent pads alternate between a long hold and a short recovery.
  for (let pair = 0; pair < 4; pair++) {
    for (const s of g.order) {
      const phase = stride + pair * PI / 2 + (s < 0 ? PI : 0);
      const ripple = sin(time * 2.84 + pair * 1.18 + s) * (1 - .63 * sleep);
      const paddle = sin(phase) * travel;
      const stroke = pawStep(phase, p.strideDistance || 24 * (1 + sprint), .41);
      const pad = pair > 1;
      const raised = pair === 2 && !grip && (drag > .01 || (p.paw > .01 && (!p.side || p.side === s)));
      const gripWeight = (pair === 1 || pair === 2) ? grip * clamp(.75 + sin(phase) * .95) : 0;
      let shoulder = x + s * shoulders[pair];
      let joint = y + 7.71 - 3 * sleep;
      // Customize the two outer feelers. The other six arms keep their
      // original reach so a size change never shifts the planted pads.
      const size = pair === 1 ? p.look?.earSize || 1 : 1;
      const across = armSpan[pair] + (armSpan[pair] - shoulders[pair]) * (size - 1);
      const push = stroke.forward * travel * .73;
      let tx = s * (across * (1 - .25 * curl - .14 * drag - .18 * jump + .12 * sleep)
        + .91 * ripple + 2.44 * stretch + .84 * pulse) + turn * push
        + drag * 2 * sin(time * 6 - 1.3) - (p.turn || 0) * (3.5 - .65 * pair);
      let ty = -9.73 + 2.39 * pair - stroke.lift * travel * 4.86 - .41 * ripple
        - 3.06 * curl - 2.47 * lift + 1.2 * drag - 1.95 * purr - 2 * jump
        - (pair === 1 ? idle * (s < 0 ? 2.45 : 8.72) : 0);
      ty = min(-2.37, ty + .37 * depth * push);
      if (pad && p.plant) [tx, ty] = contactPoint(p, pair, s, tx, ty, stroke.lift);
      tx = mix(tx, 16.21 * s, gripWeight);
      ty = mix(ty, -23.65 - cos(phase) * 6.26, gripWeight);
      const tip = raised ? hand(p, g, s, tx, ty, 22.04) : null;
      const reach = tip ? tip.reach : 0;
      if (tip) ({ x: tx, y: ty } = tip);
      const curlSide = mix(s, max(-1, min(1, (tx - x) / 8)), clamp(abs(tx - x) / 13));
      shoulder = mix(shoulder, x + 8.13 * curlSide, reach);
      joint = mix(joint, y + 9.37, reach);
      const up = clamp((joint - ty - 3) / 11);
      const arc = min(7.7 + 4.81 * up + 1.36 * ripple, .88 * hypot(tx - shoulder, ty - joint));
      const bend = mix(s * mix(1.73 + 1.81 * ripple + 1.92 * paddle + 2.7 * jump, -5.52, gripWeight),
        -curlSide * arc, reach);
      const color = pair < 2 ? '#9465ba' : pair === 2 && !raised ? '#b37ce4' : violet;
      tentacle(c, shoulder, joint, tx, ty, bend, color, pad, reach, pair === 1 ? feeler : coat, size);
      if (pair === 2 && (!p.attack || tip?.contact)) c.anchor?.('paw', tx, ty, 0);
      if (pair >= 2 && !raised) c.anchor?.('foot', tx, ty + 2.48, clamp(1 + (ty + 2.48) * .51 - jump));
      if (raised) tips.push({ tx, ty, reach });
    }
  }

  c.save();
  c.translate(x, y);
  c.rotate(.8 * p.tilt + .1 * wave + .09 * turn + .12 * drag * sin(time * 6) + .12 * g.lean + .19 * idle);
  const h = 1 - .23 * sleep + .067 * pulse + .081 * drag + .05 * stretch - .09 * curl
    + .029 * breath + .1 * jump - .06 * g.hit - .58 * (p.squash || 0);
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
  c.translate(0, 1.93);
  face(c, p, iris, 'inky', yaw, 9.93, '#ff77ad');
  c.restore();
  // Only the gripping pad rolls forward. A cross-body reach must not
  // draw the entire length of the arm over the eyes.
  for (const { tx, ty, reach } of tips) {
    const cover = clamp((14.4 - hypot(tx - x, ty - y)) / 3) * reach;
    if (!cover) continue;
    c.save();
    c.globalAlpha = cover;
    oval(c, tx, ty, 2.59, 2.72, coat(violet), .75);
    oval(c, tx, ty, 1.65, 1.48, '#ffccde');
    oval(c, tx, ty, .84, .67, '#ed9ec8');
    c.restore();
  }
}

const fur = '#fff5e9';
const shade = '#efd8d0';

function ear(c, p, s, turn, depth, air, load) {
  const size = p.look?.earSize || 1;
  const outside = color => tint(color, p.look?.earColor || p.look?.coatColor, fur);
  const inside = color => tint(color, p.look?.earColor, fur);
  const twitch = max(0, sin(1.97 * p.time + 1.76 * s)) ** 24;
  const lag = sin(p.stride - .93 + s * .25) * p.travel;
  const sweep = turn * (.63 * air + .27 * p.travel + .31 * p.sleep + .23 * (p.push || 0));
  const droop = .16 + .22 * twitch + .41 * load + 1.02 * p.sleep + .84 * p.curl + .25 * (p.jump || 0);
  const bend = -.86 * s * twitch - turn * (2.5 * air + 1.93 * lag)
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
  const g = gesture(p);
  const pelt = color => tint(color, p.look?.coatColor, fur);
  const { time, travel, sprint, sleep, stretch, sit, curl, drag } = p;
  const stance = .39 - .11 * sprint;
  const { air, load, rise, lift } = hop(p, stance);
  const jump = p.jump || 0;
  const distance = p.strideDistance || 24 * (1 + sprint);
  const turn = cos(g.yaw), depth = sin(g.yaw);
  const yaw = g.yaw + .18 * turn;
  const bounce = (3.87 + sprint * 1.92) * air;
  const hopY = bounce + 1.42 * lift + 3.41 * curl;
  const sway = sin(p.stride) * travel;
  const breath = .37 * sin(3.33 * time);
  const tuck = max(curl, sleep);
  const long = 1 - .44 * sit + .54 * air - .24 * curl;
  const hip = -4.52 * long * turn;
  const chest = 2.18 * turn * long + 1.42 * g.lean;
  const headX = turn * (5.22 * long + 2 * stretch + 1.24 * (p.push || 0))
    + .64 * p.gazeX + 1.44 * sway * depth + 1.91 * g.lean;
  const headY = -20.89 - breath + 2.91 * load + 9.72 * sleep + 4.94 * curl
    + 3.44 * stretch - 1.15 * rise - .85 * drag + .62 * p.gazeY + 1.47 * p.purr
    + 1.94 * g.hit - .82 * g.wind;
  const bodyY = -9.73 + 1.33 * load + 1.72 * tuck + .74 * sit + 1.49 * rise;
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
  oval(c, chest, bodyY - .46, 6.57, 7.96, glaze(c, bodyY - 7, bodyY + 7, pelt(shade), pelt('#fffdf5'), pelt(fur)));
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
    if (p.plant) [heel, y] = contactPoint(p, 0, s, heel, y, max(step.lift, air));
    const joint = bodyY + 2.2 + .42 * rise;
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

  const pads = [];
  for (const s of g.order) {
    const active = drag > .01 || (p.paw > .01 && (!p.side || p.side === s));
    const visible = max(clamp((depth + .53) * 3.6), active ? max(p.paw, drag) : 0);
    const base = s * (1.55 + 2.62 * abs(depth)) + 4.75 * turn;
    const step = pawStep(p.stride + .32 - .16 * s, distance, stance - .04);
    const swing = step.lift * travel;
    let x = base + turn * (3.23 * air + step.forward * travel + 4.03 * stretch + 1.8 * jump);
    let y = -2.58 - 2.82 * swing - 1.64 * lift - 3.18 * curl - 2.1 * jump
      - 1.63 * p.purr + bounce * (1 - clamp(3.7 * swing)) + .21 * depth * step.forward * travel;
    if (p.plant) [x, y] = contactPoint(p, 1, s, x, y, max(step.lift, air));
    if (!visible) {
      if (!p.attack) c.anchor?.('paw', x, y, 0);
      continue;
    }
    const tip = hand(p, g, s, x, y, 21.18);
    tip.y += hopY * (active ? g.hit : 0);
    c.save();
    c.globalAlpha = visible;
    const cheek = mix(max(-1, min(1, (tip.x - chest) / 8)), s, clamp((-tip.y - 13) / 12));
    const shoulder = mix(3.53 * s, 5.24 * cheek, tip.reach);
    forearm(c, s, chest + shoulder, bodyY - 1.45, tip, pelt, pads);
    if (!active) c.anchor?.('foot', x, y + 2.54, visible * clamp(1 - 4 * swing - jump - curl - lift));
    c.restore();
  }
  if (depth < -.14) tail();

  c.save();
  c.translate(headX, headY);
  c.rotate(p.tilt * .78 - .19 * turn * rise + .21 * sleep + .12 * drag * sin(time * 5.5)
    + .13 * g.lean + .11 * p.purr * sin(9.2 * time));
  for (const s of turn < 0 ? sides : leftLast) ear(c, p, s, turn, depth, air, load);
  c.scale(1 + .06 * load + .06 * sleep, 1 - .07 * load - .1 * sleep);
  c.anchor?.('head', 0, 0, 9.6);
  c.beginPath();
  c.moveTo(0, -9.49);
  c.bezierCurveTo(6.54, -9.49, 10.4, -5.63, 10.62, .59);
  c.bezierCurveTo(11.34, 6.71, 6.27, 9.16, 0, 9.16);
  c.bezierCurveTo(-6.27, 9.16, -11.34, 6.71, -10.62, .59);
  c.bezierCurveTo(-10.4, -5.63, -6.54, -9.49, 0, -9.49);
  fill(c, glaze(c, -10, 10, pelt('#fffef8'), pelt(fur), pelt('#f6ded3')));
  c.beginPath();
  c.moveTo(-9.74, 2.58);
  c.bezierCurveTo(-7.55, 10.61, 6.67, 10.74, 9.5, 3.44);
  c.quadraticCurveTo(-.59, 10.13, -9.74, 2.58);
  fill(c, pelt(shade), 0);
  if (iris) bow(c, 4.92 + .98 * turn, -8.58, .17 + .16 * sway + .22 * turn);
  c.translate(0, 2.04);
  face(c, p, iris, 'clover', yaw, 8.67, '#ef6895');
  c.restore();
  for (const pad of pads) {
    c.save();
    c.translate(pad.x, pad.y);
    c.rotate(pad.angle);
    palm(c, pad.reach, pelt);
    c.restore();
  }
}

export function drawSpring(c, p, iris, pet) {
  c.save();
  c.strokeStyle = ink;
  c.lineJoin = c.lineCap = 'round';
  if (pet === 'moss') moss(c, p, iris);
  else if (pet === 'inky') inky(c, p, iris);
  else clover(c, p, iris);
  c.restore();
}
