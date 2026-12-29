import { clearFace, limitReach, localHand, rise, supportWeight } from './reach.js';
import { garment, mitten, sleeve } from './wardrobe.js';
import { hasPawTarget, pawStep } from './gait.js';
import { wallStep } from './felines.js';
import { hounds } from './hounds.js';
import { border, luma, tint } from './look.js';

const { PI, abs, atan2, cos, hypot, max, min, sin, sqrt } = Math;
const sides = [-1, 1];
const clamp = value => min(1, max(0, value));
const mix = (a, b, t) => a + (b - a) * t;
const ink = '#2b1b27';
const milk = '#fff2d9';
const tan = '#ee995b';

function fill(c, color, width = 0) {
  c.closePath();
  c.fillStyle = color;
  c.fill();
  border(c, width);
}

function oval(c, x, y, w, h, color, width) {
  c.beginPath();
  c.ellipse(x, y, w, h, 0, 0, 2 * PI);
  fill(c, color, width);
}

// The hip starts the wag. The arc and the tip follow slightly later.
function tail(c, p, fur, hip, x, z, rest) {
  const brushy = fur.tail === 'brush' || fur.tail === 'feather';
  const beat = p.time * fur.wag + p.travel * sin(p.stride) * .55;
  const awake = 1 - max(p.sleep, p.curl, p.doze || 0);
  const swing = awake * (sin(beat) + .48 * p.travel * sin(p.stride - .95));
  const sweep = 13 + 3 * p.sprint + swing * 1.8;
  const dx = -x * sweep + z * ((brushy ? 3 : 6) * swing - 11 * rest - 4 + 4 * min(0, z)
    + 4 * (p.turn || 0));
  let dy = (fur.name === 'wolf' ? 1 : brushy ? -6 : -12)
    + 4 * p.sprint + 3.7 * swing + 5 * rest + 4 * p.sleep - 2.2 * awake * (p.beat || 0);
  if (fur.name === 'rocky') dy += (8 + 5 * rest) * (1 - p.curl);
  if (p.climb) dy += (9 + 1.48 * swing - dy) * p.climb;
  const len = hypot(dx, dy);
  const w = brushy ? (fur.name === 'ember' ? 5.6 : 4.31) : fur.tail === 'whip' ? 1.5 : 2.5;
  c.save();
  c.translate(hip[0] - x * 2.5, hip[1] - .8);
  c.rotate(atan2(dy, dx));
  const span = fur.tail === 'short' ? .62 : fur.tail === 'whip' ? .81 : 1;
  c.scale(span * (5 + 14 * Math.tanh(len / 14)) / 16 * (1 - .31 * p.curl), 1);
  const bend = dx / max(2, len) * (brushy ? 1.1 : 3.3) + 1.1 * awake * sin(beat - 1.15);
  const tip = .88 * bend - 1.65 * awake * sin(beat - 1.85);
  if (fur.tail === 'curl') {
    const plume = fur.name === 'spitz';
    const width = plume ? 6.35 : 3.22;
    const arch = Math.tanh(dx / 4);
    c.beginPath();
    c.moveTo(-1, 0);
    c.bezierCurveTo(6, 0, 13.5, 4.8 * arch, 13.5, -3 * arch);
    c.bezierCurveTo(13.5, -10.3 * arch, 5, -10.8 * arch, 7.3, (plume ? -3 : -4.56) * arch);
    if (!c.singleOutline) {
      c.lineWidth = width + 1.74;
      c.stroke();
    }
    c.lineWidth = width;
    c.strokeStyle = fur.coat;
    c.stroke();
    if (plume) {
      c.beginPath();
      c.moveTo(12.9, -3.1 * arch);
      c.bezierCurveTo(12.6, -8 * arch, 7.28, -7.8 * arch, 7.3, -3 * arch);
      c.quadraticCurveTo(7.47, -.94 * arch, 10.29, -1.75 * arch);
      c.lineWidth = 1.12;
      c.strokeStyle = fur.shade;
      c.stroke();
    }
    c.restore();
    return;
  }
  function brush() {
    if (fur.tail === 'feather') {
      c.quadraticCurveTo(16.72, bend - w, 18.61, .11);
      c.lineTo(15.34, 1.35);
      c.lineTo(16.35, 2.48);
      c.quadraticCurveTo(12.82, bend + w, 10, bend + w);
    } else if (brushy) {
      c.bezierCurveTo(13.5, bend - w, 15.7, tip - 1.7, 18.7, -.64);
      c.bezierCurveTo(17.8, 1.45, 14.23, bend + w, 10, bend + w);
    } else {
      c.bezierCurveTo(14, bend - w, 16.1, tip - 1.22, 17.5, -1.38);
      c.quadraticCurveTo(18.6, 1.1, 16.21, 1.62);
      c.quadraticCurveTo(13.1, tip + w, 10, bend + w);
    }
  }
  function outline() {
    c.beginPath();
    c.moveTo(-1, -1.6);
    c.bezierCurveTo(1, -w * .83, 5, bend - w, 10, bend - w);
    brush();
    c.bezierCurveTo(5, bend + w * 1.2, 1, 2.5, -1, 1.6);
    c.quadraticCurveTo(-2.1, 0, -1, -1.6);
  }
  outline();
  fill(c, fur.coat);
  c.beginPath();
  c.moveTo(10, bend - w);
  brush();
  c.quadraticCurveTo(9.4, bend + w * .45, 8.54, bend + .8);
  c.lineTo(10.56, bend + .55);
  c.quadraticCurveTo(9.35, bend - w * .49, 10, bend - w);
  fill(c, fur.name === 'wolf' ? fur.dark : fur.name === 'retriever' ? '#ffdf92'
    : fur.name === 'dachshund' || fur.name === 'rocky' ? fur.shade : milk);
  if (!c.singleOutline) {
    outline();
    c.lineWidth = .96;
    c.stroke();
  }
  c.restore();
}

