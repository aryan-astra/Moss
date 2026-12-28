import { hasPawTarget, pawStep } from './gait.js';
import { border, luma, tint } from './look.js';
import { contactPoint } from './footing.js';
import { limitReach, rise, supportWeight } from './reach.js';
import { garment, mitten, sleeve } from './wardrobe.js';

// Maple and Boba share a short-legged gait. Local coordinates run from the
// soles at zero to the ears at -39, with the viewer just above the ground.
const { PI, abs, cos, max, min, sin, sqrt } = Math;
const tau = 2 * PI;
const sides = [-1, 1];
const ink = '#301f32';
const clamp = v => min(1, max(0, v));
const mix = (a, b, t) => a + (b - a) * t;

// The second hand crosses the body before it takes any load. During
// that swing the pointer stays attached to the first painted pad.
export function gripWeights(p, s) {
  const phase = supportWeight(p, s);
  return [min(1, phase / .64), max(0, (phase - .64) / .36)];
}

function fill(c, color, line = 0) {
  c.closePath();
  c.fillStyle = color;
  c.fill();
  border(c, line, ink);
}

function oval(c, x, y, w, h, color, line = 0, angle = 0) {
  c.beginPath();
  c.ellipse(x, y, w, h, angle, 0, tau);
  fill(c, color, line);
}

function stroke(c, color, width) {
  c.strokeStyle = color;
  c.lineWidth = width;
  c.stroke();
}

function pin(c, panda) {
  if (panda) {
    // Two folded bamboo leaves tucked behind a golden button.
    for (const s of sides) {
      c.save();
      c.rotate(s * .66);
      c.beginPath();
      c.moveTo(0, .5);
      c.quadraticCurveTo(-3.4, -2.3, 0, -6.2);
      c.quadraticCurveTo(3.6, -2.4, 0, .5);
      fill(c, s > 0 ? '#85e6a2' : '#36bb91', .66);
      c.beginPath();
      c.moveTo(0, 0);
      c.lineTo(0, -3.5);
      stroke(c, '#207c67', .48);
      c.restore();
    }
    oval(c, 0, 0, 1.26, 1.23, '#ffd66a', .6);
  } else {
    c.beginPath();
    c.moveTo(0, -5.1);
    c.lineTo(-1.21, -2.55);
    c.lineTo(-2.47, -3.45);
    c.lineTo(-2.1, -1.04);
    c.lineTo(-3.96, -1.38);
    c.lineTo(-3.48, -.21);
    c.lineTo(-4.25, .3);
    c.lineTo(-1.86, 1.44);
    c.lineTo(-2.3, 2.38);
    c.lineTo(0, 1.82);
    c.lineTo(2.3, 2.38);
    c.lineTo(1.86, 1.44);
    c.lineTo(4.25, .3);
    c.lineTo(3.48, -.21);
    c.lineTo(3.96, -1.38);
    c.lineTo(2.1, -1.04);
    c.lineTo(2.47, -3.45);
    c.lineTo(1.21, -2.55);
    fill(c, '#ff6541', .64);
    c.beginPath();
    c.moveTo(0, 2.95);
    c.lineTo(0, -2.55);
    c.moveTo(-1.92, .06);
    c.lineTo(0, 1.1);
    c.lineTo(1.92, .06);
    stroke(c, '#ffce65', .62);
  }
}

