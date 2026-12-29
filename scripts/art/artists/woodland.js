import { hasPawTarget, pawStep } from './gait.js';
import { border, luma, tint } from './look.js';
import { contactPoint } from './footing.js';
import { clearFace, limitReach, localHand, rise, supportWeight } from './reach.js';
import { garment, mitten } from './wardrobe.js';

const { PI, sin, cos, min, max, sqrt } = Math;
const tau = 2 * PI;
const sides = [-1, 1];
const ink = '#40222b';
const cream = '#fff0d6';
const rosy = '#ffaca0';
const bramble = '#a25b36';
const unit = n => min(1, max(0, n));

function fill(c, color, line = .91) {
  c.closePath();
  c.fillStyle = color;
  c.fill();
  border(c, line);
}

function oval(c, x, y, w, h, color, line, angle = 0) {
  c.beginPath();
  c.ellipse(x, y, w, h, angle, 0, tau);
  fill(c, color, line);
}

function arc(c, x, y, a, b, u, v, line = .56) {
  c.beginPath();
  c.moveTo(x, y);
  c.quadraticCurveTo(a, b, u, v);
  c.lineWidth = line;
  c.stroke();
}

function blossom(c) {
  c.beginPath();
  const petal = (a, r) => [r * cos(a), r * sin(a)];
  c.moveTo(...petal(-PI / 5, 1.25));
  for (let i = 0; i < 5; i++) {
    const a = i * tau / 5;
    c.bezierCurveTo(...petal(a - .46, 4.4), ...petal(a + .46, 4.4), ...petal(a + PI / 5, 1.25));
  }
  fill(c, '#ff7597', .64);
  oval(c, 0, 0, 1.18, 1.18, '#ffcf48', .55);
  oval(c, -.29, -.38, .42, .35, cream, 0);
}

function leaf(c) {
  c.beginPath();
  c.moveTo(0, 0);
  c.bezierCurveTo(-2, -3, .12, -5, 4, -5.45);
  c.quadraticCurveTo(4.53, -.23, 0, 0);
  fill(c, '#86c54e', .68);
  arc(c, 0, 0, 1, -2.04, 2.37, -3.35, .45);
  oval(c, -1.38, -.55, 1.65, 1.7, '#ff7a54', .67);
  oval(c, 1, .24, 1.67, 1.73, '#ef4559', .67);
  oval(c, .67, -.34, .5, .44, cream, 0);
}

// The two bends travel down the tail slightly out of phase.
function tail(c, p, x, z, center, y, tuck) {
  const wave = sin(2.8 * p.time) + .67 * p.travel * sin(2 * p.stride);
  const spring = cos(2.8 * p.time) + .47 * p.travel * cos(2 * p.stride - .91);
  const swing = (-x * 19 - z * 14 + 2.36 * wave + 3.3 * z * (p.turn || 0)) * (1 - .32 * tuck);
  const tip = -13.5 + 3.25 * spring + 6.4 * tuck - 2 * p.drag + 3.45 * p.sprint - 1.78 * (p.beat || 0);
  // Keep the outer loop inside the sticker even at full stretch in a turn.
  const trail = min(30 - swing, max(-30 - swing, -4.8 * x * p.sprint + 2.21 * z * spring));
  c.beginPath();
  c.moveTo(center - 4 * x, y + 4);
  c.bezierCurveTo(swing * .45, -2, swing, -2 + 2 * wave, swing + trail, tip);
  c.bezierCurveTo(swing + trail, tip - 5, .72 * swing + trail, tip - 4,
    .78 * swing + trail, tip - 1.2);
  if (!c.singleOutline) {
    c.lineWidth = 2.78;
    c.stroke();
  }
  c.save();
  c.strokeStyle = rosy;
  c.lineWidth = 1.38;
  c.stroke();
  c.restore();
}