// Local y points from the shoulder to the pad. Shape the elbow and hock
// through one open contour so the coat flows right into the chest.
function leg(c, p, fur, fore, far, root, foot, reach, angle, x, side, arch, depth) {
  const dx = foot[0] - root[0], dy = foot[1] - root[1];
  const length = hypot(dx, dy);
  const scale = 1 - .15 * depth;
  const width = (fore ? 2.58 : 3.13) * fur.paw * scale;
  const socks = fur.name === 'ember' ? fur.dark : fur.name === 'dachshund' ? tan
    : fur.name === 'pug' || fur.name === 'retriever' || fur.name === 'rocky' ? (far ? fur.shade : fur.coat)
    : far ? '#e7cab2' : milk;
  const fold = max(0, 1 - length / (12.5 + fur.height));
  const walk = (fore ? -1 : 1) * x * (1.21 + 2.95 * fold);
  // An elevated elbow swings out past the cheek. Reduce the bend as the
  // arm extends, with the wrist turning inward to catch the pointer.
  const cross = clamp(-side * dx / 8);
  const hinge = mix(side * min(0, dy) * .17 * (1 - cross) - (.22 + .12 * cross) * dx,
    -side * (13.17 * fur.head - 3.26) + .29 * dx, arch);
  const bend = min(1, length / 5) * (walk + (hinge - walk) * reach);
  const shoulder = length * (.19 - .26 * arch);
  const before = length * (.29 - .21 * arch);
  const elbow = length * (.46 - .16 * arch);
  const after = length * .62;
  const hock = (fore ? .55 + .26 * arch : -.41) * bend;
  const joint = (fore ? 2.15 : 2.42) * fur.paw * scale;
  const wrist = 1.74 * fur.paw * scale;
  c.save();
  c.translate(...root);
  c.rotate(atan2(-dx, dy));
  c.beginPath();
  // As the forearm curls around the cheek, fan its boundaries along
  // the bend. A constant horizontal offset would pinch at both ends.
  const sweep = arch * side * .79;
  const forearm = (.73 + .085 * arch) * length;
  const socket = -sweep * width * .7;
  const upper = width * (1 - .58 * arch);
  c.moveTo(socket - upper, -.25 - sweep * width);
  c.bezierCurveTo(-width + .48 * arch * bend, shoulder - sweep * width,
    bend - joint - .39, before - sweep * joint, bend - joint, elbow);
  c.bezierCurveTo(bend - joint + .18, after + sweep * joint,
    hock - wrist, forearm + sweep * wrist, -wrist, length + sweep * wrist);
  c.lineTo(wrist, length - sweep * wrist);
  c.bezierCurveTo(hock + wrist, forearm - sweep * wrist,
    bend + joint + .18, after - sweep * joint, bend + joint, elbow);
  c.bezierCurveTo(bend + joint + .39, before + sweep * joint,
    width + .48 * arch * bend, shoulder + sweep * width, socket + upper, -.25 + sweep * width);
  // The far socket is hidden by the torso. On the near side, taper the
  // two lines into the fur instead of encircling the shoulder in ink.
  if (reach) {
    const cap = -.25 - 2.67 * reach * (1 - arch);
    c.bezierCurveTo(socket + upper + 3.25 * sweep, cap + sweep * width,
      socket - upper + 3.25 * sweep, cap - sweep * width, socket - upper, -.25 - sweep * width);
  }
  c.fillStyle = far ? fur.shade : fur.coat;
  c.fill();
  border(c, .82);
  c.save();
  c.clip();
  if (reach && !far && c.singleOutline) {
    // A shallow inner shadow separates the arm from matching cheek fur.
    c.lineWidth = 1.45 * reach;
    c.strokeStyle = fur.shade;
    c.stroke();
  }
  c.beginPath();
  const seam = length * (fur.name === 'ember' ? .52 : .69 + .08 * arch);
  const edge = 10 + 10 * arch;
  c.moveTo(-edge, seam - .64);
  c.quadraticCurveTo(.7 * bend, seam + 1.45, edge, seam - .64);
  c.lineTo(edge, length + 1 + arch);
  c.lineTo(-edge, length + 1 + arch);
  fill(c, socks);
  // Clip the extra fabric across the shoulder on a tight overhead bend.
  if (p.outfit && arch) sleeve(c, p, socket, -3.65 * arch, width + 5.28 * arch, length + 4 * arch, bend, far);
  c.restore();
  if (p.outfit && fore && !arch) sleeve(c, p, 0, 0, width, length, bend, far);
  c.restore();

  // Turn the cuff toward the wrist while the palm faces the viewer.
  if (p.mittens && fore && reach) {
    const wristAngle = atan2(-dx, dy) - side * .97 * arch;
    angle += atan2(sin(wristAngle - angle), cos(wristAngle - angle)) * reach;
  }
  return { socks, angle, scale };
}

function pawPad(c, p, fur, fore, foot, { socks, angle, scale }, reach, x) {
  if (p.mittens && fore) {
    mitten(c, p, foot[0], foot[1], (2.6 + .72 * reach) * fur.paw * scale, angle);
    return;
  }
  c.save();
  c.translate(...foot);
  c.rotate(angle);
  c.scale(fur.paw * (1 + .14 * reach) * scale, (1 + .44 * reach) * scale);
  // Three scalloped toes share one soft sole. The flattening at the
  // bottom meets the pressure anchor at 2.57 including its outline.
  c.beginPath();
  c.moveTo(-2.83, .25);
  c.bezierCurveTo(-2.83, -2.72, 2.83, -2.72, 2.83, .25);
  c.quadraticCurveTo(2.92, 2.41, .93, 2.04);
  c.quadraticCurveTo(0, 2.32, -.93, 2.04);
  c.quadraticCurveTo(-2.92, 2.41, -2.83, .25);
  fill(c, socks, .8);
  if (reach && c.singleOutline) {
    c.lineWidth = .47 * reach;
    c.strokeStyle = fur.shade;
    c.stroke();
  }
  const pad = max(0, min(1, (reach - .1) * 1.4));
  if (pad > 0) {
    c.globalAlpha = pad;
    const pads = fur.name === 'ember' ? '#ffa393' : '#e87b87';
    c.beginPath();
    c.moveTo(0, 1.28);
    c.bezierCurveTo(-2.9, 1.9, -1.03, -.18, 0, -.13);
    c.bezierCurveTo(1.03, -.18, 2.9, 1.9, 0, 1.28);
    fill(c, pads);
    for (const s of [-1, 0, 1]) oval(c, s * 1.35, -.99 + .38 * abs(s), .48, .5, pads);
  }
  if (pad < 1) {
    c.globalAlpha = 1 - pad;
    for (const s of sides) {
      c.beginPath();
      c.moveTo(.93 * s, 2.04);
      c.quadraticCurveTo(1.12 * s + .35 * x, 1.54, s + .45 * x, .95);
      c.lineWidth = .4;
      c.stroke();
    }
  }
  c.restore();
}