function eye(c, p, iris, panda, s) {
  const delight = max(p.purr, p.stretch);
  const shut = max(p.blink, clamp(2.3 * p.sleep), clamp(3 * delight));
  const lowContrast = !panda && p.look?.coatColor && luma(p.look.coatColor) < 60;
  const lid = panda || lowContrast ? '#fff4df' : ink;
  if (panda) {
    oval(c, .4 * s, .26, 3.78, 4.48, '#393042', 0, .64 * s);
    oval(c, .32 * s, -.37, 3.42, 3.72, '#483850', 0, .64 * s);
  } else if (p.sleep < .6) {
    c.beginPath();
    c.moveTo(s * .14, -4.93 - .46 * p.paw);
    c.quadraticCurveTo(s * 1.32, -5.6 - .46 * p.paw, s * 2.44, -4.86);
    stroke(c, '#92482e', .69);
  }
  const focus = max(p.paw, p.drag);
  const blush = iris ? 1 : max(delight, .46 * focus);
  if (blush > .01) {
    oval(c, s * 1.38, 3.78, (1.87 + .66 * delight) * blush, .86, '#ff8792');
    oval(c, s * 1.03, 3.55, .53 * blush, .23, '#ffdae2');
  }
  const { eyeSize = 1, eyeColor } = p.look || {};
  if (eyeSize !== 1) c.scale(eyeSize, eyeSize);
  if (p.dizzy > .35 && p.dizzy < 1.85) {
    c.beginPath();
    for (let i = 0; i <= 27; i++) {
      const a = i * .43 + p.time * 3;
      const r = .11 + i * .093;
      if (i) c.lineTo(r * cos(a), r * sin(a));
      else c.moveTo(r * cos(a), r * sin(a));
    }
    stroke(c, lid, .79);
    return;
  }
  if (shut > .88) {
    const lift = clamp(delight * 4);
    c.beginPath();
    c.moveTo(-2.1, .54 * lift);
    c.quadraticCurveTo(0, 1.56 - 4.5 * lift, 2.1, .54 * lift);
    stroke(c, lid, .92);
    return;
  }
  c.translate(.36 * p.gazeX, .39 * p.gazeY);
  c.scale(1 + .064 * focus, (1 - shut) * (1 + .076 * focus));
  if (iris) {
    c.beginPath();
    c.moveTo(-s * 2.57, -.84);
    c.quadraticCurveTo(0, -4.86, s * 3.02, -2.23);
    c.lineTo(s * 4.01, -2.61);
    c.quadraticCurveTo(s * 3.53, -.96, s * 2.64, -.78);
    fill(c, '#29172d');
    c.scale(2.77, 3.05);
    iris(c, p, panda ? '#4cdda6' : '#ff9c32');
  } else {
    if (lowContrast) oval(c, 0, 0, 2.56, 2.87, lid);
    oval(c, 0, 0, 2.2, 2.51, '#211526');
    if (eyeColor) {
      oval(c, 0, .02, 1.86, 2.16, eyeColor);
      oval(c, .16 * p.gazeX, -.28, 1.09, 1.43, '#211526');
    } else {
      oval(c, .2, 1.26, 1.24, .83, '#a75c38');
      oval(c, 0, -.38, 1.75, 1.8, '#211526');
    }
    oval(c, -.69, -.89, .79, .85, '#fffefa');
    oval(c, 1, .63, .38, .37, '#fffefa');
  }
}

function snout(c, p, x, z, panda, cream) {
  // The nose rolls over the silhouette a little after the far eye.
  const visible = clamp(1 + 2.24 * z);
  if (!visible) return;
  c.save();
  c.translate(x * (9.91 + 1.7 * x * x), 4.05 + .5 * p.gazeY - .75 * p.purr);
  c.scale((.67 + .33 * max(z, 0)) * visible, .44 + .56 * visible);
  oval(c, 0, 0, 4.45, 3.53, cream, c.singleOutline ? 0 : .74 * abs(x) ** 5);
  if (!panda) {
    for (const s of sides) {
      oval(c, 2.89 * s, -.64, .31, .28, '#c48554');
      oval(c, 3.39 * s, .27, .24, .23, '#c48554');
    }
  }
  c.translate(x * 1.65, -.25);
  const speak = p.action === 'speak' ? .67 + .33 * sin(4 * PI * p.time) : 0;
  const open = max(p.paw, p.purr, p.drag, speak);
  if (open > .08) oval(c, 0, .84, .95, 1.46 * open, '#fa737e', .55);
  c.beginPath();
  c.moveTo(0, -.63);
  c.lineTo(0, .36);
  c.quadraticCurveTo(-1.1, 1.58, -2.12, .53);
  c.moveTo(0, .36);
  c.quadraticCurveTo(1.1, 1.58, 2.12, .53);
  stroke(c, ink, .61);
  c.beginPath();
  c.moveTo(-1.91, -1.36);
  c.bezierCurveTo(-2.34, -3.33, 2.34, -3.33, 1.91, -1.36);
  c.quadraticCurveTo(0, 1.37, -1.91, -1.36);
  fill(c, ink);
  oval(c, -.54, -2, .67, .28, panda ? '#cfbbca' : '#ffcca2');
  c.restore();
}

