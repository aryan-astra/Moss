import { hasPawTarget, pawStep } from './gait.js';
import { luma, tint } from './look.js';
import { contactPoint } from './footing.js';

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
  if (line) {
    c.lineWidth = line;
    c.stroke();
  }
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
  const tip = -13.5 + 3.25 * spring + 6.4 * tuck - 2 * p.drag + 3.45 * p.sprint;
  // Keep the outer loop inside the sticker even at full stretch in a turn.
  const trail = min(30 - swing, max(-30 - swing, -4.8 * x * p.sprint + 2.21 * z * spring));
  c.beginPath();
  c.moveTo(center - 4 * x, y + 4);
  c.bezierCurveTo(swing * .45, -2, swing, -2 + 2 * wave, swing + trail, tip);
  c.bezierCurveTo(swing + trail, tip - 5, .72 * swing + trail, tip - 4,
    .78 * swing + trail, tip - 1.2);
  c.lineWidth = 2.78;
  c.stroke();
  c.save();
  c.strokeStyle = rosy;
  c.lineWidth = 1.38;
  c.stroke();
  c.restore();
}

// Rounded roots and individually springing points keep the silhouette soft.
// The inner rows trail the outside row as Bramble curls into a ball.
function quills(c, p, x, bob, tuck, base) {
  // Resolve the palette once for all three rows of spines.
  const coat = p.look?.coatColor;
  const warm = tint('#ab653a', coat, bramble);
  const cool = tint('#975237', coat, bramble);
  const dark = tint('#85472e', coat, bramble);
  const glint = tint('#e4995d', coat, bramble);
  const ripple = .09 * sin(p.time * 3) + .14 * bob + .22 * p.purr + .15 * p.paw;
  const point = (angle, r) => [sin(angle) * r, -cos(angle) * r];
  const lean = (.082 + .047 * p.sprint) * x - .06 * ripple + .06 * (p.turn || 0);
  c.scale(1, .96);
  const step = tau / 18;
  const tip = a => 16.5 + sin(5 * a + 2 * p.time) * .36 + tuck + ripple * cos(3 * a)
    + .66 * cos(9 * a) - .92 * x * sin(a) * p.sprint;
  c.beginPath();
  c.moveTo(...point(-step / 2, 14.4));
  for (let i = 0; i < 18; i++) {
    const a = i * step;
    c.quadraticCurveTo(...point(a - .08, 15.9), ...point(a - lean, tip(a)));
    c.quadraticCurveTo(...point(a + .17, 16), ...point(a + step / 2, 14.4));
  }
  fill(c, base);
  for (let row = 0; row < 3; row++) {
    const count = 18 - row * 5;
    for (let i = 0; i < count; i++) {
      const a = (i + .5 * (row % 2)) * tau / count;
      const length = row ? 14.8 - 4.4 * row + .4 * cos(a * 4) : tip(a) - .98;
      c.save();
      c.rotate(a - lean);
      c.translate(0, -length);
      c.rotate(-.18 * x + ripple * .32 + .13 * sin(a * 3 + p.time * 3));
      c.beginPath();
      c.moveTo(0, 0);
      c.quadraticCurveTo(-2.9, 2.3, -2.1, 4.72);
      c.quadraticCurveTo(.2, 6.74, 2.82, 4.12);
      c.quadraticCurveTo(2, .73, 0, 0);
      fill(c, cos(a) > -.3 ? (i % 2 ? warm : cool) : dark, 0);
      c.beginPath();
      c.moveTo(0, .15);
      c.quadraticCurveTo(-.88, 1.1, -1.14, 2.45);
      c.lineTo(.85, 1.64);
      fill(c, glint, 0);
      c.restore();
    }
  }
  for (const s of sides) {
    oval(c, 1.87 * s, 1.33 * s, 1.46, 2.26, tint('#9b5839', coat, bramble), 0, -.64 * s);
    oval(c, 1.94 * s, 1.33 * s - .89, .62, .97, tint('#d88c57', coat, bramble), 0, -.64 * s);
  }
}