function body(c, hip, chest, fur, sit) {
  const dx = chest[0] - hip[0], dy = chest[1] - hip[1];
  const d = hypot(dx, dy) * .5, r = fur.chest + .4 * sit;
  const up = dx / max(1, d * 2);
  c.save();
  c.translate(hip[0] + .5 * dx, hip[1] + .5 * dy);
  c.rotate(atan2(dy, dx));
  // Blend the tucked waist into the round haunch and deep chest.
  c.beginPath();
  c.moveTo(-d, -r);
  c.bezierCurveTo(-.44 * d, -r + .87 - up, .48 * d, -r - .6, d, -r);
  c.bezierCurveTo(d + 8.72, -r, d + 8.72, r, d, r);
  c.bezierCurveTo(.42 * d, r + .46, -.48 * d, r - .87 - up, -d, r);
  c.bezierCurveTo(-d - 8.44, r, -d - 8.44, -r, -d, -r);
  fill(c, fur.coat, .94);
  c.save();
  c.clip();
  // Let each marking follow the back through a turn. The amount of
  // flank showing vanishes gradually as the spine points into depth.
  c.scale(1, up < 0 ? -1 : 1);
  c.globalAlpha = abs(up);
  if (fur.name === 'terrier') {
    oval(c, -d + 3, -3.08, 3.7, 2.84, fur.dark);
    oval(c, -d + 7.36, -2, 1.06, 1.33, fur.dark);
  } else if (fur.name === 'pip') {
    oval(c, -d, -r + .09, 4.91, 4.05, fur.shade);
  } else if (fur.name === 'wolf') {
    // A dark mantle with a pointed guard-hair fringe.
    c.beginPath();
    c.moveTo(-d - 6, -r);
    c.lineTo(d + 3, -r);
    c.quadraticCurveTo(d - 1, -1.25, d - 4, -.43);
    c.lineTo(d - 3.5, -2.21);
    c.quadraticCurveTo(-d, -.53, -d - 6, -r);
    fill(c, fur.dark);
  } else if (fur.name === 'collie') {
    c.beginPath();
    c.moveTo(d - 4.68, -r);
    c.bezierCurveTo(d, -4, d - 6, 2.86, d - 4, r);
    c.lineTo(d + 4, r);
    c.lineTo(d + 5, -r);
    fill(c, milk);
  }
  c.beginPath();
  c.moveTo(-d - 4.76, 2.92);
  c.bezierCurveTo(-d + .3, 5.15, .43 * d, 1.57, d + 4.09, 3.2);
  c.quadraticCurveTo(d + 3.14, r - .41, d, r - .41);
  c.bezierCurveTo(.42 * d, r, -.48 * d, r - 1.36 - abs(up), -d, r - .41);
  c.quadraticCurveTo(-d - 3.51, r - .65, -d - 4.76, 2.92);
  fill(c, fur.name === 'dachshund' ? tan : fur.shade);
  c.restore();
  c.restore();
}

function ear(c, p, s, fur, x, z) {
  const { earSize = 1, earColor } = p.look || {};
  const outer = earColor || (fur.name === 'spitz' ? fur.coat : fur.dark);
  const flick = max(0, sin(p.time * 2 + s * 1.7)) ** 22 + .86 * (p.beat || 0);
  const lag = ((1 - p.sprint) * sin(2 * p.stride - .85) + p.sprint * sin(p.stride - .85)) * p.travel;
  c.save();
  if (fur.ears === 'flop') {
    // One ear pricks up. Its longer partner bends at the crest and
    // trails the head by half a step as the puppy bounds.
    const fold = .5 + .5 * s * z;
    const droop = 2.7 * fold + .85 * lag - .8 * flick;
    c.translate(s * (4.39 + 1.07 * abs(z)) - 1.84 * x, -6.2 - .94 * s * x);
    c.scale(s * earSize, earSize);
    c.rotate(.08 + .18 * flick + .28 * p.sleep - s * x * (.34 * p.sprint + .16 * lag));
    c.beginPath();
    c.moveTo(-3.53, -.6);
    c.quadraticCurveTo(-1.72, -7.97, .51, -8.36 + fold);
    c.bezierCurveTo(3.06, -9.13 + fold, 7.37, -2.21, 7.22, .23 + droop);
    c.quadraticCurveTo(6.6, 3.79 + droop, 1.55, -2.47 + .73 * droop);
    c.lineTo(1.09, .15);
    c.fillStyle = earColor || fur.coat;
    c.fill();
    border(c, .94);
    c.beginPath();
    c.moveTo(1.55, -2.47 + .73 * droop);
    c.quadraticCurveTo(2.25, -4.74, .78, -5.79);
    c.quadraticCurveTo(3.74, -5.01, 6.24, .55 + droop);
    c.quadraticCurveTo(5.53, 1.25 + droop, 1.55, -2.47 + .73 * droop);
    fill(c, tint(fur.shade, earColor, fur.coat));
  } else if (fur.ears === 'point' || fur.ears === 'tip') {
    c.translate(s * (3.4 + 2.18 * abs(z)) - x, -4.5);
    c.scale(s * earSize, earSize * (fur.name === 'spitz' ? .73 : .955));
    c.rotate(.07 + .14 * flick + p.sleep * .7 + p.curl * .42 + p.purr * .23
      - s * x * (.34 * p.sprint + .09 * lag));
    c.beginPath();
    c.moveTo(-4.55, -.38);
    c.quadraticCurveTo(-2.3, -5.5, 1.6, -10.42);
    c.bezierCurveTo(3.1, -12.2, 4.33, -11.1, 4.46, -.4);
    c.quadraticCurveTo(4.6, 3.2, -4.55, -.38);
    fill(c, outer, .94);
    if (z > -.35) {
      c.globalAlpha = min(1, (z + .35) * 2.5);
      c.beginPath();
      c.moveTo(-2.65, -1);
      c.lineTo(2.08, -8.2);
      c.quadraticCurveTo(3.08, -5.2, 2.99, -.15);
      fill(c, '#f69b80');
      c.beginPath();
      c.moveTo(-2.5, -1.14);
      c.lineTo(.35, -5.27);
      c.lineTo(.79, -3.3);
      c.lineTo(2.17, -4.3);
      c.lineTo(3.12, 1.1);
      fill(c, milk);
    }
    if (fur.ears === 'tip') {
      c.beginPath();
      c.moveTo(.12, -8.58);
      c.quadraticCurveTo(2.23, -13.4, 4.18, -10.1);
      c.quadraticCurveTo(6.06 + lag, -6.48, 3.8, -5.68 + flick);
      c.quadraticCurveTo(2.89, -6.59, .12, -8.58);
      fill(c, tint(fur.coat, earColor, fur.dark), .82);
    }
  } else if (fur.ears === 'fold') {
    c.translate(s * (5.76 + 1.28 * abs(z)) - x * 2.1, -6);
    c.scale(s * earSize, earSize * (fur.name === 'pug' ? .74 : 1));
    c.rotate(-.09 + .22 * flick + .23 * lag + s * x * .53 * p.sprint);
    c.beginPath();
    c.moveTo(-2, 0);
    c.quadraticCurveTo(1.58, -5.11, 5.33, -1.4);
    c.quadraticCurveTo(6.72, .41, 5.66, 4.31);
    c.quadraticCurveTo(4.91, 7.27, 3.1, 5.16);
    c.quadraticCurveTo(2.02, 3.4, -2, 0);
    fill(c, outer, .9);
    c.beginPath();
    c.moveTo(-.36, .12);
    c.quadraticCurveTo(1.53, -2.35, 4.38, -.62);
    c.quadraticCurveTo(2.13, -1.3, -.36, .12);
    fill(c, tint(fur.name === 'pug' ? '#916963' : '#e58f4e', earColor, fur.dark));
  } else {
    const wrap = sin(PI * min(1, max(0, s * x) / .52));
    // In profile, keep an enlarged far ear behind the cheek during a bow.
    const tuck = 10 * max(0, earSize - 1) * max(0, s * x);
    c.translate(s * (5.44 + 2.45 * abs(z) + 1.76 * wrap - tuck) - 2.34 * x, -5.45);
    c.scale(s * earSize * (.97 - .12 * abs(z)) * (fur.name === 'retriever' ? 1.22 : 1),
      earSize * (fur.name === 'dachshund' ? 1.34 : fur.name === 'retriever' ? .91 : 1));
    c.rotate(-.18 - .17 * flick - .16 * p.purr - .32 * p.drag
      + .21 * lag + s * x * (.79 * p.sprint + .11 * lag) + .16 * p.sleep);
    c.beginPath();
    c.moveTo(-1.31, .5);
    c.bezierCurveTo(-1.31, -3.84, 3.31, -3.95, 4.19, 1);
    if (fur.name === 'retriever') {
      c.bezierCurveTo(5.81, 7.1, 5.26, 9.3, 6.21, 10.52);
      c.lineTo(4.36, 9.81);
      c.quadraticCurveTo(4.26, 11.66, 2.9, 12.51);
      c.lineTo(2.67, 11.24);
      c.lineTo(1.2, 12.31);
    } else c.bezierCurveTo(5.81, 7.1, 4.6, 12.31, 1.2, 12.31);
    c.bezierCurveTo(-3.17, 12.18, -2.42, 8.23, -1.31, .5);
    fill(c, outer, .94);
    c.beginPath();
    c.moveTo(.18, -.19);
    c.quadraticCurveTo(2.02, -4.37, 3.25, 1.69);
    c.quadraticCurveTo(1.68, -.71, .18, -.19);
    fill(c, tint(fur.shade, earColor, fur.dark));
  }
  c.restore();
}