function head(c, p, iris, panda, fur, cream, shade, shine, sway, fold, rear) {
  const x = cos(p.facing), z = sin(p.facing);
  const yaw = p.facing + .25 * (p.gazeY * x - p.gazeX * z) + (.12 + .2 * p.purr) * x
    + .18 * (p.turn || 0);
  // Roll toward the viewer as the chest rises, including from a back view.
  const turn = mix(cos(yaw), .21 * p.gazeX, rear);
  const front = mix(sin(yaw), 1, rear);
  const beat = (p.beat || 0) * (1 - p.sleep);
  const earX = s => s * (8.88 - 3.19 * turn * turn) - 2.42 * turn;
  const earY = s => -7.85 - 1.17 * turn * s + .76 * sway * s
    + 1.19 * max(0, sin(p.time * 2 + s)) ** 22 + 1.22 * p.sleep + .91 * fold
    - (panda ? .38 : 1.28 + .39 * s) * beat;
  c.anchor?.('head', 0, 0, 11.8);
  const { earSize = 1, earColor } = p.look || {};
  for (const s of sides) {
    const ex = earX(s), ey = earY(s);
    oval(c, ex, ey, 4.76 * earSize, 4.77 * earSize, earColor || (panda ? '#352c40' : fur), .92);
    oval(c, ex + turn * .67 * earSize, ey + .24 * earSize, 2.91 * earSize, 2.95 * earSize,
      panda ? '#634257' : '#a95240');
    oval(c, ex + turn * .7 * earSize, ey + .97 * earSize, 2.65 * earSize, 2.23 * earSize,
      panda ? '#976178' : '#ed946e');
  }
  // Round cranium, with fuller cheeks below the eyes.
  c.beginPath();
  c.moveTo(0, -10.6);
  c.bezierCurveTo(8.33, -10.6, 11.36, -6.16, 12.45, -.28);
  c.bezierCurveTo(14.12, 7.6, 7.28, 10.2, 0, 10.2);
  c.bezierCurveTo(-7.28, 10.2, -14.12, 7.6, -12.45, -.28);
  c.bezierCurveTo(-11.36, -6.16, -8.33, -10.6, 0, -10.6);
  fill(c, shade, .94);
  c.beginPath();
  c.moveTo(-12.1, .75);
  c.bezierCurveTo(-11.6, -5.5, -8.08, -10.12, 0, -10.12);
  c.bezierCurveTo(7.62, -10.12, 11, -6.28, 11.92, -.36);
  c.bezierCurveTo(13.56, 9, -11.62, 12.21, -12.1, .75);
  fill(c, fur);
  oval(c, -3.26, -8.11, 2.17, .65, shine, 0, -.24);
  oval(c, -6.34, -7.08, .57, .46, shine);
  for (const s of sides) {
    const visible = min(front * cos(.51) - s * turn * sin(.51), .76 + 1.78 * front);
    if (visible <= .005) continue;
    c.save();
    // On the way out of view, roll each patch back to the rim of the cheek.
    const radius = 10.39 - 1.72 * turn * turn + 6.05 * min(.46, max(0, -front));
    c.translate(radius * (turn * cos(.51) + s * front * sin(.51)), -.13 + .68 * turn * s - .44 * rear);
    c.scale(sqrt(visible), min(1, 3.71 * sqrt(visible)));
    eye(c, p, iris, panda, s);
    c.restore();
  }
  snout(c, p, turn, front, panda, cream);
  if (iris) {
    const visible = clamp((front + .47 * turn + .17) * 1.65);
    if (visible > .01) {
      c.save();
      c.translate(earX(-1) + 1.67, earY(-1) + .88);
      c.rotate(-.44 + .12 * sway);
      c.scale(visible * .91, visible * .91);
      pin(c, panda);
      c.restore();
    }
  }
}