// Swept groups follow the curve of the back. The crown is shorter and
// rounder than the flank, so the spines settle over each other on a curl.
const spines = [16.2, 15.8, 17.3, 16.2, 17.8, 17, 16.3, 15.6, 16.1, 16.5, 15.8, 17, 17.4, 16.5, 16.8];
function quills(c, p, x, bob, tuck, base) {
  const coat = p.look?.coatColor;
  const warm = tint('#b36a3c', coat, bramble);
  const cool = tint('#935033', coat, bramble);
  const dark = tint('#83452d', coat, bramble);
  const glint = tint('#e69a60', coat, bramble);
  const ripple = .18 * bob + .16 * p.purr + .29 * (p.beat || 0);
  const step = tau / spines.length;
  const lean = (.1 + .09 * p.sprint) * x + .09 * (p.turn || 0);
  c.scale(1 + .08 * x * x, .95 + .04 * tuck);
  c.beginPath();
  c.moveTo(0, -13.62);
  for (let i = 0; i < spines.length; i++) {
    const a = (i + .5) * step;
    const r = spines[i] + .61 * tuck + ripple * cos(3 * a) - .76 * x * sin(a) * p.sprint;
    const blade = a + .11 * sin(a) - lean + .023 * sin(3 * p.time - i);
    c.quadraticCurveTo(sin(blade - .18) * 15.65, -cos(blade - .18) * 15.65,
      sin(blade) * r, -cos(blade) * r);
    c.quadraticCurveTo(sin(blade + .13) * 16, -cos(blade + .13) * 16,
      sin(a + step / 2) * 13.62, -cos(a + step / 2) * 13.62);
  }
  fill(c, base);
  for (let row = 0; row < 3; row++) {
    const count = spines.length - row * 5;
    for (let i = 0; i < count; i++) {
      const a = (i + .5 + .38 * row) * tau / count;
      const radius = row ? 14.67 - row * 4.78 + .81 * sin(3 * a) : spines[i] - 1.24;
      c.save();
      c.rotate(a + .11 * sin(a) - lean);
      c.translate(0, -radius);
      c.rotate(-.27 * x + .25 * sin(a) + .09 * sin(p.time * 2.8 - i) + .18 * ripple);
      c.beginPath();
      c.moveTo(0, 0);
      c.bezierCurveTo(-3.52, 1.78, -4.04, 6.77, -.95, 7.18);
      c.quadraticCurveTo(4.91, 7.3, 0, 0);
      fill(c, cos(a) < -.41 ? dark : i % 3 === 1 ? cool : warm, 0);
      c.beginPath();
      c.moveTo(-.14, .41);
      c.quadraticCurveTo(-1.83, 1.42, -1.82, 3.74);
      c.quadraticCurveTo(-1.14, 2.13, .72, 2.22);
      fill(c, glint, 0);
      c.restore();
    }
  }
}

function ears(c, p, mouse, x, z, fur, anime, sway, tuck) {
  const { earColor, earSize = 1 } = p.look || {};
  for (const s of sides) {
    const twitch = max(0, cos(2.34 * p.time + s * .56)) ** 28;
    const flop = tuck + .57 * twitch + .2 * sway + .39 * p.purr + .26 * (p.beat || 0)
      + .28 * max(p.paw, p.drag) * (p.side === s ? 1 : .46);
    const earX = s * (mouse ? 8.74 : 8.48) * z - (mouse ? 7.15 : 3.82) * x;
    const earY = (mouse ? -8.12 : -6.68) + 1.66 * s * x + 2.63 * flop;
    c.save();
    c.translate(earX, earY);
    if (earSize !== 1) c.scale(earSize, earSize);
    if (!mouse) {
      const visible = 1 - max(0, x * s) ** 8;
      if (visible < .01) {
        c.restore();
        continue;
      }
      c.scale(visible, visible);
    }
    c.rotate(s * (.44 + .44 * flop) - .12 * sway);
    const w = (mouse ? 7.33 : 3.64) * (1 - .26 * x * x);
    const h = (mouse ? 8.35 : 4.05) - .84 * tuck;
    oval(c, 0, 0, w, h, earColor || fur);
    const pink = unit(.68 + 1.28 * z - .28 * s * x);
    if (pink > .055) {
      oval(c, .18 * w * x, .18, w * .75 * pink, h * .75, mouse ? '#e98782' : '#da805c', c.singleOutline ? 0 : .48);
      oval(c, .18 * w * x, .21 * h, w * .65 * pink, h * .56, mouse ? '#ffb4a5' : '#f29c76', 0);
      if (mouse) oval(c, .18 * w * x - 1.5 * pink, -3.16, 1.34 * pink, .63, '#ffdebe', 0, -.35);
    }
    if (mouse && anime && s > 0) {
      c.translate(.55 * w, -3);
      c.rotate(-.3 + .17 * sway);
      blossom(c);
    }
    c.restore();
  }
}