function ears(c, p, mouse, x, z, fur, anime, sway, tuck) {
  const { earColor, earSize = 1 } = p.look || {};
  for (const s of sides) {
    const twitch = max(0, cos(2.34 * p.time + s * .56)) ** 28;
    const flop = tuck + .57 * twitch + .2 * sway + .39 * p.purr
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
      oval(c, .18 * w * x, .18, w * .75 * pink, h * .75, mouse ? '#e98782' : '#da805c', .48);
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
  c.translate(x * (9.45 + sniff), 3.7 + .65 * p.gazeY - .24 * sniff);
  c.scale(reveal, reveal);
  oval(c, -.52 * x, .05, 4.36, 3.39, cream, 0);
  if (mouse) {
    for (const s of sides) {
      const f = unit(z + .48 + s * x);
      if (!f) continue;
      for (const dy of sides) {
        const y = .48 + .83 * dy;
        arc(c, 3.63 * s, y, (3.63 + 5.5 * f) * s, y + dy * 1.4,
          (3.63 + 8.63 * f) * s, 2.87 * dy + .36 * sniff + .58, .43);
      }
    }
  }
  const grin = max(p.purr, p.paw, p.drag * .64, p.action === 'speak' ? .72 + .28 * sin(4 * PI * p.time) : 0);
  c.translate(1.06 * x, -.46);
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
  const sniff = (.4 + .6 * max(0, sin(2 * p.time))) * sin(16 * p.time) * (1 - tuck);
  ears(c, p, mouse, x, z, fur, iris, sway, tuck);
  // Bramble's cream mask slides around the dome. At the back only
  // the ring of quills and ear tips remain in view.
  const width = mouse ? 1 : (1 - .28 * x * x) * unit(1 + 2.24 * min(0, z));
  if (!mouse) c.translate((6.4 + 12 * max(0, -z)) * x, 1.2);
  c.anchor?.('head', 0, 0, 10.2);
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
function mitten(c, mouse, pad, open) {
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
  const x = cos(facing), z = sin(facing);
  const tuck = max(sleep, curl);
  // Pipkin takes two quick steps per cycle. Bramble plants each foot longer.
  const step = mouse ? 2 * p.stride : p.stride;
  const sway = travel * sin(step);
  const bob = travel * (.78 - .78 * cos(step * 2 - .49)) * (mouse ? 1.15 : .89);
  const breath = .46 * sin(2.86 * time) + p.purr * .43 * sin(13 * time);
  const hover = max(lift, drag);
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
  const center = -.94 * x + (mouse ? .71 : 1.17) * sway * z + 1.26 * lean + .83 * turn * z;
  const belly = -14.41 + 2.61 * sit + 3.38 * sleep - .84 * bob - 4.3 * curl
    + .34 * breath + .79 * hit * dy - .56 * wind;
  const headY = (mouse ? -23.28 : -21.1) - bob + breath + 1.55 * sprint
    + 8.81 * sleep + 2.3 * curl - 1.62 * stretch + 1.3 * p.purr
    + hit * (.47 + 1.24 * dy) - .85 * wind;
  const headX = center + ((mouse ? 3.2 + 1.95 * sprint : 1.15) + push) * x
    + .52 * p.gazeX + 1.1 * lean - 1.22 * turn * z;
  const raise = max(stretch, p.side ? 0 : paw, hover * .55);
  const yaw = facing + .15 * (p.gazeY * x - p.gazeX * z) + .58 * x * raise + .19 * turn;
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
      - 7 * curl - 1.4 * sleep - 4.53 * jump + hover * (.45 + s * sin(time * 8));
    if (p.plant) [heel, sole] = contactPoint(p, 0, s, heel, sole, phase.lift);
    const pitch = .55 * x * drive * phase.roll - .15 * s * z * sit + jump * s * .5;
    const stance = 1 - max(unit(kick * 3), jump, lift, climb, curl, sleep);
    const rootX = center + s * 3.87 * z, rootY = belly + 3.8;
    const kneeX = (rootX + heel) * .5 + x * (2.7 + 2.54 * kick);
    c.anchor?.('foot', heel, sole + 2.47, stance);
    c.save();
    c.beginPath();
    c.moveTo(rootX, rootY);
    c.quadraticCurveTo(kneeX, (rootY + sole) * .5 - kick * 2.42, heel - .91 * x, sole);
    c.lineWidth = 5.1;
    c.stroke();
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
    c.scale(1 + .069 * sprint, .965 - .15 * sleep);
    quills(c, p, x, bob, tuck, base);
    c.restore();
  }
  c.save();
  c.translate(center, belly);
  c.rotate(.071 * sway + .12 * x * sprint + .09 * lean + .09 * x * push);
  const w = 9.4 + .8 * sit + sprint + 1.26 * tuck;
  const h = 9.95 - sit - sleep * 2.52 - 1.67 * curl;
  const chest = mouse ? 1 : unit(1 + z * 2.53);
  if (chest > .01) {
    c.translate(9.5 * (1 - chest) * x, 0);
    c.scale(chest, sqrt(chest));
    oval(c, 0, 0, w, h, fur);
    const bib = unit(.65 + 1.84 * z);
    if (bib > .01) oval(c, 3.91 * x, 1.3, 6.4 * bib * (1 - .25 * x * x), h - 2.06,
      mouse ? cream : '#ffda97', 0);
  }
  c.restore();

  for (const f of feet) foot(c, f.heel, f.sole, f.pitch, mouse, pad, f.stance);
  if (mouse && z < -.12) {
    c.save();
    c.globalAlpha = unit(-3.14 * (z + .12));
    tail(c, p, x, z, center, belly, tuck);
    c.restore();
  }
  c.save();
  c.translate(headX, headY - 1.03 * sleep);
  c.rotate(tilt);
  if (eyes) c.scale(1.05, 1.05);
  face(c, p, eyes, mouse, fur, yaw, sway, tuck);
  c.restore();

  // Keep screen-left and screen-right independent of yaw. The striking
  // hand comes around the cheek even if the body is facing away.
  const hands = [];
  let touchX = 0, touchY = 0, contacts = 0;
  for (const s of (p.side < 0 ? [1, -1] : sides)) {
    const lead = !p.side || s === p.side;
    const tap = lead ? strike : drag;
    const punch = lead ? hit : drag;
    const liftPaw = max(lead ? paw : 0, stretch, lift * .66 * (1 - strike), climb * (.7 + .3 * sway * s));
    const open = max(liftPaw, tap);
    const show = max(unit(1 + 3.78 * z + 1.19 * x * s), unit(open * 3.6));
    const swing = cos(step - .41) * travel * s;
    const armX = center + s * (5.2 + 1.13 * travel + 1.07 * p.purr) * (1 - .58 * x * x)
      + (3.18 + 4.59 * swing) * x;
    const armY = belly + 1.53 + 1.47 * s * sway + 1.8 * sleep
      + 3.85 * curl + 1.22 * travel + .74 * p.purr;
    const extend = liftPaw * (2 - liftPaw);
    const groom = p.action === 'groom';
    const wave = (groom ? 6.8 : 14.12) + 1.32 * sin(time * 12 + s);
    const raisedX = armX + (center + s * wave - armX) * extend;
    const raisedY = armY + (-20.8 - 3.31 * climb - armY) * liftPaw - 3.74 * wind * tap;
    const upward = max(0, -dy);
    const cross = 8.62 * max(0, -s * dx);
    // Spread a pair perpendicular to the aim, then follow with the shoulder.
    const pair = p.side ? drag : 1;
    const goalX = tracking ? aimX + s * pair * (distance <= 1 ? 1 : -dy) * 3.84 : 14.73 * s + 1.94 * dx;
    const goalY = tracking ? -18 + aimY + s * pair * dx * 3.84 : -15.9 + 2.61 * dy;
    const rootX = center + s * 6.1 + x * (1.67 + 1.11 * swing) - 2.37 * s * x * x;
    const rootY = belly - .57 + 1.73 * sleep - 1.26 * open;
    let shoulderX = rootX + punch * ((1.58 + cross) * dx - s + 2.33 * s * upward);
    let shoulderY = rootY + punch * (3.05 - 4.72 * upward);
    const span = Math.hypot(goalX - shoulderX, goalY - shoulderY);
    const follow = punch * (1 - min(1, 18.25 / max(1, span)));
    shoulderX += (goalX - shoulderX) * follow;
    shoulderY += (goalY - shoulderY) * follow;
    const length = Math.hypot(goalX - shoulderX, goalY - shoulderY);
    const ux = length ? (goalX - shoulderX) / length : s;
    const uy = length ? (goalY - shoulderY) / length : 0;
    const reach = length - 3.06;
    const handX = raisedX + (shoulderX + ux * reach - raisedX) * punch;
    const handY = raisedY + (shoulderY + uy * reach - raisedY) * punch;
    const lifted = s * (.34 + 1.88 * liftPaw - .31 * sway);
    const delta = Math.atan2(-ux, uy) - lifted;
    const angle = lifted + punch * Math.atan2(sin(delta), cos(delta));
    if (lead) {
      touchX += handX - 3.06 * sin(angle);
      touchY += handY + 3.06 * cos(angle);
      contacts++;
    }
    if (show < .12) continue;
    hands.push({ handX, handY, show, angle, open });
    if (open > .01 || travel > .01) {
      const thickness = unit(max(6.25 * open, travel)) * show;
      c.beginPath();
      c.moveTo(shoulderX, shoulderY);
      const bend = (shoulderX + handX) * .5 + (1.62 + 6.3 * punch * upward) * s;
      const elbow = (handY + shoulderY) * .5 + 3.12 + punch * (1.61 - 3.22 * dy);
      c.quadraticCurveTo(bend, elbow, handX, handY);
      c.lineWidth = 4.77 * thickness;
      c.stroke();
      c.strokeStyle = fur;
      c.lineWidth = 3.16 * thickness;
      c.stroke();
      c.strokeStyle = ink;
    }
  }
  c.anchor?.('paw', touchX / contacts, touchY / contacts, 0);
  // A far hand gripping the other side of the pointer still sits over
  // the near wrist as the paws meet in front of the body.
  for (const { handX, handY, show, angle, open } of hands) {
    c.save();
    c.translate(handX, handY);
    c.rotate(angle);
    c.scale(show * (1 + open * .26), show);
    mitten(c, mouse, pad, open);
    c.restore();
  }
  c.restore();
}