// The limb contour follows the line between shoulder and wrist. A heel
// pivot keeps the toes flat on the ground as the shoulder rolls above them.
function leg(c, p, ax, ay, fx, fy, reach, color, panda, fore, x, shadow, bend) {
  const dx = fx - ax, dy = fy - ay;
  const length = sqrt(dx * dx + dy * dy);
  const thick = fore ? 3.64 : 4.28;
  const flex = clamp(1 - length / 14);
  const elbow = (fore ? -1 : 1) * x * (.8 + 2.61 * flex) * (1 - reach) + bend;
  const wrist = elbow * (fore ? .54 : -.37);
  c.save();
  c.translate(ax, ay);
  c.rotate(Math.atan2(-dx, dy));
  c.beginPath();
  c.moveTo(-thick, -.4);
  c.bezierCurveTo(-thick - .66, length * .22, -3.92 + elbow, length * .28, -3.64 + elbow, length * .46);
  c.bezierCurveTo(-3.45 + elbow, length * .66, -3.14 + wrist, length * .62, -2.9, length);
  c.quadraticCurveTo(0, length + 3.65, 2.92, length);
  c.bezierCurveTo(3.14 + wrist, length * .62, 3.45 + elbow, length * .66, 3.64 + elbow, length * .46);
  c.bezierCurveTo(3.92 + elbow, length * .28, thick + .5, length * .22, thick, -.4);
  if (panda || reach > .07) c.bezierCurveTo(thick - .44, -4.92, -thick + .64, -4.92, -thick, -.4);
  if (!c.singleOutline) stroke(c, ink, 1.65);
  if (!panda && reach <= .07) c.bezierCurveTo(thick - .94, -2.68, -thick + .64, -2.68, -thick, -.4);
  fill(c, color);
  c.clip();
  c.beginPath();
  c.moveTo(-thick + .25, .51);
  c.quadraticCurveTo(-thick + .63 + 1.5 * elbow, length * .76, 1.89, length * .91);
  c.lineTo(-2.54, length);
  c.quadraticCurveTo(-thick + .12 + 1.5 * elbow, length * .72, -thick + .25, .51);
  fill(c, shadow);
  if (fore && p.outfit) sleeve(c, p, 0, 0, thick, length, elbow);
  c.restore();
}

// A broad rump supports the narrower chest. The belly drops into the
// haunches on the downbeat while the feet stay in the same ground plane.
function barrel(c, bx, by, w, h, chest, fur, shade, panda) {
  c.save();
  c.translate(bx, by);
  c.beginPath();
  c.moveTo(chest, -h);
  c.bezierCurveTo(w * .79 + chest, -h, w * 1.04, -.34 * h, w, .22 * h);
  c.bezierCurveTo(.95 * w, .89 * h, .55 * w, h, 0, h);
  c.bezierCurveTo(-.55 * w, h, -.95 * w, .89 * h, -w, .22 * h);
  c.bezierCurveTo(-1.04 * w, -.34 * h, -.79 * w + chest, -h, chest, -h);
  fill(c, shade, .96);
  c.clip();
  oval(c, 0, -1.55, w - .44, h - (panda ? 1.1 : .72), fur);
  c.restore();
}