function eye(c, p, iris, mouse, s, angle) {
  const depth = sin(angle);
  if (depth < .015) return;
  const closed = max(p.blink, p.sleep, .76 * p.stretch, unit(4 * p.purr));
  c.save();
  c.translate(8.92 * cos(angle), .52 - depth + p.gazeY * .75);
  c.scale(sqrt(depth), 1);
  oval(c, s * 1.1, 2.65, 1.59 + .85 * p.purr, .84, iris ? '#ff8d9a' : '#f29783', 0);
  const { eyeColor, eyeSize = 1, coatColor } = p.look || {};
  if (eyeSize !== 1) c.scale(eyeSize, eyeSize);
  const lowContrast = mouse && coatColor && luma(coatColor) < 60;
  if (lowContrast) c.strokeStyle = cream;
  if (closed > .66) {
    const bend = p.purr > .16 || p.stretch > .6 ? -2.57 : 1.71;
    arc(c, -1.77, 0, 0, bend, 1.77, 0, .91);
  } else if (p.dizzy > .32 && p.dizzy < 1.97) {
    arc(c, -1.3, -1.38, 0, 0, 1.3, 1.38, .91);
    arc(c, -1.3, 1.38, 0, 0, 1.3, -1.38, .91);
  } else {
    c.translate(.24 * p.gazeX, 0);
    c.scale(1, 1 - closed);
    if (iris) {
      c.scale(2.32, 2.7);
      iris(c, p, mouse ? '#f18355' : '#8fcd4c');
    } else {
      if (lowContrast) oval(c, 0, 0, 2.19, 2.42, cream, 0);
      if (eyeColor) {
        oval(c, 0, 0, 1.88, 2.07, eyeColor, .41);
        oval(c, .11 * p.gazeX, -.19, .95, 1.28, '#271b24', 0);
      } else oval(c, 0, 0, 1.81, 2.02, '#271b24', 0);
      oval(c, -.44, -.78, .65, .65, '#fff', 0);
      oval(c, .68, .7, .32, .29, cream, 0);
    }
  }
  c.restore();
}

function muzzle(c, p, mouse, x, z, sniff) {
  const reveal = unit(1 + 2.6 * z);
  if (reveal < .01) return;
  c.save();
  c.translate(x * ((mouse ? 9.45 : 10.2) + sniff), 3.7 + .65 * p.gazeY - .24 * sniff);
  c.scale(reveal, reveal);
  if (mouse) oval(c, -.52 * x, .05, 4.36, 3.39, cream, 0);
  else {
    c.beginPath();
    c.moveTo(-5.04, .33);
    c.bezierCurveTo(-4.82, -4.87, -.16, -2.98, 0, -4.03);
    c.bezierCurveTo(1.04, -3.12, 4.84, -4.12, 5.04, .33);
    c.bezierCurveTo(5.04, 5.53, -5.04, 5.53, -5.04, .33);
    fill(c, cream, 0);
  }
  if (mouse) {
    for (const s of sides) {
      const f = unit(z + .48 + s * x);
      if (!f) continue;
      for (const dy of sides) {
        const y = .48 + .83 * dy;
        arc(c, 3.63 * s, y, (3.63 + 5.5 * f) * s, y + dy * 1.4,
          (3.63 + 8.63 * f) * s, 2.87 * dy + 1.42 * sniff + .58 + s * .53 * (p.beat || 0), .43);
      }
    }
  }
  const grin = max(p.purr, p.paw, p.drag * .64, p.action === 'speak' ? .72 + .28 * sin(4 * PI * p.time) : p.yawn || p.speech || 0);
  c.translate((mouse ? 1.06 : 2.2) * x, -.46);
  c.scale(1 - .34 * x * x, 1);
  if (grin > .04) oval(c, 0, 1.52, 1.06, 1.18 * grin, '#fc7887', .48);
  for (const s of sides) arc(c, 0, .7, s * .86, 2, 1.8 * s, .85, .57);
  c.beginPath();
  c.moveTo(0, 1);
  c.bezierCurveTo(-1, .64, -2.62, -1.32, 0, -1.32);
  c.bezierCurveTo(2.62, -1.32, 1, .64, 0, 1);
  fill(c, mouse ? '#ff8b93' : '#38202c', .61);
  oval(c, -.39, -.67, .51, .29, cream, 0);
  c.restore();
}