function eye(c, p, iris, fur, fox, s, yaw) {
  const angle = yaw - s * .49;
  const depth = sin(angle);
  if (depth <= .01) return;
  const height = max(0, 1 - max(p.blink, p.sleep * 1.96, p.purr * 3, p.stretch * 1.55));
  c.save();
  c.translate((8.15 - 1.31 * cos(yaw) ** 2) * cos(angle) + .36 * p.gazeX, -.4 - depth * .36 + .62 * p.gazeY);
  c.scale(sqrt(depth), 1);
  if (fur.name === 'rocky') {
    c.translate(0, -1.05);
    c.scale(height < .25 || p.dizzy > .35 ? 1 : .61, 1.04);
  }
  if (iris) oval(c, s * .82, 2.87, 1.49, .73, '#fa8690');
  else if (!fox && fur.name !== 'pug') oval(c, s * 1.06, 2.11, 1.17, .52, '#f9857777');
  if (!fox && fur.name !== 'pug' && fur.name !== 'rocky') {
    oval(c, -.18 * s, -3.28 + p.purr * .6, 1.06, .55, fur.name === 'dachshund' ? tan : milk);
  }
  const { eyeSize = 1, eyeColor, coatColor } = p.look || {};
  if (eyeSize !== 1) c.scale(eyeSize, eyeSize);
  const lowContrast = coatColor && luma(coatColor) < 60 && fur.name !== 'wolf';
  if (lowContrast) {
    if (height < .25 || p.dizzy > .35) c.strokeStyle = milk;
    else if (!iris) oval(c, 0, 0, 2.19, 2.37 * height, milk);
  }
  if (fur.name === 'pug') {
    c.scale(1.23, 1.23);
    oval(c, 0, 0, 2.22, 2.37, fur.dark);
    if (height > .25) oval(c, 0, 0, 1.95, 2.03 * height, milk);
  }
  if (!iris && !eyeColor && height > .25 && (fur.name === 'collie' || fur.name === 'wolf' || fur.name === 'dachshund')) {
    oval(c, 0, 0, 1.97, 2.19 * height, fur.eye);
  }
  if (p.dizzy > .35 && p.dizzy < 1.85) {
    c.beginPath();
    c.moveTo(-1.25, -1.25);
    c.lineTo(1.25, 1.25);
    c.moveTo(1.25, -1.25);
    c.lineTo(-1.25, 1.25);
    c.lineWidth = .96;
    c.stroke();
  } else if (height < .25) {
    c.beginPath();
    c.moveTo(-1.8, .34);
    c.quadraticCurveTo(0, p.purr ? -2.2 : 1.87, 1.8, .34);
    c.lineWidth = .94;
    c.stroke();
  } else if (iris) {
    if (fox) {
      c.beginPath();
      c.moveTo(0, -2.1 * height);
      c.quadraticCurveTo(2 * s, -1.07 * height, 3 * s, -2.25 * height);
      c.quadraticCurveTo(2.36 * s, -.15, 1.17 * s, .17);
      fill(c, ink);
    }
    c.scale(2.08, 2.33 * height);
    iris(c, p, fur.eye);
  } else {
    c.scale(1, height);
    if (eyeColor) {
      oval(c, 0, 0, 1.82, 2.01, eyeColor, .36);
      oval(c, .12 * p.gazeX, -.17, .92, 1.22, ink);
    } else oval(c, 0, 0, 1.7, 1.94, ink);
    oval(c, -.47, -.63, .56, .56, '#fff');
    oval(c, .66, .7, .23, .23, milk);
  }
  c.restore();
}

