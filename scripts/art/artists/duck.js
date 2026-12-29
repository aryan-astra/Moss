import { border, tint } from './look.js';
import { paddleGait, paddleTail, pondWing, wingContact } from './pond.js';
import { localHand, rise } from './reach.js';
import { garment } from './wardrobe.js';

const { PI, sin, cos, abs, max, min } = Math;
const ink = "#161520";
const white = "#fff";
const orange = "#ffa019";
const blue = "#3274f5";
const sides = [-1, 1];
const unit = n => max(0, min(1, n));
const mix = (a, b, t) => a + (b - a) * t;
const feathers = { down: white, wing: '#fffdf5', shade: '#dce9fb', collar: '#eadfea' };

function paint(c, color, width = .94) {
  c.closePath();
  c.fillStyle = color;
  c.fill();
  border(c, width);
}

function round(c, x, y, w, h, color, width = .94) {
  c.beginPath();
  c.ellipse(x, y, w, h, 0, 0, 2 * PI);
  paint(c, color, width);
}

// Aim a fixed-length toy blade from the wrist. Solve back from the tip
// during contact, so even a very close tap never squashes the sword flat.
function duelingWing(c, p, motion, s, raise, hit, tx, ty, plumage) {
  const wind = raise - hit;
  const hand = motion.wings.guard(s);
  const close = unit(1 - Math.hypot(tx, ty) / 17);
  // On an overhead strike the guard stays outboard of the sunglasses.
  // Aim from that guard toward the point, keeping the blade rigid.
  const high = motion.wings.high;
  const guard = mix(14 * close, 14, high);
  const tilt = .21 * hand * (1 - high) + Math.atan2(tx - guard * hand, mix(3.88, -6, high) - ty);
  const length = 13.24 * (1 - .67 * (1 - raise));
  const angle = .24 * hand + hit * Math.atan2(sin(tilt - .24 * hand), cos(tilt - .24 * hand));
  const [wx, wy] = localHand(p, s, 0, 0, 12.8 + 1.52 * wind, 10, -2.3 - 4.21 * wind);
  const targetX = mix(wx, tx - length * sin(angle), hit);
  const targetY = mix(wy, ty + length * cos(angle), hit);
  // Attach the hilt to the painted wrist, even at maximum extension.
  const [x, y] = pondWing(c, p, plumage, motion, s, { dir: s, raise, hit: raise, targetX, targetY });
  c.save();
  c.strokeStyle = ink;
  c.translate(x, y);
  c.rotate(angle);
  c.scale(s * raise, length / 13.24);
  c.anchor?.('paw', 0, -13.24, 0);
  c.beginPath();
  c.moveTo(-1.76, -1.22);
  c.lineTo(-1.76, -10.21);
  c.quadraticCurveTo(-1.67, -12.53, 0, -13.24);
  c.quadraticCurveTo(1.68, -12.53, 1.76, -10.21);
  c.lineTo(1.76, -1.22);
  paint(c, '#9dbfea', .8);
  c.beginPath();
  c.moveTo(-1.23, -2);
  c.lineTo(-1.23, -10.1);
  c.quadraticCurveTo(-1, -11.73, 0, -12.5);
  c.lineTo(0, -2);
  paint(c, '#f1fdff', 0);
  c.beginPath();
  c.roundRect(-1.25, -2, 2.5, 5.43, .98);
  paint(c, '#91543a', .79);
  round(c, 0, 3.3, 1.23, 1.21, '#ffb727', .77);
  c.beginPath();
  c.roundRect(-3.88, -3.39, 7.76, 2.08, 1);
  paint(c, '#ffcf45', .84);
  round(c, 0, -2.39, 1.22, 1.21, '#569fff', .62);
  c.restore();
}