function toes(c, fx, fy, angle, reach, sock, panda) {
  c.save();
  c.translate(fx, fy);
  c.rotate(angle);
  c.scale(1 + .22 * reach, 1 + .49 * reach);
  c.beginPath();
  c.moveTo(-3.65, .09);
  c.bezierCurveTo(-3.65, -1.8, -1.85, -2.75, 0, -2.75);
  c.bezierCurveTo(1.85, -2.75, 3.65, -1.8, 3.65, .09);
  c.bezierCurveTo(3.65, 2.55, 2.06, 2.72, 1.24, 2.41);
  c.quadraticCurveTo(0, 3.01, -1.24, 2.41);
  c.bezierCurveTo(-2.06, 2.72, -3.65, 2.55, -3.65, .09);
  fill(c, sock, c.singleOutline ? 0 : (panda ? .5 : .66) + .15 * reach);
  if (panda) oval(c, -1.22, -1.58, 1.04, .42, '#594b65', 0, -.28);
  if (reach > .03) {
    c.save();
    c.scale(reach, reach);
    const pad = panda ? '#ffa5b4' : '#d86754';
    c.beginPath();
    c.moveTo(0, 1.58);
    c.bezierCurveTo(-3.36, 2.23, -1.98, -.34, 0, -.34);
    c.bezierCurveTo(1.98, -.34, 3.36, 2.23, 0, 1.58);
    fill(c, pad);
    for (let i = -1; i <= 1; i++) oval(c, i * 1.84, -1.42 + .47 * abs(i), .7, .69, pad);
    oval(c, -.67, .35, .44, .17, '#ffdfcb', 0, -.42);
    c.restore();
  } else {
    for (const s of sides) {
      c.beginPath();
      c.moveTo(s * 1.24, 2.41);
      c.quadraticCurveTo(s * 1.42, 1.94, s * 1.14, 1.51);
      stroke(c, ink, .52);
    }
  }
  c.restore();
}