function muzzle(c, p, fur, x, z) {
  if (z < -.51) return;
  const show = min(1, 2 * (z + .51));
  const speak = p.action === 'speak' ? .67 + .33 * sin(4 * PI * p.time) : p.yawn || p.speech || 0;
  const awake = 1 - max(p.sleep, p.doze || 0);
  const pant = max(speak, p.purr, .8 * p.paw, p.travel * (.82 + .18 * sin(12 * p.time))) * (1 - p.sleep);
  c.save();
  const pug = fur.name === 'pug', fox = fur.name === 'ember';
  const rocky = fur.name === 'rocky';
  const long = fur.name === 'dachshund' || fur.name === 'wolf' || rocky;
  const color = pug ? fur.dark : fur.name === 'dachshund' ? tan
    : fur.name === 'retriever' ? '#ffe197' : milk;
  c.translate(x * (pug ? 6.4 : 7.05 + 2.31 * x * x + (long ? 1.22 : 0)), 3.57 + .86 * p.gazeY);
  c.scale(show * (1 - .11 * x * x), show * (1 - .13 * x * x));
  const w = fox ? 4.05 : 5.04;
  const rim = .89 * max(0, 2.12 * x * x - 1.12);
  if (rocky) {
    // Carry the round end of the snout out from the cheek in profile.
    c.translate(x * 1.4, .46);
    c.beginPath();
    c.moveTo(-4.43 - x * 3, -2.1);
    c.bezierCurveTo(-3.53 - x * 3, -4.55, 3.53 - x * 3, -4.55, 4.43 - x * 3, -2.1);
    c.bezierCurveTo(6.42, 3.42, 2.74, 5.02, 0, 5.02);
    c.bezierCurveTo(-2.74, 5.02, -6.42, 3.42, -4.43 - x * 3, -2.1);
    fill(c, tint('#fff2ae', p.look?.coatColor, '#ffeb91'), c.singleOutline ? 0 : rim);
  } else {
    oval(c, 0, 0, w, pug ? 3.93 : 3.13, color, c.singleOutline ? 0 : rim);
    oval(c, -2 * x, -.22 * rim, w, 3.13, color);
  }
  c.translate(x * (rocky ? 1.26 : fox ? 2.45 : 2.61), -.21 * x * x);
  if ((pant > .05 || (pug && awake > .02)) && (!fox || speak)) {
    c.save();
    c.translate(0, .64);
    c.rotate(.12 * sin(12 * p.time) - .2 * x);
    // The pug already has its tongue out at rest. Use the remaining travel.
    c.scale(1, max(pant, pug ? (.7 + .3 * (p.speech || 0)) * awake : .01));
    c.beginPath();
    c.moveTo(-1.23, 0);
    c.bezierCurveTo(-1.6, 4.13, 1.6, 4.13, 1.23, 0);
    fill(c, '#ff7c8d', .63);
    c.restore();
  }
  c.beginPath();
  c.moveTo(0, -.62);
  c.lineTo(0, .49);
  c.moveTo(-1.88, .63);
  c.quadraticCurveTo(-.96, 1.68, 0, .49);
  c.quadraticCurveTo(.96, 1.68, 1.88, .63);
  c.lineWidth = .63;
  if (pug) c.strokeStyle = '#f3a580';
  c.stroke();
  if (rocky) {
    c.translate(0, .27);
    c.scale(1.68, 1.45);
  }
  c.beginPath();
  c.moveTo(-1.54, -1.14);
  c.bezierCurveTo(-1.95, -2.93, 1.95, -2.93, 1.54, -1.14);
  c.quadraticCurveTo(0, 1.24, -1.54, -1.14);
  fill(c, rocky ? '#211b2b' : ink);
  oval(c, -.43, -1.76, .51, .28, '#fff');
  c.restore();
}

// Paint in the cranium's clip so markings disappear around the far cheek.
function markings(c, fur, x, z) {
  c.save();
  c.clip();
  c.globalAlpha = .23;
  oval(c, -2.51 + .75 * x, -8.97, 6.16, 1.42, '#fff9ed');
  if (z < -.48) {
    c.restore();
    return;
  }
  c.globalAlpha = min(1, (z + .48) * 2.42);
  if (fur.name === 'wolf' || fur.name === 'ember') {
    c.beginPath();
    c.moveTo(-12, 0);
    c.quadraticCurveTo(-5, 1, x * 6.6, 3.63);
    c.quadraticCurveTo(5, 1, 12, 0);
    c.lineTo(12, 10);
    c.lineTo(-12, 10);
    fill(c, milk);
  }
  if (fur.name === 'wolf') {
    c.translate(x * 6.48, 0);
    c.scale(1 - .37 * x * x, 1);
    for (const s of sides) {
      c.beginPath();
      c.moveTo(.58 * s, 4.4);
      c.bezierCurveTo(2.68 * s, .82, 3.22 * s, -5.32, 9.72 * s, -6.41);
      c.quadraticCurveTo(7.52 * s, -2, 11.84 * s, 4.48);
      fill(c, milk);
    }
    c.beginPath();
    c.moveTo(-6.91, -9.63);
    c.quadraticCurveTo(-1.62, -6.38, 0, -2.18);
    c.quadraticCurveTo(1.62, -6.38, 6.91, -9.63);
    fill(c, fur.dark);
  } else if (fur.name === 'terrier') {
    oval(c, 4.86 * x - 5.68 * z, -3.34, 4.48, 6.71, fur.dark);
    oval(c, 4.86 * x + 7.88 * z, -6.77, 3.14, 3.66, fur.dark);
  } else if (fur.name === 'collie') {
    c.translate(7 * x, 0);
    c.scale(1 - .46 * x * x, 1);
    c.beginPath();
    c.moveTo(-2.87, -10);
    c.bezierCurveTo(-3.54, -4.9, .76, -1.92, -2.18, .15);
    c.quadraticCurveTo(-4.52, 2.67, -10.46, 2.98);
    c.quadraticCurveTo(-6.84, 4.2, -6.62, 9.35);
    c.lineTo(10.57, 9.19);
    c.quadraticCurveTo(6.34, 4.74, 11.44, 2);
    c.quadraticCurveTo(1.27, 2.5, 1.09, -.72);
    c.quadraticCurveTo(.96, -6.78, 2.25, -10);
    fill(c, '#fff9ed');
  } else if (fur.name === 'pug') {
    c.translate(5.2 * x, -4.2);
    c.scale(1 - .48 * x * x, 1);
    c.strokeStyle = fur.shade;
    c.lineWidth = .84;
    c.beginPath();
    c.moveTo(-4.8, -.85);
    c.quadraticCurveTo(-2.82, -1.87, 0, 1.23);
    c.quadraticCurveTo(2.82, -1.87, 4.8, -.85);
    c.moveTo(-2.41, -2.32);
    c.quadraticCurveTo(0, -.72, 2.41, -2.32);
    c.stroke();
  } else if ((fur.name === 'ember' || fur.name === 'pip') && z > .19) {
    c.translate(x * 5.68, -5.49);
    c.scale((z - .19) / .81, 1);
    const fox = fur.name === 'ember';
    c.beginPath();
    c.moveTo(0, -2.58);
    c.lineTo(fox ? 1.53 : 1.03, 0);
    c.lineTo(0, fox ? 2.42 : 4.2);
    c.lineTo(fox ? -1.53 : -1.03, 0);
    fill(c, milk);
  }
  c.restore();
}