function face(c, p, iris, mouse, fur, yaw, sway, tuck) {
  const x = cos(yaw), z = sin(yaw);
  const perk = p.action === 'sniff' ? unit(3 * p.stretch) : 0;
  const sniff = max(perk, max(0, sin((mouse ? 2.29 : 1.93) * p.time)) ** 4)
    * sin((mouse ? 20 : 13) * p.time) * (1 - max(tuck, p.doze || 0));
  // Bramble's cream mask slides around the dome. At the back only
  // the ring of quills and ear tips remain in view.
  const width = mouse ? 1 : (1 - .28 * x * x) * unit(1 + 2.24 * min(0, z));
  c.anchor?.('head', mouse ? 0 : 4.56 * x, mouse ? 0 : 1.2, 10.2);
  if (!mouse) c.translate((6.4 + 12 * max(0, -z)) * x, 1.2);
  if (width < .012) return;
  c.scale(width, mouse ? 1 : sqrt(unit(1 + 2.24 * z)));
  c.beginPath();
  c.moveTo(0, mouse ? -9.96 : -7.86);
  const brow = mouse ? -10.2 : -11.06;
  c.bezierCurveTo(6.68, brow, 9.51, -5.06, 10.24, -.1);
  c.bezierCurveTo(13.52, 6.6, 6.4, 9.02, 0, 9.02);
  c.bezierCurveTo(-6.4, 9.02, -13.52, 6.6, -10.24, -.1);
  c.bezierCurveTo(-9.51, -5.06, -6.68, brow, 0, mouse ? -9.96 : -7.86);
  fill(c, mouse ? fur : '#ffdc99');
  // A narrow crescent of warm shadow rounds the cheeks into the chin.
  c.beginPath();
  c.moveTo(-10.57, 2.58);
  c.bezierCurveTo(-10.37, 10.57, 10.37, 10.57, 10.57, 2.58);
  c.bezierCurveTo(8.65, 8.21, -8.65, 8.21, -10.57, 2.58);
  const natural = iris ? '#dc937a' : '#c78961';
  fill(c, mouse ? tint(iris ? '#c37267' : '#ac684c', p.look?.coatColor, natural) : '#efb66e', 0);
  const phi = yaw + Math.atan2(x, z) * (mouse ? .16 : .44);
  const turn = cos(phi), front = sin(phi);
  if (mouse) {
    c.beginPath();
    c.moveTo(-3 - x, -8.38);
    c.quadraticCurveTo(-1 - x, -10, 2.42 - x, -8.4);
    c.quadraticCurveTo(1 - x, -8.38, .72 - x, -6.45);
    c.quadraticCurveTo(-.34 - x, -7.18, -.41 - x, -7.77);
    fill(c, tint('#f6ba8e', p.look?.coatColor, natural), 0);
  } else if (iris) {
    c.save();
    c.translate(6.67 - 3 * turn, -7.7);
    c.rotate(.17 * sway + .17 * p.purr);
    leaf(c);
    c.restore();
  }
  if (!mouse) {
    c.save();
    c.translate(2.64 * turn, 0);
    muzzle(c, p, false, turn, front, sniff * .72);
    c.restore();
  } else muzzle(c, p, true, turn, front, sniff * .35);
  for (const s of sides) eye(c, p, iris, mouse, s, phi - s * .59);
}