function body(c, p, x, z, wag, fan, plumage) {
  const width = 9.45 + 2.26 * abs(x) + .86 * fan;
  if (z > -.35) paddleTail(c, plumage, x, z, wag, fan);
  const down = c.createLinearGradient(0, -6.4, 0, 8.88);
  down.addColorStop(0, plumage.collar);
  down.addColorStop(.54, plumage.down);
  down.addColorStop(1, plumage.shade);
  c.beginPath();
  c.moveTo(0, -9.67);
  c.bezierCurveTo(.72 * width, -9.67, width, -3, width, 1.11);
  c.bezierCurveTo(width, 7.08, width * .45, 8.83, 0, 8.83);
  c.bezierCurveTo(-width * .45, 8.83, -width, 7.08, -width, 1.11);
  c.bezierCurveTo(-width, -3, -.72 * width, -9.67, 0, -9.67);
  paint(c, down);
  if (p.outfit) garment(c, p, 0, -.21, width, 8.93, 0, z);
  if (z < 0) {
    c.save();
    c.globalAlpha = unit(-z / .35);
    paddleTail(c, plumage, x, z, wag, fan);
    c.restore();
  }
  if (p.outfit === 3) return;
  round(c, 1.46 * x, -4.16, 8.21, 3.89, blue);
  c.save();
  c.translate(6.87 * x, -1.61);
  c.rotate(.22 * wag + .29 * x);
  c.scale(1 - .46 * abs(x), 1);
  c.globalAlpha *= unit(5 * abs(z));
  if (z > 0) {
    c.beginPath();
    c.moveTo(-3.89, -.44);
    c.lineTo(.1, 6.52);
    c.lineTo(3.86, -.44);
    paint(c, blue, .87);
    round(c, .08, 1.54, 1.32, 1.31, '#ffcd42', .58);
    round(c, -.21, 1.28, .46, .4, '#fff9b9', 0);
  } else {
    for (const s of sides) {
      c.save();
      c.rotate(s * .56);
      c.beginPath();
      c.moveTo(-1.67, 0);
      c.quadraticCurveTo(-2.33, 4.68, -1.27, 5.33);
      c.lineTo(0, 4.32);
      c.lineTo(1.55, 5.16);
      c.lineTo(1.23, 0);
      paint(c, blue);
      c.restore();
    }
  }
  c.restore();
}

function shades(c, p, turn, z, iris) {
  const size = p.look?.eyeSize ?? 1;
  const eye = p.look?.eyeColor;
  const show = min(1, max(0, 1 + z * 2.35));
  const glance = max(max(0, sin(.87 * p.time - 1)) ** 18 * (1 - p.travel),
    rise(p) * (.79 + .12 * sin(6 * p.time)));
  const peek = glance * (1 - max(p.sleep, p.doze || 0)) * show;
  // In Anime the aviators ride on the forehead, sliding down for naps.
  const lower = iris ? (-6.38 + .55 * glance) * (1 - p.sleep) * show : 3.8 * peek + .61 * p.blink;
  const bridge = turn * 7 * show + 7.98 * (1 - show);
  c.lineWidth = 1.11;
  const arm = unit(1 + z * 1.63);
  if (arm) {
    c.beginPath();
    c.moveTo(mix(bridge, -8, arm), mix(.24, -1.45, arm));
    c.quadraticCurveTo(bridge - 4.6 * show, .8 * arm + lower, bridge, .24 + lower);
    c.stroke();
  }
  for (const s of sides) {
    const span = (7.65 - (s > 0 ? 7.65 * turn : turn - 1.85 * sin(PI * turn))) * show;
    if (span < .9) continue;
    c.save();
    c.translate(bridge, .43);
    c.scale(s * span / 7.65, 1);
    if (iris) {
      if (p.sleep < .72) {
        c.save();
        const blush = min(1, max(0, 1.45 - s * turn * 5));
        if (blush) round(c, 5.75, 2.1, 1.28 * blush, .68, "#ff9fab", 0);
        c.translate(3.46, -.5);
        c.scale(size, size);
        if (p.purr > .1 || p.blink > .68 || p.sleep > .38) {
          c.beginPath();
          c.moveTo(-1.7, .25);
          c.quadraticCurveTo(0, -2, 1.7, .25);
          c.stroke();
        } else {
          c.scale(1.94, 2.04 * (1 - p.blink));
          iris(c, p, '#3ecbff');
        }
        c.restore();
      }
    } else if (span > 2.1) {
      c.beginPath();
      c.moveTo(1.8, -3.05 - peek);
      c.quadraticCurveTo(3, -4.22 - peek, 4.35, -3.56 - peek);
      c.lineWidth = .86;
      c.stroke();
      if (peek > .26) {
        round(c, 3.15, -1.6, 1.42 * size, (1.64 - 1.45 * p.blink) * size, ink, 0);
        if (eye && p.blink < .65) {
          round(c, 3.15, -1.6, 1.17 * size, 1.39 * size * (1 - p.blink), eye, 0);
          round(c, 3.15, -1.6, .68 * size, .87 * size * (1 - p.blink), ink, 0);
        }
        if (p.blink < .35) round(c, 2.7, -2.25, .48, .48, white, 0);
      }
    }
    c.translate(0, lower);
    // In the original style the opaque aviators take on the eye settings.
    if (!iris) c.scale(1 + .45 * (size - 1), size);
    c.beginPath();
    c.moveTo(-.1, .15);
    c.quadraticCurveTo(1.6, -1.64, 7.7, -1.68);
    c.bezierCurveTo(7.8, 4.1, .45, 5.7, -.1, .15);
    let lens = ink;
    if (iris) {
      lens = c.createLinearGradient(0, -1, .5, 4);
      lens.addColorStop(0, '#241845');
      lens.addColorStop(.65, '#5642b2');
      lens.addColorStop(1, '#52dfff');
    } else if (eye) {
      lens = c.createLinearGradient(0, -1.46, 0, 3.44);
      lens.addColorStop(0, ink);
      lens.addColorStop(.74, eye);
      lens.addColorStop(1, ink);
    }
    paint(c, lens, .9);
    c.strokeStyle = white;
    c.lineWidth = .71;
    c.beginPath();
    c.moveTo(2.4, 1.8);
    c.lineTo(3.79, -.24);
    c.stroke();
    c.lineWidth = .42;
    c.beginPath();
    c.moveTo(4.55, .71);
    c.lineTo(5.2, -.29);
    c.stroke();
    c.restore();
  }
}