function face(c, p, fox, fur, iris, head, yaw, nod) {
  const x = cos(yaw), z = sin(yaw);
  const scale = fur.head * (iris ? 1.07 : 1) * (1 - .09 * x * x * (1 - p.sit));
  c.save();
  c.translate(...head);
  c.rotate(nod);
  c.scale(scale * (fur.name === 'rocky' ? .89 : 1), scale * (fur.name === 'pug' ? .92 : 1));
  c.anchor?.('head', 0, 0, 9.8, x);
  const upright = fur.ears === 'point' || fur.ears === 'tip';
  for (const s of sides) if (upright || s * x > .22) ear(c, p, s, fur, x, z);
  c.beginPath();
  c.moveTo(-9.32, .04);
  c.bezierCurveTo(-9.1, -12.68, 9.1, -12.68, 9.32, .04);
  if (upright) {
    c.lineTo(11.37, -.68);
    c.quadraticCurveTo(11.47, 1.56, 9.53, 2.86);
    c.lineTo(10.75, 3.12);
    c.bezierCurveTo(7.46, 10.66, -7.46, 10.66, -10.75, 3.12);
    c.lineTo(-9.53, 2.86);
    c.quadraticCurveTo(-11.47, 1.56, -11.37, -.68);
  } else {
    c.bezierCurveTo(9.77, 11.6, -9.77, 11.6, -9.32, .04);
  }
  fill(c, fur.coat, .97);

  markings(c, fur, x, z);
  muzzle(c, p, fur, x, z);
  for (const s of sides) eye(c, p, iris, fur, fox, s, yaw);
  if (!upright) for (const s of sides) {
    if (s * x <= .22) ear(c, p, s, fur, x, z);
  }
  c.restore();
}

function collar(c, fur, iris, neck, x, z, sway) {
  const fox = fur.name === 'ember' || fur.name === 'wolf';
  if (fox && !iris) return;
  c.save();
  c.translate(...neck);
  c.rotate(.14 * x - .06 * sway);
  const fabric = fox ? '#22b8ab' : fur.name === 'spitz' || fur.name === 'retriever' ? '#2473c5'
    : fur.name === 'collie' || fur.name === 'dachshund' ? '#319679'
    : fur.name === 'rocky' ? '#bd3626' : iris ? '#c53f5b' : '#a82b36';
  oval(c, 0, 0, 6.46, 2.53, fabric, .81);
  if (z > -.35) {
    c.translate(4.7 * x, 2.36);
    c.rotate(.24 * sway + .12 * x);
    c.scale(min(1, 2.9 * (z + .35)), 1);
    if (fur.name === 'rocky') {
      oval(c, 0, -.68, .74, .86, '#ffcb53', .42);
      oval(c, 0, 1.03, 1.63, 1.77, '#2674be', .71);
      oval(c, -.44, .45, .52, .4, '#b9edff');
    } else if (fox) {
      c.beginPath();
      c.moveTo(-3.91, -.83);
      c.lineTo(-.4, 3.65);
      c.lineTo(3.91, -.83);
      fill(c, fabric, .71);
      oval(c, 0, .45, .77, .77, '#ffe78a');
    } else if (iris) {
      c.beginPath();
      for (let i = 0; i < 10; i++) {
        const a = i * PI / 5, r = i % 2 ? 1.27 : 2.39;
        if (!i) c.moveTo(0, -r);
        else c.lineTo(r * sin(a), -r * cos(a));
      }
      fill(c, '#ffcf45', .69);
      oval(c, -.43, -.31, .59, .43, '#fff7bb');
    } else {
      oval(c, 0, 0, 1.9, 1.9, '#ffbc35', .74);
      oval(c, -.55, -.65, .64, .49, '#fff7bb');
    }
  }
  c.restore();
}

// Aim both pads at the same point. Reserving the distance between each
// socket and its pad offset keeps the midpoint reachable by both limbs,
// including when the body is turned away from a sideways tug.
function grip(chest, fur, pointX, high, tx, ty) {
  const across = 2.86 * fur.paw;
  const roll = pointX * 1.38 * (1 - high);
  const dx = across * cos(roll), dy = across * sin(roll);
  const room = fur.span - hypot(3.26 - dx, dy);
  const [x, y] = limitReach(chest[0], chest[1] + .67, tx, ty, room);
  return { x, y, dx, dy };
}

// Arc around the cheek before closing on the target. When a second paw
// joins a grip, the first pad slides aside just enough to make room.
function swat(p, foot, root, side, weight, show, high, fur, head, tx, ty, hold) {
  const tracking = !show && hasPawTarget(p);
  const touch = tracking ? min(weight, max(p.drag, p.attack ?? weight)) : 0;
  const pair = hold ? supportWeight(p, -side) : 0;
  let targetX = tx + side * 2.8 * high, targetY = ty;
  if (hold) {
    targetX += (hold.x + side * hold.dx - targetX) * pair;
    targetY += (hold.y + side * hold.dy - targetY) * pair;
  }
  const groom = p.action === 'groom';
  const wave = p.sweep ?? sin(10 * p.time + side);
  const swing = p.action === 'dance' ? sin(p.stride * .5) * side : wave;
  const strike = show ? 0 : max(p.attack ?? weight, p.drag);
  const [out, up] = localHand(p, side, root[0], root[1],
    groom ? 2.45 : show ? (9.76 + 1.91 * swing) * fur.head : 6.5 + 4.48 * strike,
    groom ? 4.3 : show ? 6.38 + 1.4 * swing : 3.26 + 7.33 * strike,
    groom ? -6.38 : show ? -6.82 + 1.82 * swing : -6.1 + 4.1 * strike);
  const u = foot[0] + (out - foot[0]) * weight + (targetX - out) * touch
    + side * 8.81 * high * sin(PI * touch);
  const v = foot[1] + (up - foot[1]) * weight + (targetY - up) * touch - 2.1 * sin(PI * weight);
  if (tracking || groom) return limitReach(root[0], root[1], u, v, fur.span);
  return clearFace(root[0], root[1], u, v, fur.span, head[0], head[1], 11.86 * fur.head, 9.9 * fur.head);
}