// A raised paw opens before the elbow drives forward. The tip of the
// middle toe is also the point the desktop follower uses for contact.
function fingers(c, mouse, pad, open) {
  c.beginPath();
  c.moveTo(-2.28, .4);
  c.bezierCurveTo(-2.56, -3.74, 2.56, -3.74, 2.28, .4);
  c.quadraticCurveTo(2.41, 2.69, 1, 2.45);
  c.quadraticCurveTo(0, 3.67, -1, 2.45);
  c.quadraticCurveTo(-2.41, 2.69, -2.28, .4);
  fill(c, pad, .82);
  for (const s of sides) arc(c, s, 2.45, .84 * s, 2.27, .88 * s, 1.98, .43);
  if (open < .1) return;
  const color = mouse ? '#d75068' : '#ffce88';
  oval(c, 0, -.54, 1.28 * open, 1.12 * open, color, 0);
  for (const s of sides) oval(c, 1.32 * s, .96, .48 * open, .61 * open, color, 0, -.31 * s);
  oval(c, 0, 1.4, .48 * open, .58 * open, color, 0);
}

function foot(c, heel, sole, pitch, mouse, pad, stance) {
  c.save();
  c.translate(heel, sole);
  c.rotate(pitch);
  c.scale(1 + .07 * stance, 1 - .06 * stance);
  c.beginPath();
  c.moveTo(-3.29, 0);
  c.bezierCurveTo(-3.29, -3.25, 3.29, -3.25, 3.29, 0);
  c.quadraticCurveTo(3.29, 2.13, 1.21, 2.17);
  c.lineTo(-1.21, 2.17);
  c.quadraticCurveTo(-3.29, 2.13, -3.29, 0);
  fill(c, pad, .82);
  for (const s of sides) arc(c, 1.07 * s, 2.1, 1.3 * s, 1.53, 1.14 * s, .98, .45);
  if (mouse) oval(c, -.88, -1.29, .92, .35, '#ffd1ba', 0);
  c.restore();
}