export function drawBear(c, p, eyes, pet) {
  const panda = pet === 'boba';
  const natural = panda ? '#fff8e9' : eyes ? '#db8952' : '#c5804e';
  const coat = p.look?.coatColor;
  const fur = coat || natural;
  const shade = tint(panda ? '#ded4d7' : eyes ? '#b56342' : '#a45e40', coat, natural);
  const shine = tint(panda ? '#ffffff' : '#f0ae75', coat, natural);
  const shadow = panda ? '#2c2439' : tint('#af6340', coat, natural);
  const cream = panda ? '#fffef8' : '#ffdaa0';
  const { time, stride, travel, sprint, sleep, stretch, drag, paw, side, curl } = p;
  const { climb = 0, lift = 0, jump = 0, turn = 0, push = 0,
    strideDistance = 24 + 24 * sprint } = p;
  const rear = rise(p);
  const beat = (p.beat || 0) * (1 - sleep);
  const x = cos(p.facing), z = sin(p.facing);
  const tuck = max(sleep, curl);
  const sit = p.sit * (1 - tuck) * (1 - stretch);
  const seated = sit * clamp(z * 1.43) * (panda ? 1 : .68);
  const bow = stretch * (1 - tuck);
  // Waving is a high, open gesture. A tap winds up, drives the shoulder
  // over the wrist, then lets the paw spring back as the pressure releases.
  const flourish = p.action === 'wave' || p.action === 'dance' || p.action === 'groom'
    || p.action === 'build' || p.action === 'kick' || p.action === 'pounce' || p.action === 'jump';
  const tap = flourish ? 0 : paw * (1 - climb);
  const press = max(drag, tap);
  const hasAim = hasPawTarget(p);
  const timed = p.attack != null && (hasAim || p.attack > 0 || lift > 0);
  const contact = max(drag, min(tap, timed ? p.attack : tap * tap));
  const wind = min(press, (timed ? 1 : 2.54) * (press - contact));
  // A nearby cursor can be inside the face. Finish the stroke just beyond
  // the cheek on the same bearing instead of covering an eye with the pad.
  const clearance = hasAim ? max(1, 18.2 / max(3, Math.hypot(p.aimX, p.aimY))) : 1;
  const targetX = hasAim ? p.aimX * clearance : side * 16.2 + 2.73 * p.gazeX;
  const targetY = hasAim ? p.aimY * clearance : 1.58 + 12 * p.gazeY;
  const lean = (contact - .65 * wind) * targetX / 6.45;
  const dip = (targetY * .1 + .69) * contact - 1.68 * wind;
  const pair = side ? 0 : min(gripWeights(p, -1)[0], gripWeights(p, 1)[0]);
  const liftChest = rear * (panda ? 2.39 : 3.14);
  const show = flourish && !side ? paw : 0;
  const sway = sin(stride - (panda ? .24 : 0)) * travel;
  const spring = (.5 - .5 * cos(stride * 2 - .6)) * travel;
  const bob = spring * (panda ? 1.13 + 1.5 * sprint : 1.54 + 1.91 * sprint) + 1.46 * show;
  const breath = .47 * sin(time * (panda ? 2.04 : 2.39));
  const track = 1 - .63 * sit - .67 * curl - .32 * sleep;
  const span = (track + .11 * sprint * travel * cos(stride + .55)) * (1 - .81 * rear - .48 * climb);
  const bx = -2.05 * span * x + (panda ? 1.54 : .99) * sway * z + .66 * lean
    + .77 * turn * z - 4.68 * sleep * z + 2.54 * x * climb;
  const by = -13.17 - bob + 2.34 * sit + 4.62 * sleep - breath - liftChest + .34 * dip
    + (panda ? .81 : .31) * beat;
  const w = (panda ? 11.11 : 10.53) + 4.3 * x * x * span + .95 * tuck + .6 * sit + .29 * beat;
  const h = 8.86 + .94 * sit + .88 * curl - 1.6 * sleep + .36 * breath + .77 * liftChest + 1.84 * climb;
  const rump = bx - (w - .9) * x + z * (turn + .92 * sway);
  const wag = by - 2.87 - .87 * sway - .83 * sin(4.4 * time) - z * 3.15;
  c.save();
  c.lineJoin = c.lineCap = 'round';
  const distance = max(1, sqrt(targetX * targetX + targetY * targetY));
  const aim = targetX / max(8, distance);
  const axisX = sqrt(max(0, 1 - aim * aim));
  const palms = [];
  let touchX = 0, touchY = 0, contacts = 0;
  function limbs(near) {
    for (const end of sides) for (const s of sides) {
      const fore = end > 0;
      const depth = end * z - s * x;
      const chosen = fore && (!side || s === side);
      const [support, load] = chosen ? gripWeights(p, s) : [0, 0];
      const grab = press * support;
      const brace = fore ? rear * (1 - support) : 0;
      const active = chosen && flourish ? paw : 0;
      const reach = max(active, grab, brace, fore ? climb : 0);
      // The shoulder tucks into the flank as the paw passes behind it.
      // Keep each foot opaque and on the same trajectory through the turn.
      const layer = mix(depth, end, rear) + 1.8 * reach + (fore ? 0 : 2.47 * seated);
      if ((grab > .05 || layer > -.13) !== near) continue;
      // Boba rocks onto the opposite shoulder before the hind foot lifts.
      const phase = stride + (s === 1 ? PI - (panda ? 1.84 : 2.37) * sprint : 0)
        + (fore ? 0 : panda ? 2.49 + .36 * sprint : 2.94);
      const drive = travel * (1 - tuck) * (1 - jump);
      const step = pawStep(phase, strideDistance, (panda ? .55 : .51) - .245 * sprint);
      const strideX = drive * step.forward;
      const high = step.lift * drive;
      const axis = end * 6.04 * span;
      const across = s * (4.77 + .7 * high + (fore ? 1.5 * sleep : 2.48 * sit + 3.07 * seated));
      const shoulder = (6.23 + 2.24 * rear) * s * (1 - .53 * abs(aim)) + 5.51 * aim;
      let ax = bx + mix((axis + 1.4) * x + (across + (fore ? .87 : -.49) * s) * z,
        fore ? mix(s * 6.73, shoulder, grab) : s * 5.28, max(grab, brace, fore ? 0 : rear));
      const fold = 3.15 * clamp(1 - 1.69 * abs(layer + .13));
      let ay = by + mix(depth - end * (2.16 * sit - 2.2 * bow) - 1.96 * active + fold,
        -1.72 - 1.08 * rear + pair * s * aim * 1.78, max(grab, brace));
      const forward = end * (6.64 * track - 2.6 * jump) + 1 + (fore ? 6.61 * bow + 3.5 * sleep : -2 * bow);
      const stance = fore ? 0 : rear;
      const tx = mix(forward * x + (across + 4.11 * end * sleep) * z, 5.78 * s, stance)
        + strideX * x - (fore ? 1.42 * p.purr + .77 * seated : 0) * s;
      const ty = -3.12 + .18 * (forward * z - across * x) * (1 - stance) + .62 * strideX * z
        - high * (3.4 + 1.25 * sprint) - 7.4 * curl - 2.2 * lift * (1 - tap) - 4.9 * jump
        - (fore ? 5.29 * seated : .65 * seated);
      const wave = p.action === 'groom' ? 9.27 : 16.44;
      let fx = mix(tx, s * (wave + 1.64 * sin(time * 12)) + x, active);
      let fy = mix(ty, -21.2 - 1.65 * sin(time * 9.1 + s), active)
        - (fore ? 13.7 * climb + 4 * p.purr : 0);
      if (p.plant) [fx, fy] = contactPoint(p, fore, s, fx, fy, step.lift, 1, reach > 0);
      if (climb) {
        // The excursion phase is signed. Each full cycle covers 72 native
        // units, so -forward cancels the wall's travel in either direction.
        const toward = p.wallSide || (x < 0 ? -1 : 1);
        const wall = pawStep(stride + (s > 0 ? PI : 0) + (fore ? 0 : .45 * tau), 72 / 2.36, .54);
        ax = mix(ax, bx + toward * (fore ? 5.41 : 1.1), climb);
        ay = mix(ay, by + (fore ? -5.71 : 4.33), climb);
        fx = mix(fx, toward * (14.3 - 4.82 * wall.lift), climb);
        fy = mix(fy, (fore ? -24 : -9) - wall.forward, climb);
      }
      fx = mix(fx, bx + s * 4.23, brace);
      fy = mix(fy, by + 4.7, brace);
      if (grab) {
        // Start at the breast, then swing around the cheek. When the other
        // paw joins, both pads rotate around their common point of contact.
        const spread = pair * (hasAim ? 3.9 : 13.83);
        const crown = mix(8.73, 3.32, pair);
        const px = targetX * (1 - .39 * rear) + s * axisX * mix(spread, crown, rear);
        const py = targetY - 18 + s * spread * aim;
        const land = contact * support;
        fx = mix(fx, px, land) + (6.42 * s - .12 * targetX) * wind * support;
        fy = mix(fy, py, land) - (panda ? 10.61 : 12.38) * wind * support;
        fx += 9.24 * s * clamp((-py - 23) / 11) * sin(PI * land);
      }
      if (fore && reach)
        [fx, fy] = limitReach(ax, ay, fx, fy, panda ? 17.92 : 18.36);
      else if (climb) [fx, fy] = limitReach(ax, ay, fx, fy, 17.84);
      const color = panda ? near ? '#3a3047' : '#292239' : near ? fur : shade;
      const sock = panda ? color : near ? cream : '#e7b684';
      const tilt = .44 * drive * x * step.roll + .42 * reach * s + grab * (.014 * targetX - .35 * s)
        + seated * s * (fore ? -.16 : .31);
      // The humerus rolls behind the cheek. Only the palm overlaps the head.
      const bend = reach * (clamp((ay - fy) / 12) * -(4.77 + 2.63 * rear) * s - (fx - ax) * .13);
      leg(c, p, ax, ay, fx, fy, reach, color, panda, fore, x, shadow, bend);
      if (fore && reach > .05) palms.push({ fx, fy, tilt, reach, sock, ax, ay });
      else if (fore && p.mittens) mitten(c, p, fx, fy, 3.34, tilt);
      else toes(c, fx, fy, tilt, fore ? 0 : .93 * seated, sock, panda);
      const weight = 1 - max(reach, jump, lift * (1 - tap), climb, curl,
        fore ? max(seated, p.purr) : 0, clamp(high * 3));
      c.anchor?.('foot', fx, fy + 3.12, weight);
      if (chosen) {
        touchX += fx * load;
        touchY += fy * load;
        contacts += load;
      }
    }
  }
  limbs(false);
  oval(c, rump, wag, 3.43, 3.28, fur, .9);
  barrel(c, bx, by, w, h, .52 * lean + x * span, fur, shade, panda);
  const front = mix(z, 1, rear);
  if (front > 0) oval(c, bx + 5.81 * x * (1 - rear), by + 1.65, 6.23 * sqrt(front), 5.74 + rear, cream);
  if (panda) {
    // The dark shoulder marking wraps into the near foreleg on a turn.
    c.save();
    c.beginPath();
    c.ellipse(bx, by, w - .48, h - .48, 0, 0, tau);
    c.clip();
    c.translate(bx + 5.21 * span * x, by - 3.8);
    c.rotate(.33 * x + .07 * sway);
    oval(c, 0, 0, 5.07 + 6.28 * front * front, 4.6, '#3a3047');
    c.restore();
  }
  if (p.outfit) garment(c, p, bx, by + .46, w, h, .048 * lean, front);
  limbs(true);
  c.anchor?.('paw', touchX / contacts, touchY / contacts, 0);
  if (front < 0) {
    c.save();
    c.globalAlpha = clamp(-3 * front);
    oval(c, rump, wag, 3.43, 3.28, fur, .9);
    c.restore();
  }

  // On a vertical climb keep the nose behind the pads' track.
  const hx = (8.53 * span + 2.69 * bow + 1.19 * push - 7.18 * climb) * x
    + ((panda ? 1.72 : 1.22) * sway + 4.68 * sleep - 1.15 * turn) * z + .56 * p.gazeX;
  const hy = -24.78 - .65 * sit - .8 * bob - breath + .84 * (z - .92)
    + 2.49 * sprint + 12.75 * sleep + 7.1 * curl + 7.46 * bow
    + p.purr * (1.09 + .55 * sin(time * 10)) + .44 * p.gazeY + (panda ? 1.16 : .23) * beat;
  c.save();
  // Reserve room for the ears on an uphill lunge or an abrupt about-face.
  const neck = max(1, sqrt((hx + lean) ** 2 + (hy + dip + 18) ** 2) / 11.71);
  c.translate((hx + lean) / neck, (hy + dip + 18) / neck - 18);
  c.rotate(.048 * lean);
  c.rotate(p.tilt - .14 * x + (panda ? .115 : .078) * sway * z + .22 * sleep
    + .13 * x * sprint + .12 * p.purr * sin(time * 8) + .087 * x * push);
  const squash = .034 * (spring - .5 * travel) + .064 * sleep + .025 * p.purr + .04 * contact - .038 * wind;
  const size = eyes ? 1.04 : 1;
  c.scale(size + squash, size - squash);
  head(c, p, eyes, panda, fur, cream, shade, shine, sway, contact - .36 * wind, rear + .34 * climb);
  c.restore();
  for (const arm of palms) {
    if (p.mittens) mitten(c, p, arm.fx, arm.fy, 3.34 + .68 * arm.reach,
      Math.atan2(arm.ax - arm.fx, arm.fy - arm.ay));
    else toes(c, arm.fx, arm.fy, arm.tilt, arm.reach, arm.sock, panda);
  }
  c.restore();
}