function head(c, p, x, z, sway, iris, plumage) {
  const quack = max(p.paw * (1 - rise(p) * (.38 + .22 * sin(13 * p.time))), p.purr,
    .92 * p.stretch, p.action === 'speak' ? .6 + .34 * sin(19 * p.time) : p.yawn || p.speech || 0);
  const bill = () => {
    c.save();
    c.translate(8.62 * x, 2.68 + z * 1.51 + .66 * p.gazeY);
    round(c, .36 * x, 1.15 + quack, 4.12, 1.68 + .57 * quack,
      quack > .28 ? '#702637' : '#e97118', .8);
    if (quack > .28) round(c, .29 * x, 2.42 + .59 * quack, 2.4, .82 * quack, '#ff8991', 0);
    c.beginPath();
    c.moveTo(-4.7, .12);
    c.bezierCurveTo(-4.48, -2.42, -1.64, -2.39, 0, -2.39);
    c.bezierCurveTo(1.64, -2.39, 4.48, -2.42, 4.7, .12);
    c.bezierCurveTo(4.13, 2.41, -4.13, 2.41, -4.7, .12);
    paint(c, orange, .81);
    for (const s of sides) round(c, s * 1.39 + .96 * x, -.72, .42, .33, '#b4501f', 0);
    c.restore();
  };
  const front = unit((z + .31) / .46);
  if (front < 1) bill();
  const down = c.createLinearGradient(0, -8.66, 0, 8.65);
  down.addColorStop(0, plumage.down);
  down.addColorStop(.7, plumage.wing);
  down.addColorStop(1, plumage.collar);
  round(c, 0, 0, 9.41, 8.72, down, 1.06);
  const tuft = -1.46 * x;
  const tip = tuft - 2.26 * x + sway * 1.81;
  const size = p.look?.earSize ?? 1;
  c.save();
  c.translate(tuft, -8.01);
  c.scale(Math.sqrt(size), size);
  c.translate(-tuft, 8.01);
  c.beginPath();
  c.moveTo(tuft - 3.28, -8.01 + .32 * x);
  c.bezierCurveTo(tuft - 6.02, -10.62, tip - 5.25, -13.51, tip - 1.57, -11.21);
  c.quadraticCurveTo(tip + .8, -15.44, tip + 1.19, -11.33);
  c.bezierCurveTo(tip + 4.36, -14.06, tuft + 4.71, -10.78, tuft + 3.46, -8.01 - .31 * x);
  if (!c.singleOutline) {
    c.lineWidth = 1.64;
    c.stroke();
  }
  c.lineTo(tuft, -6.83);
  paint(c, p.look?.earColor || plumage.down, 0);
  c.restore();
  if (front) {
    c.save();
    c.globalAlpha *= front;
    bill();
    c.restore();
  }
  c.scale(x < 0 ? -1.068 : 1.068, 1);
  c.translate(0, p.gazeY - .36);
  shades(c, p, abs(x), z, iris);
}