export function drawCanid(c, p, eyes, pet) {
  const fox = pet === 'ember';
  const natural = hounds[pet][eyes ? 'anime' : 'original'];
  const coat = p.look?.coatColor;
  // Keep breed markings, collars and socks separate from the dyed coat.
  const fur = coat ? { ...natural, coat, shade: tint(natural.shade, coat, natural.coat) } : natural;
  const { time, travel, sprint, curl, drag, paw, lift = 0, climb = 0,
    turn = 0, push = 0, jump = 0, strideDistance = 24 + sprint * 24 } = p;
  const quick = pet === 'dachshund' || pet === 'pug' || pet === 'terrier';
  const stride = p.stride * (quick ? 2 : 1);
  const x = cos(p.facing), z = sin(p.facing);
  const show = p.action === 'wave' || p.action === 'dance' || p.action === 'groom'
    || p.action === 'build' || p.action === 'jump' || p.action === 'pounce' || climb > 0;
  const attack = show ? 0 : max(paw, drag);
  const gx = p.gazeX + x * .19, gy = p.gazeY * 1.8 + z * .18;
  const gaze = max(.46, hypot(gx, gy));
  const aimX = gx / gaze, aimY = gy / gaze;
  const sleep = p.sleep * (1 - curl);
  const gather = max(curl, sleep);
  const bow = p.stretch * (1 - gather);
  const sit = p.sit * (1 - gather) * (1 - bow);
  const run = travel * (1 - gather) * (1 - climb);
  const swing = run * sin(stride), bound = sprint * run;
  const spring = run * (.5 - .5 * cos(2 * stride - .63));
  const bounce = spring * (1.05 + sprint * (fox || pet === 'collie' ? 2.3 : 1.62))
    * (quick ? .66 : 1)
    + (p.side ? 0 : 1.1 * paw * (1 - abs(p.supportPaw || 0))) + .76 * lift;
  // Lift the chest with each syllable while the feet stay planted.
  const speech = p.action === 'speak' ? sin(4 * PI * time) : 0;
  const breath = sin(time * (fox ? 2.41 : 2.8)) * (.47 - .23 * run) + .68 * speech;
  const spine = (1 - .59 * sit - .67 * curl - .28 * sleep) * fur.length;
  const length = spine + bound * ((quick ? .08 : .18) * cos(stride + .52));
  const height = fur.height * (1 - gather) * (1 - .42 * sit);
  // The spine flexes around the fixed foot tracks. Only the torso bobs.
  const project = (along, across, up) => [
    along * x - across * z,
    .22 * (along * z + across * x) - up - bounce,
  ];
  // A roll gathers the feet towards the pivot. Keep the back high enough
  // that the cheeks don't hide the tucked paws on the inverted frames.
  const hip = project(-6.51 * length, -.65 * swing - 1.3 * turn, 11.87 + height + 1.45 * bound * cos(stride)
    - 4.69 * sit - 5.35 * sleep + 1.33 * curl + 1.73 * bow - push);
  const chest = project(5.8 * length + push, .64 * swing + turn, 12.9 + height + breath
    - 5.13 * sleep + 1.66 * curl - 4.4 * bow + 1.27 * sit - 1.07 * bound * cos(stride));
  const head = project(6.2 * length + 4.78 * spine / fur.length + 1.8 * bow + push,
    .76 * swing + turn, 23.6 + height + breath
    - 1.85 * sprint - 13.9 * sleep - 2.68 * curl - 9.15 * bow + .94 * sit + .58 * paw + .25 * climb);
  // Let the weight move first. The pelvis stays over the hind paws as
  // the spine rotates upright. Both shoulder sockets remain in the bib.
  const distance = max(1, hypot(p.aimX || 0, p.aimY || 0));
  const targeted = !show && hasPawTarget(p);
  const intent = targeted ? max(drag, p.attack ?? paw) : 0;
  const pointX = targeted ? p.aimX / max(8, distance) : 0, pointY = targeted ? p.aimY / distance : 0;
  const lead = p.side || p.supportPaw || 0;
  const vertical = clamp((-pointY - .42) / .46) * clamp(-(p.aimY || 0) / 10);
  const high = targeted ? max(rise(p), vertical * vertical * (3 - 2 * vertical) * intent) : 0;
  const raise = attack * (1 - run);
  const lean = attack * (2.15 * aimX + .58 * lead) + intent * (3.81 * pointX - 2.15 * aimX);
  chest[0] += lean + raise * (3.02 * pointX - 4.2 * x * length);
  chest[1] += attack * .82 + 1.46 * intent * pointY - 4.35 * raise;
  head[0] += lean - 3.32 * intent * pointX + sleep * (6.3 * z - 2.2 * x) + 2.1 * curl * z
    + raise * (1.85 * pointX - 7.6 * x * length);
  head[1] += attack * 1.38 + intent * (1.22 * pointY - 2.15) + x * x * (1 - sit) * (1 - gather) * 2.24
    - 5.68 * raise + (p.nod || 0);
  hip[0] -= (5.45 * sleep + 3.04 * curl) * z;
  if (high) {
    const pivot = hip[0] * .36 + 6.4 * pointX;
    chest[0] += high * (pivot - chest[0]);
    chest[1] += high * (-18.71 - .14 * height - .3 * bounce - chest[1]);
    head[0] += high * (pivot + .54 * x - .77 * lead - head[0]);
    head[1] += high * (-24.72 - .24 * height - .18 * bounce - head[1]);
  }
  if (climb) {
    // Tuck the hips underneath the shoulders before switching the feet
    // to the wall's vertical tracks. Leave room for the upper grip.
    hip[0] += climb * (-1.91 * x - hip[0]);
    hip[1] += climb * (-8.61 - hip[1]);
    chest[0] += climb * (5.18 * x - chest[0]);
    chest[1] += climb * (-18.34 - chest[1]);
    head[0] += climb * (1.67 * x - head[0]);
    head[1] += climb * (-26.45 - head[1]);
  }
  if (head[1] < -26) head[1] = -26 - 3.1 * Math.tanh((-head[1] - 26) / 3.1);
  const facing = p.facing + .25 * (p.gazeY * x - p.gazeX * z) + .54 * sit * x
    + .18 * turn + .18 * sleep;
  const yaw = facing + high * (atan2(cos(facing), sin(facing)) - .13 * x - .06 * pointX);
  const nod = mix(p.tilt + .06 * swing + x * (.06 * sprint + .19 * bow + .09 * drag + .085 * push)
    + .21 * sleep + .038 * lean + .13 * p.purr * sin(time * 7), .075 * pointX - .13 * lead, high);
  if (targeted) p = { ...p, gazeX: p.gazeX + intent * (pointX - p.gazeX),
    gazeY: p.gazeY + intent * (pointY - p.gazeY) };

  // Slide an intermediate catch past the cheek before drawing both
  // wrists together over the brow. The whole grip moves as one.
  const arc = sin(PI * high);
  const around = clamp((pointX + .32) * 3) * 2 - 1;
  const tx = targeted ? mix(p.aimX, head[0] + 4.45 * pointX, high)
    + (14.8 * fur.head * around - .52 * p.aimX) * arc : 0;
  let ty = targeted ? min(.1, mix(p.aimY - 18, head[1] - 12.62 * fur.head, high)) : 0;
  if (targeted && high < .4) {
    const [, chin] = clearFace(chest[0], chest[1] + .67, tx, ty, fur.span,
      head[0], head[1], 13.4 * fur.head, 11.6 * fur.head);
    ty = mix(max(ty, chin), ty, high / .4);
  }
  const hold = targeted && !p.side ? grip(chest, fur, pointX, high, tx, ty) : null;
  let touchX = 0, touchY = 0, contacts = 0;
  function paws(layer) {
    for (const fore of [false, true]) {
      for (const s of sides) {
        const side = -s;
        const leading = fore && (!p.side || side === p.side);
        const share = supportWeight(p, side);
        const active = fore ? max(drag, leading ? paw : 0) * share * (1 - climb) : 0;
        const tuck = fore ? max(high, raise) * (leading ? 1 - share : 1) : 0;
        const depth = (fore ? z : -z) * .68 + s * x;
        const recede = clamp(-depth) * active * (1 - high);
        const far = depth < 0 && max(targeted ? active : 0, tuck) < .05;
        const crossing = targeted && side * (pointX + arc * around) < -.38 && high < .88 && pointY < -.16;
        const inFront = !far && !crossing && (active > .05 || (fore && climb > .1));
        if (layer !== (inFront ? 2 : far ? 0 : 1)) continue;
        // Diagonal support at a trot gives way to closely staggered pairs.
        const phase = stride + (s > 0 ? 0 : PI - sprint * (quick ? 1.5 : 2.39))
          + (fore ? 0 : PI + .16 - .37 * sprint + .09 * fur.height);
        const step = pawStep(phase, strideDistance / (quick ? 2 : 1), .51 - .24 * sprint);
        const spread = s * (3.64 + sit * (fore ? .15 : 2.92) + .67 * step.lift * run + 1.56 * curl);
        const air = show ? lift : 0;
        const along = (fore ? 6.78 : -6.31) * spine + (fore ? 6.32 * bow : -.91 * bow)
          + (fore ? 1 : -1) * (2.28 * air - 3.2 * jump);
        const reach = step.forward * run * (1 - jump);
        let foot = [
          (along + reach) * x - spread * z,
          .24 * (along * z + spread * x) + (.62 + .38 * climb) * reach * z - 2.57
            - step.lift * run * (3.48 + 1.17 * sprint + .42 * fur.height) - (fore ? 6.58 : 4.7) * curl - 3.8 * jump
            - 1.26 * air - (fore ? climb * 4 : 0),
        ];
        if (sleep) foot[0] += z * sleep * (fore ? 5.8 : -5.4);
        const base = fore ? chest : hip;
        const open = min(1, active + tuck);
        const spreadArm = targeted ? open : 0;
        const root = [base[0] + side * mix(2.87 * z, 3.26, spreadArm),
          base[1] + 1.21 + s * x * .61 * (1 - spreadArm) - .54 * open];
        // Keep a little room for the folded hock on short-legged dogs.
        // Stance samples stay exactly on their projected tracks.
        if (step.lift && run && !jump && !climb) {
          foot[1] = max(foot[1], root[1] + 2.85 * step.lift * run);
        }
        p.plant?.(fore, side, foot, step.lift, open > 0);
        if (tuck) {
          foot[0] += tuck * (chest[0] + 3.51 * side - foot[0]);
          foot[1] += tuck * (chest[1] + 6.47 - foot[1]);
        }
        if (active) foot = swat(p, foot, root, side, active, show, high, fur, head, tx, ty, hold);
        const wall = climb ? wallStep(p, root, foot, side, fore) : 0;
        const pitch = .42 * x * step.roll * run + active * (.44 * side * z + .47 * aimX - .65 * high * side
          + .35 * (p.sweep || 0) * side * z)
          - x * climb * (1.26 - .32 * wall);
        const weight = 1 - max(open, jump, air, climb, curl, min(1, step.lift * run * 3));
        c.anchor?.('foot', foot[0], foot[1] + 2.57, weight);
        if (leading) {
          // The approaching wrist isn't bearing the pointer yet. Transfer
          // contact only on the last part of the closing stroke.
          const load = max(0, 4 * share - 3) ** 2;
          touchX += foot[0] * load;
          touchY += foot[1] * load;
          contacts += load;
        }
        const flex = max(active, .76 * climb);
        const pad = leg(c, p, fur, fore, far, root, foot, flex, pitch, x, side, high * active, recede);
        pawPad(c, p, fur, fore, foot, pad, flex, x);
      }
    }
  }

  c.save();
  c.strokeStyle = ink;
  c.lineCap = c.lineJoin = 'round';
  c.scale(1 - .065 * curl, 1 - .065 * curl);
  tail(c, p, fur, hip, x, z, sit + gather);
  paws(0);
  body(c, hip, chest, fur, sit);
  if (z > -.5 && pet !== 'pug' && pet !== 'rocky') {
    c.save();
    c.translate(chest[0] + 2.36 * x, chest[1]);
    c.scale(min(1, 2 * (z + .5)), 1);
    c.beginPath();
    if (pet === 'collie' || pet === 'wolf' || pet === 'retriever' || pet === 'spitz') {
      c.moveTo(-6.21, -3);
      c.quadraticCurveTo(-6.89, 1.52, -4.94, 4.41);
      c.lineTo(-4.13, 2.8);
      c.quadraticCurveTo(-3.18, 5.58, -.7 * x, 6.11);
      c.quadraticCurveTo(3.08, 5.58, 4.13, 2.8);
      c.lineTo(4.94, 4.41);
      c.quadraticCurveTo(6.89, 1.52, 6.21, -3);
    } else {
      c.moveTo(-4.88, -2.67);
      c.quadraticCurveTo(-4.91, 3.71, -.7 * x, 5.68);
      c.quadraticCurveTo(4.91, 3.71, 4.88, -2.67);
    }
    fill(c, pet === 'dachshund' ? tan : pet === 'retriever' ? '#ffe197' : milk,
      pet === 'wolf' || pet === 'collie' || pet === 'spitz' || pet === 'retriever' ? .76 : 0);
    c.restore();
  }
  // The scarf hangs over resting legs. Reaching paws pass in front of it.
  const scarf = p.outfit === 3;
  if (scarf) paws(1);
  if (p.outfit) {
    const spineX = chest[0] - hip[0], spineY = chest[1] - hip[1];
    const mid = scarf ? .95 : .57;
    garment(c, p, hip[0] + spineX * mid, hip[1] + spineY * mid + (scarf ? 4.07 : .86 * sit),
      fur.chest + (scarf ? .15 : abs(spineX) * .46), fur.chest + (scarf ? 0 : abs(spineY) * .46),
      .13 * x * (1 - sit), z);
  }
  if (!scarf) paws(1);
  const neck = [chest[0] + .53 * (head[0] - chest[0]), chest[1] - 1.2 - sit];
  if (!p.outfit) collar(c, fur, eyes, neck, x, z, swing);
  if (z < -.31) {
    c.save();
    c.globalAlpha = min(1, (-z - .31) * 2.8);
    tail(c, p, fur, hip, x, z, sit + gather);
    c.restore();
  }
  face(c, p, fox, fur, eyes, head, yaw, nod);
  if (paw > .05 || drag > .05 || climb > .1) paws(2);
  c.anchor?.('paw', touchX / contacts, touchY / contacts, 0);
  c.restore();
}