export function drawWoodland(c, p, eyes, pet) {
  const mouse = pet === 'pipkin';
  const { time, facing, travel, sprint, paw, sit, drag, stretch, sleep, curl, climb = 0, lift = 0 } = p;
  const { push = 0, turn = 0, jump = 0, strideDistance = 24 + 24 * sprint } = p;
  const fur = p.look?.coatColor || (mouse ? (eyes ? '#dc937a' : '#c78961') : bramble);
  const pad = mouse ? '#ffa690' : '#c9794b';
  const high = rise(p);
  const stand = mouse ? high : 0;
  const heading = facing + climb * Math.atan2(cos(facing), sin(facing)) + .71 * high * cos(facing);
  const x = cos(heading), z = sin(heading);
  const tuck = max(sleep, curl);
  // Pipkin takes two quick steps per cycle. Bramble plants each foot longer.
  const step = mouse ? 2 * p.stride : p.stride;
  const sway = travel * sin(step);
  const bob = travel * (.78 - .78 * cos(step * 2 - .49)) * (mouse ? 1.15 : .89);
  const breath = .46 * sin(2.86 * time) + p.purr * .43 * sin(13 * time);
  const click = !climb && (!p.action || p.action === 'idle' || p.action === 'left'
    || p.action === 'right' || p.action === 'both' || p.action === 'drag');
  const strike = max(drag, click ? paw : 0);
  const tracking = hasPawTarget(p);
  const contact = tracking && p.attack != null ? p.attack : strike * strike;
  const hit = max(drag, min(strike, contact));
  const wind = strike - hit;
  const aimX = tracking ? p.aimX : p.side * 14.6 * (1 - drag) + p.gazeX * (6.5 + drag * 21);
  const aimY = tracking ? p.aimY : 4.15 + 30 * p.gazeY;
  const distance = max(1, Math.hypot(aimX, aimY));
  const dx = aimX / distance, dy = aimY / distance;
  const lean = dx * (hit - .72 * wind);
  const center = -.94 * x + (mouse ? .71 : 1.17) * sway * z + 3.24 * lean + .83 * turn * z
    - 2.84 * high * (p.side || p.supportPaw || 0);
  const belly = -14.41 + 2.61 * sit + 3.38 * sleep - .84 * bob - 4.3 * curl
    + .34 * breath + .79 * hit * dy - .56 * wind - 2.24 * high - .72 * stand;
  const headY = (mouse ? -23.28 : -21.1) - bob + breath + 1.55 * sprint
    + 8.81 * sleep + 2.3 * curl - 1.62 * stretch + 1.3 * p.purr + (p.nod || 0)
    + hit * (.47 + 1.24 * dy) - .85 * wind + .37 * high;
  const headX = center + ((mouse ? 3.2 + 1.95 * sprint : 1.15) + push) * x
    + .52 * p.gazeX + 1.1 * lean - 1.22 * turn * z;
  const raise = max(stretch, p.side ? 0 : paw, max(lift, drag) * .55);
  const yaw = heading + .15 * (p.gazeY * x - p.gazeX * z) + .58 * x * max(raise, hit) + .19 * turn;
  const tilt = p.tilt + .05 * sway + (.22 * sleep + .1 * sprint + .068 * push) * x + .062 * lean;

  c.save();
  c.lineCap = c.lineJoin = 'round';
  c.strokeStyle = ink;
  if (mouse) tail(c, p, x, z, center, belly, tuck);

  // Keep the toes free of the body's sway. A lifted knee folds forward and
  // the toes roll over it. The nearer foot clears the lower edge of the fur.
  const feet = [];
  for (const s of sides) {
    const phase = pawStep(step + (s > 0 ? PI : 0), strideDistance / (mouse ? 2 : 1),
      mouse ? .54 - .19 * sprint : .53 - .24 * sprint);
    const drive = travel * (1 - tuck) * (1 - jump);
    const reach = drive * phase.forward, kick = drive * phase.lift;
    const across = (5.13 + sit + .72 * kick) * s;
    let heel = across * z + x * (reach + .78 + 2 * sit) + jump * 1.44 * s;
    let sole = -2.47 + .62 * reach * z - .23 * across * x - kick * (3.33 + 1.02 * sprint)
      - 7 * curl - 1.4 * sleep - 4.53 * jump + lift * (.45 + s * sin(time * 8));
    if (climb) {
      heel += (s * 5.9 - heel) * climb;
      sole += (-6.51 - .62 * phase.forward - sole) * climb;
    }
    if (p.plant) [heel, sole] = contactPoint(p, 0, s, heel, sole, phase.lift, 1, false);
    const pitch = .55 * x * drive * phase.roll - .15 * s * z * sit + jump * s * .5;
    const stance = 1 - max(unit(kick * 3), jump, lift, climb, curl, sleep);
    const rootX = center + s * 3.87 * z, rootY = belly + 3.8;
    const kneeX = (rootX + heel) * .5 + x * (2.7 + 2.54 * kick);
    c.anchor?.('foot', heel, sole + 2.47, stance);
    c.save();
    c.beginPath();
    c.moveTo(rootX, rootY);
    c.quadraticCurveTo(kneeX, (rootY + sole) * .5 - kick * 2.42, heel - .91 * x, sole);
    if (!c.singleOutline) {
      c.lineWidth = 5.1;
      c.stroke();
    }
    c.strokeStyle = fur;
    c.lineWidth = 3.54;
    c.stroke();
    c.restore();
    if (s * x > .32 || tuck > .25) foot(c, heel, sole, pitch, mouse, pad, stance);
    else feet.push({ heel, sole, pitch, stance });
  }

  if (!mouse) {
    const base = tint('#754330', p.look?.coatColor, bramble);
    oval(c, center, belly, 9.02, 9.52 - sit - sleep * 2.52 - 1.67 * curl, base);
    c.save();
    c.translate(center - x * 1.32, headY + 1.1 - 4.86 * sleep);
    c.rotate(.4 * tilt);
    c.scale(1 + .069 * sprint, .965 - .15 * sleep + .074 * high);
    quills(c, p, x, bob, tuck, base);
    c.restore();
  }
  c.save();
  c.translate(center, belly);
  c.rotate(.071 * sway + .12 * x * sprint + .09 * lean + .09 * x * push);
  const w = 9.4 + .8 * sit + sprint + 1.26 * tuck;
  const h = 9.95 - sit - sleep * 2.52 - 1.67 * curl + 1.25 * high;
  const chest = mouse ? 1 : unit(1 + z * 2.53);
  if (chest > .01) {
    c.translate(9.5 * (1 - chest) * x, 0);
    c.scale(chest, sqrt(chest));
    oval(c, 0, 0, w, h, fur);
    const bib = unit(.65 + 1.84 * z);
    if (bib > .01) oval(c, 3.91 * x, 1.3, 6.4 * bib * (1 - .25 * x * x), h - 2.06,
      mouse ? cream : '#ffda97', 0);
  }
  if (p.outfit) garment(c, p, 0, .46, w, h, 0, z);
  c.restore();

  for (const f of feet) foot(c, f.heel, f.sole, f.pitch, mouse, pad, f.stance);
  if (mouse && z < -.12) {
    c.save();
    c.globalAlpha = unit(-3.14 * (z + .12));
    tail(c, p, x, z, center, belly, tuck);
    c.restore();
  }
  // Keep the elbows in front of the broad ears and behind the chin.
  function headLayer() {
    c.save();
    c.translate(headX, headY - 1.03 * sleep);
    c.rotate(tilt);
    if (eyes) c.scale(1.05, 1.05);
  }
  headLayer();
  ears(c, p, mouse, cos(yaw), sin(yaw), fur, eyes, sway, tuck);
  c.restore();
  // Keep the same shoulder through a turn. Only a pointer can pull the
  // striking paw around the other cheek.
  const local = !tracking && !climb;
  const wave = p.action === 'wave', dance = p.action === 'dance';
  const hands = [];
  let touchX = 0, touchY = 0, contacts = 0;
  for (const s of (p.side < 0 ? [1, -1] : sides)) {
    const lead = !p.side || s === p.side;
    const weight = supportWeight(p, s);
    const punch = (lead ? hit : drag) * weight;
    const gesture = dance ? .5 + .45 * s * sin(p.stride) : lead ? paw * weight : 0;
    const liftPaw = max(gesture, stretch, lift * .66 * (1 - strike));
    const open = max(liftPaw, (lead ? strike : drag) * weight, climb);
    const show = max(unit(1 + 3.78 * z - 1.19 * x * s), unit(open * 3.6));
    const swing = cos(step - .41) * travel * s;
    const armX = center + s * (5.2 + 1.13 * travel + 1.07 * p.purr) * z
      + (3.18 + 4.59 * swing) * x;
    const armY = belly + 1.53 + 1.47 * s * sway + 1.8 * sleep
      + 3.85 * curl + 1.22 * travel + .74 * p.purr;
    const upward = max(0, -dy);
    const pair = p.side ? drag : supportWeight(p, -s);
    // Pipkin rolls both palms inward above the ears. The first paw
    // stays put until the second one actually joins the hold.
    const cup = stand * pair * upward;
    const spread = pair * (3.84 - 3.02 * stand * upward);
    // Turn the shoulder into the reach, with the upper arm still rooted
    // inside the chest even for a swat across the opposite cheek.
    const root = s * 5.63 * z + x * (3.21 + .8 * swing);
    const shoulderX = center + (tracking ? root + punch * (4.84 * dx + s * (2.39 + 3.27 * upward) - root) : root);
    const shoulderY = belly - .34 + 1.73 * sleep - 1.09 * open - punch * 1.18 * upward;
    const sweep = wave ? p.sweep ?? 0 : dance ? s * cos(p.stride) : 0;
    const [upX, upY] = localHand(p, s, shoulderX, shoulderY,
      p.action === 'groom' ? 1.2 : 9.06 + 1.84 * sweep, 6.17 + sweep, -8.5 + 1.35 * sweep);
    const raisedX = armX + (upX - armX) * liftPaw * (2 - liftPaw);
    const raisedY = armY + (upY - armY) * liftPaw - 2.1 * wind * open;
    // A close overhead pickup belongs above the brow. Keep the resting
    // paw tucked against the belly as the other hand climbs.
    const crown = upward * upward * unit(-aimY / 7) * max(0, 18 - distance);
    const [goalX, goalY] = tracking
      ? [aimX + s * spread * (distance <= 1 ? 1 : -dy), -18 + aimY + s * spread * dx - crown]
      : localHand(p, s, shoulderX, shoulderY, 10.45, 9.61, -1.13);
    const angle = Math.atan2(shoulderX - goalX, goalY - shoulderY);
    const rest = s * (.34 - .31 * sway - .55 * high)
      + liftPaw * (local ? -s * z * (2.6 + .34 * sweep) - .96 * x : 1.88 * s);
    const pitch = rest + punch * (Math.atan2(sin(angle - rest), cos(angle - rest)) - .78 * s * cup);
    const finger = 3.06;
    const tuckPaw = high * (1 - punch);
    let tx = raisedX + (goalX + finger * sin(angle) - raisedX) * punch - 1.07 * s * tuckPaw;
    let ty = raisedY + (goalY - finger * cos(angle) - raisedY) * punch + 5.23 * tuckPaw;
    if (climb) {
      const phase = pawStep(step + (s < 0 ? PI : 0), strideDistance / (mouse ? 2 : 1), .55);
      tx += (s * 11.93 - tx) * climb;
      ty += (-22.54 - .62 * phase.forward - ty) * climb;
    }
    const span = mouse ? 12.81 : 12.16;
    const [handX, handY] = local && open && p.action !== 'groom'
      ? clearFace(shoulderX, shoulderY, tx, ty, span, headX + (mouse ? 0 : 4.56 * x), headY, 13.6, 9.5)
      : limitReach(shoulderX, shoulderY, tx, ty, span);
    if (lead) {
      touchX += (handX - finger * sin(pitch)) * weight;
      touchY += (handY + finger * cos(pitch)) * weight;
      contacts += weight;
    }
    if (show < .12) continue;
    const palm = () => {
      c.save();
      c.translate(handX, handY);
      c.rotate(pitch);
      c.scale(show * (1 + open * .26), show);
      if (p.mittens) mitten(c, p, 0, 0, 3.06);
      else fingers(c, mouse, pad, open);
      c.restore();
    };
    if (open > .01 || travel > .01) {
      const thickness = unit(max(6.25 * open, travel)) * show;
      const len = Math.hypot(handX - shoulderX, handY - shoulderY);
      // Wrap the elbow around the cheek. Its far edge stays visible
      // between the shoulder and pads even when the face is front-on.
      const wrap = unit((shoulderY - handY - 3.2) / 7) * (1 - climb);
      const bend = -(local ? s * z : s) * min(len * .59, 2.07 + .36 * (13 - len) + 5.2 * wrap);
      c.save();
      c.translate(shoulderX, shoulderY);
      c.rotate(Math.atan2(shoulderX - handX, handY - shoulderY));
      c.scale(thickness, 1);
      c.beginPath();
      c.moveTo(-2, 0);
      c.quadraticCurveTo(bend - 2.09, .45 * len, -1.57, len);
      c.lineTo(1.57, len);
      c.quadraticCurveTo(bend + 2.09, .45 * len, 2, 0);
      c.quadraticCurveTo(0, -2.12, -2, 0);
      fill(c, fur, .83);
      c.restore();
    }
    if (local && (z < -.28 || s * x > .42)) palm();
    else hands.push(palm);
  }
  headLayer();
  face(c, p, eyes, mouse, fur, yaw, sway, tuck);
  c.restore();
  c.anchor?.('paw', touchX / contacts, touchY / contacts, 0);
  // A far hand gripping the other side of the pointer still sits over
  // the near wrist as the paws meet in front of the body.
  for (const palm of hands) palm();
  c.restore();
}