export function drawDuck(c, p, iris) {
  const { time, gazeX, gazeY, facing, sprint, stretch } = p;
  const color = p.look?.coatColor;
  const plumage = color ? {
    down: color, wing: tint(feathers.wing, color, white),
    shade: tint(feathers.shade, color, white), collar: tint(feathers.collar, color, white),
  } : feathers;
  // Drag decays exponentially. End the grip before the next sword draw.
  const drag = p.drag > .01 ? p.drag : 0;
  const hand = p.side || 1;
  c.save();
  c.lineCap = c.lineJoin = 'round';
  const motion = paddleGait(c, p, 'ducky');
  const { x, z, near, sway, rest, flight, turn, push, sit } = motion;
  const { reach: attack, hit, high, lift, carry, flutter, music, left, right } = motion.wings;
  const wind = attack - hit;
  const lean = hit * (p.aimX ?? 0) / 23 - .75 * p.side * wind * z;
  const arm = flight && !attack && z < 0 ? -hand : hand;
  const breath = sin(time * 2.8) * .35;
  const bx = motion.roll * 8.21 + lean * 3.51;
  const by = -14.73 - motion.bob + breath + 5.34 * rest + 1.21 * sit + .88 * hit * (1 - high) - wind - lift;
  const twist = motion.lean + .22 * lean + .06 * carry * flutter;
  const idle = max(0, sin(.87 * time - 1)) ** 18 * (1 - max(rest, p.travel, attack, p.doze || 0));
  const active = s => attack * (s > 0 ? right : left);
  const front = unit((.61 - abs(x)) / .24);
  c.translate(bx, by);
  c.rotate(twist);
  if (front < 1 && !active(-near)) pondWing(c, p, plumage, motion, -near, null, arm !== near && !front);
  c.strokeStyle = ink;
  const wake = flight * (motion.stroke?.heave ?? 0);
  body(c, p, x, z, sway - turn + sin(3.6 * time) * .35 + .92 * music + .58 * wake,
    motion.stroke?.fan ?? 0, plumage);
  if (front && !active(-near)) {
    c.save();
    c.globalAlpha = front;
    pondWing(c, p, plumage, motion, -near, null, arm !== near);
    c.restore();
  }
  if (!active(near)) pondWing(c, p, plumage, motion, near, null, arm === near);

  c.save();
  c.strokeStyle = ink;
  const yaw = facing + .26 * (gazeY * x - gazeX * z) + .22 * turn - .24 * lean * z + .66 * high * x;
  const dodge = hit * unit(-(p.aimY ?? 0) / 17);
  c.translate((4.28 + sprint + 1.85 * rest + 2.18 * flight) * x * (1 - .65 * dodge) + gazeX * .76 -
    5.17 * (right - left) * dodge * z - 1.04 * lean,
    -11.48 + breath + 5.51 * rest - stretch + .49 * gazeY + 1.11 * idle + .37 * sway - hit + 1.49 * high +
    .94 * flight - .52 * wake + (p.nod || 0));
  c.rotate(p.tilt + .11 * x * sprint + .48 * x * rest - .52 * motion.roll - .23 * idle + .11 * push * x -
    .21 * (right - left) * high + .08 * music - .16 * flight * x - .14 * turn * z * flight);
  if (iris) c.scale(1.088, 1.088);
  c.anchor?.('head', 0, 0, 9.31);
  head(c, p, cos(yaw), sin(yaw), .62 * sway - .51 * sprint * x + turn + .59 * music + .38 * carry * flutter, iris, plumage);
  c.restore();
  if (attack && p.side && !drag && (p.attack || p.aimX || p.aimY || p.action === 'left' || p.action === 'right')) {
    const { targetX, targetY } = motion.wings.target(hand, bx, by, twist);
    duelingWing(c, p, motion, arm, attack, hit, targetX, targetY, plumage);
  } else if (attack) {
    const touch = dir => {
      const target = motion.wings.target(dir, bx, by, twist);
      if (target.raise) return pondWing(c, p, plumage, motion, dir, target);
    };
    wingContact(c, motion.wings, touch(-1), touch(1));
  }
  c.restore();
}
