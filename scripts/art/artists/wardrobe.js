// A garment is drawn in the torso's own frame, between the far and near
// limbs. Its cut uses ten units per radius so breathing and foreshortening
// deform the stitching along with the cloth. Keep dyes out of coat palettes.
const threads = [
  { ink: '#173f3c', dark: '#15564e', wool: '#278772', light: '#7ad5ae', trim: '#ffab36' },
  { ink: '#5a213c', dark: '#9d304f', wool: '#de4a68', light: '#ff9d99', trim: '#ffbc43' },
  { ink: '#633522', dark: '#ad541d', wool: '#ee912a', light: '#ffce64', trim: '#b84637' },
  { ink: '#243660', dark: '#315c9d', wool: '#488eda', light: '#8ad9ff', trim: '#ff9f38' },
  { ink: '#40275b', dark: '#613985', wool: '#9861bf', light: '#e1a1eb', trim: '#ffad58' },
];
const cream = '#fff2d5';

function fill(c, color, width = 0) {
  c.fillStyle = color;
  c.fill();
  if (width && !c.singleOutline) {
    c.lineWidth = width;
    c.stroke();
  }
}

function stitch(c, color, width) {
  const ink = c.strokeStyle;
  c.strokeStyle = color;
  c.lineWidth = width;
  c.stroke();
  c.strokeStyle = ink;
}

function seam(c, half, y, sag, color, width) {
  c.beginPath();
  c.moveTo(-half, y);
  c.quadraticCurveTo(0, y + 2 * sag, half, y);
  stitch(c, color, width);
}

function cloth(c, dye) {
  const wool = c.createLinearGradient(-4, -9, 4, 9);
  wool.addColorStop(0, dye.dark);
  wool.addColorStop(.24, dye.light);
  wool.addColorStop(.47, dye.wool);
  wool.addColorStop(.72, dye.wool);
  wool.addColorStop(1, dye.dark);
  return wool;
}

// Project the same fourteen repeats as Sculpted. Each lozenge narrows to
// zero at the horizon. The tips and sides follow the curve of the row.
function diamonds(c, yaw, step, size, color) {
  c.beginPath();
  for (let i = 0; i < 14; i += step) {
    const angle = yaw + i * Math.PI / 7, depth = Math.cos(angle);
    if (depth <= 0) continue;
    const x = 9.74 * Math.sin(angle), y = 1.42 - .024 * x * x;
    const w = size * 1.77 * depth, h = size * 1.94;
    c.moveTo(x, y - h);
    c.lineTo(x + w, y - .048 * x * w);
    c.lineTo(x, y + h);
    c.lineTo(x - w, y + .048 * x * w);
    c.closePath();
  }
  fill(c, color);
}

// Roll the edge over a darker binding. Short ribs follow the curvature of
// the fold, converging at the sides. One stroke paints the whole row.
function binding(c, dye, half, y, sag, width) {
  seam(c, half, y, sag, dye.dark, width);
  c.beginPath();
  const count = Math.max(1, Math.round(.8 * half));
  for (let i = -count; i <= count; i++) {
    const u = Math.sin(i * 1.23 / count);
    const x = (half - .22) * u, mid = y + sag * (1 - x * x / (half * half));
    c.moveTo(x, mid - width * .32);
    c.lineTo(.965 * x, mid + width * .29);
  }
  stitch(c, dye.light + 'ab', .46);
  seam(c, half, y - width * .4, sag, dye.light, .32);
}

function knitRows(c, dye, yaw) {
  // Two rows of V stitches catch the light above and below the pattern.
  c.beginPath();
  for (let i = 0; i < 28; i++) {
    const angle = yaw + i * Math.PI / 14, depth = Math.cos(angle);
    if (depth <= 0) continue;
    const x = 8.6 * Math.sin(angle), w = .54 * depth;
    const bend = .025 * x * x;
    for (let row = 0; row < 2; row++) {
      const y = -3.25 + row * 8.43 - bend;
      c.moveTo(x - w, y + .05 * x * w);
      c.lineTo(x, y + .71);
      c.lineTo(x + w, y - .05 * x * w);
    }
  }
  stitch(c, dye.light + 'a8', .41);
}

// The side panels turn away from the light and gather into the hem.
function folds(c, dye) {
  c.beginPath();
  for (let s = -1; s <= 1; s += 2) {
    c.moveTo(5.8 * s, -8);
    c.bezierCurveTo(9 * s, -4, 8.74 * s, 1.98, 6.84 * s, 5.88);
    c.quadraticCurveTo(6.1 * s, 4.83, 4.21 * s, 4.72);
    c.quadraticCurveTo(6.05 * s, 5.66, 6.31 * s, 7.23);
    c.lineTo(11 * s, 8);
    c.lineTo(11 * s, -8);
    c.closePath();
  }
  fill(c, dye.ink + '48');
}

function sweater(c, dye, turn, front) {
  // A dropped shoulder, a little fullness above the waistband, and a ribbed
  // hem. The patterned row follows the same curve as the waistband.
  c.beginPath();
  c.moveTo(-6.62, -7.18);
  c.bezierCurveTo(-10.1, -5.14, -11.81, 1.7, -8.78, 4.32);
  c.quadraticCurveTo(-9.13, 5.46, -7.91, 5.88);
  c.quadraticCurveTo(-8.04, 6.88, -7.68, 7.08);
  c.bezierCurveTo(-4.48, 9.53, 4.48, 9.53, 7.68, 7.08);
  c.quadraticCurveTo(8.04, 6.88, 7.91, 5.88);
  c.quadraticCurveTo(9.13, 5.46, 8.78, 4.32);
  c.bezierCurveTo(11.81, 1.7, 10.1, -5.14, 6.62, -7.18);
  c.quadraticCurveTo(0, -9.23, -6.62, -7.18);
  c.closePath();
  fill(c, cloth(c, dye), .9);
  c.save();
  c.clip();
  const yaw = Math.atan2(turn, front);
  seam(c, 10, 1.95, 2.39, cream, .55);
  seam(c, 10, -3.88, 2.39, cream, .55);
  diamonds(c, yaw, 1, 1, cream);
  diamonds(c, yaw, 2, .51, dye.trim);
  knitRows(c, dye, yaw);
  folds(c, dye);
  binding(c, dye, 7.92, 6.16, 1.85, 1.89);
  binding(c, dye, 6.42, -6.7, 1.38 + .76 * front, 2.31);
  c.restore();
}

function tee(c, dye, turn, front) {
  // Raglan sleeves and two broad sailor stripes still read at desktop size.
  c.beginPath();
  c.moveTo(-5.64, -7.68);
  c.quadraticCurveTo(-9.7, -6.48, -10.46, -.93);
  c.lineTo(-8.86, .04);
  c.bezierCurveTo(-8.19, 2.17, -9.04, 5.04, -7.58, 5.88);
  c.bezierCurveTo(-3.76, 8.35, 3.76, 8.35, 7.58, 5.88);
  c.bezierCurveTo(9.04, 5.04, 8.19, 2.17, 8.86, .04);
  c.lineTo(10.46, -.93);
  c.quadraticCurveTo(9.7, -6.48, 5.64, -7.68);
  c.quadraticCurveTo(0, -8.41, -5.64, -7.68);
  c.closePath();
  fill(c, cloth(c, dye), .89);
  c.save();
  c.clip();
  seam(c, 9.28, -.73, 1.83, cream, 2.13);
  seam(c, 8.99, 3.02, 1.77, cream, 1.92);
  folds(c, dye);
  seam(c, 8.3, 4.91, 1.84, dye.dark, .71);
  seam(c, 8.3, 5.05, 1.84, dye.light, .31);
  // Turn the raglan seams with the shoulders. Their shadows sit just
  // under the raised rows of stitching.
  c.beginPath();
  for (let s = -1; s <= 1; s += 2) {
    c.moveTo(4.86 * s + 1.27 * turn, -7.9);
    c.quadraticCurveTo(7.84 * s + 2.21 * turn, -5.22, 8.86 * s + 1.29 * turn, .04);
  }
  stitch(c, dye.dark, .97);
  stitch(c, dye.light, .42);
  const sag = 1.65 + 1.18 * front;
  seam(c, 5.42, -6.63, sag, dye.dark, 1.89);
  seam(c, 5.42, -6.92, sag, cream, 1.48);
  // Sew the heart on the same shoulder in every view. At a profile it
  // can still be visible on the near shoulder, but never on the far one.
  const angle = Math.atan2(turn, front) + .396;
  const depth = Math.cos(angle);
  if (depth > 0) {
    c.save();
    const x = 8.73 * Math.sin(angle);
    c.translate(x, 1.1 - .021 * x * x);
    c.scale(depth, 1);
    c.rotate(-.045 * x);
    c.beginPath();
    c.moveTo(0, 2.1);
    c.bezierCurveTo(-4.91, -.53, -1.68, -3.48, 0, -1.51);
    c.bezierCurveTo(1.68, -3.48, 4.91, -.53, 0, 2.1);
    fill(c, dye.trim);
    stitch(c, dye.dark, .36);
    c.beginPath();
    c.moveTo(-1.79, -.78);
    c.quadraticCurveTo(-1.71, -1.52, -1.03, -1.48);
    stitch(c, cream, .56);
    c.restore();
  }
  c.restore();
}

function scarf(c, p, dye, turn, front) {
  // Keep the knot on the visible part of the loop as the pet turns.
  // The ends lag the body, driven by the same seekable stride as the legs.
  const knot = -3.95 * front - 4.48 * turn;
  const flutter = (p.travel || 0) * Math.sin(2 * (p.stride || 0) - .66);
  const sag = 1.94 + .83 * front;
  // Tuck both ends behind the loop even when the knot tilts mid-stride.
  const tuck = sag - 1.16;
  c.save();
  c.translate(knot, -2.29);
  c.rotate(.43 * turn + .15 * flutter - .21 * front);
  c.beginPath();
  c.moveTo(-1.28, tuck);
  c.quadraticCurveTo(-4.14, 2.86, -4.31, 6.58);
  c.lineTo(-1.1, 7.37);
  c.lineTo(1.77, tuck);
  c.closePath();
  fill(c, dye.dark, .83);
  c.beginPath();
  c.moveTo(-3.49, 5.03);
  c.lineTo(-1.24, 5.6);
  stitch(c, cream, 1.08);
  c.beginPath();
  c.moveTo(-1.71, tuck);
  c.bezierCurveTo(-2.84, 3.3, .71 + flutter, 5.67, -.74 + flutter, 9.11);
  c.lineTo(3.33 + flutter, 9.42);
  c.bezierCurveTo(4.67 + flutter, 5.26, 1.44, 2.89, 2.28, tuck);
  c.closePath();
  fill(c, cloth(c, dye), .82);
  c.beginPath();
  c.moveTo(.03, tuck);
  c.quadraticCurveTo(-.46, 2.91, .84 + flutter, 4.5);
  stitch(c, dye.dark + 'ac', .62);
  c.beginPath();
  c.moveTo(.19 + flutter, 7.33);
  c.lineTo(3.13 + flutter, 7.61);
  stitch(c, cream, 1.23);
  c.beginPath();
  for (let i = 0; i < 3; i++) {
    const x = -.31 + 1.52 * i + flutter;
    c.moveTo(x, 9.22 + .11 * i);
    c.lineTo(x - .33, 10.53 + .11 * i);
  }
  stitch(c, dye.dark, .93);
  c.restore();
  c.beginPath();
  c.moveTo(-8.91, -5.23);
  c.quadraticCurveTo(0, -5.23 + sag * 2, 8.91, -5.23);
  c.bezierCurveTo(10.48, -4.67, 10.37, -1.79, 8.78, -1.04);
  c.quadraticCurveTo(0, -.42 + sag * 2, -8.78, -1.04);
  c.bezierCurveTo(-10.37, -1.79, -10.48, -4.67, -8.91, -5.23);
  fill(c, cloth(c, dye), .9);
  seam(c, 8.51, -3.69, sag, dye.light, .81);
  seam(c, 8.68, -1.99, sag + .25, cream, .81);
  const knotY = -2.05 + sag * (1 - knot * knot / 81);
  c.beginPath();
  c.ellipse(knot, knotY, 2.34, 2.03, -.37, 0, 2 * Math.PI);
  fill(c, dye.dark, .79);
  c.beginPath();
  c.ellipse(knot - .09, knotY - .27, 2.19, 1.72, -.37, 0, 2 * Math.PI);
  fill(c, dye.wool);
  c.beginPath();
  c.ellipse(knot, knotY, 1.05, .94, -.37, 0, 2 * Math.PI);
  fill(c, dye.trim);
}

export function garment(c, p, x, y, rx, ry, angle = 0, front = 1) {
  if (!p.outfit || !(rx > 0 && ry > 0)) return;
  const dye = threads[p.thread] || threads[0];
  const turn = Math.cos(p.facing ?? Math.PI / 2);
  c.save();
  c.translate(x, y);
  c.rotate(angle);
  c.scale(rx * .1, ry * .1);
  c.lineCap = c.lineJoin = 'round';
  c.strokeStyle = dye.ink;
  if (p.outfit === 1) sweater(c, dye, turn, front);
  else if (p.outfit === 2) tee(c, dye, turn, front);
  else if (p.outfit === 3) scarf(c, p, dye, turn, front);
  c.restore();
}

// The caller has already rotated the arm so the paw is at (0, length).
// Follow the elbow at 45% of the reach, then fold back toward the wrist.
export function sleeve(c, p, x, y, width, length, bend = 0, far = false) {
  if ((p.outfit !== 1 && p.outfit !== 2) || length < 1 || width <= 0) return;
  const dye = threads[p.thread] || threads[0];
  const knit = p.outfit === 1;
  const shoulder = width + .21;
  const elbow = width * .9 + .24;
  const cuff = width * (knit ? .81 : .92) + .23;
  const end = length * (knit ? .63 : .38);
  const axis = bend * (knit ? .78 : .92);
  c.save();
  c.translate(x, y);
  c.lineJoin = c.lineCap = 'round';
  c.strokeStyle = dye.ink;
  c.beginPath();
  c.moveTo(-shoulder, 0);
  if (knit) {
    c.bezierCurveTo(-shoulder, length * .22, bend - elbow, length * .29, bend - elbow, length * .45);
    c.quadraticCurveTo(bend - elbow, length * .54, axis - cuff, end);
  } else {
    c.bezierCurveTo(-shoulder, end * .59, axis - cuff, end * .79, axis - cuff, end);
  }
  c.quadraticCurveTo(axis, end + 1.17, axis + cuff, end);
  if (knit) {
    c.quadraticCurveTo(bend + elbow, length * .54, bend + elbow, length * .45);
    c.bezierCurveTo(bend + elbow, length * .29, shoulder, length * .22, shoulder, 0);
  } else {
    c.bezierCurveTo(axis + cuff, end * .79, shoulder, end * .59, shoulder, 0);
  }
  // Only outline the sides. Roll the top over the shoulder so it joins
  // the body even when an outstretched arm passes above the neckline.
  if (!c.singleOutline) stitch(c, dye.ink, 1.54);
  const cap = Math.min(shoulder, .64 * length);
  c.bezierCurveTo(.87 * shoulder, -cap, -.87 * shoulder, -cap, -shoulder, 0);
  let fabric = dye.dark;
  if (!far) {
    fabric = c.createLinearGradient(-shoulder, 0, shoulder + axis, end);
    fabric.addColorStop(0, dye.wool);
    fabric.addColorStop(.32, dye.light);
    fabric.addColorStop(.59, dye.wool);
    fabric.addColorStop(1, dye.dark);
  }
  fill(c, fabric);
  c.clip();
  if (knit && !far) {
    c.beginPath();
    for (let i = -1; i <= 1; i++) {
      const x = shoulder * i * .48 + bend * .18;
      const y = .12 * end + (1 - i * i) * .31;
      c.moveTo(x - .38, y);
      c.lineTo(x + bend * .07, y + .56);
      c.lineTo(x + .38, y);
    }
    stitch(c, cream + '80', .32);
  }
  // The inside of the elbow gathers as the paw bends. Fade the crease
  // continuously through a straight arm so it never jumps between sides.
  if (knit && !far && Math.abs(bend) > .01) {
    const sign = bend > 0 ? -1 : 1;
    const opacity = c.globalAlpha;
    c.globalAlpha *= Math.min(.68, Math.abs(bend) * .19);
    c.beginPath();
    c.moveTo(bend + sign * elbow, .385 * length);
    c.quadraticCurveTo(bend + sign * elbow * .57, length * .45, bend, length * .4);
    stitch(c, dye.dark, .56);
    c.globalAlpha = opacity;
  }
  c.translate(axis, end);
  const band = Math.min(1.62, .42 * end);
  if (knit) {
    binding(c, dye, cuff, -.5 * band, .56, band);
  } else {
    seam(c, cuff, -.52 * band, .56, cream, .91 * band);
    seam(c, cuff, -.39 * band, .56, dye.dark + '7d', .24);
  }
  c.restore();
}

export function mitten(c, p, x, y, r, angle = 0) {
  if (!p.mittens || !(r > 0)) return;
  const dye = threads[p.thread] || threads[0];
  c.save();
  c.translate(x, y);
  c.rotate(angle);
  c.scale(r / 3, r / 3);
  c.lineCap = c.lineJoin = 'round';
  c.strokeStyle = dye.ink;
  c.beginPath();
  c.moveTo(-2.22, -2.14);
  c.bezierCurveTo(-3.52, -.77, -3.94, 2.98, -.26, 3.04);
  c.bezierCurveTo(2.03, 3.1, 3.07, 2, 3.01, .17);
  c.quadraticCurveTo(3.03, -1.09, 2.17, -2.14);
  c.closePath();
  fill(c, cloth(c, dye), .68);
  seam(c, 1.84, 1.21, .66, dye.dark, .47);
  c.beginPath();
  c.roundRect(-2.74, -3.19, 5.48, 1.98, .81);
  fill(c, cream, .62);
  c.beginPath();
  c.moveTo(-.83, -2.8);
  c.lineTo(-.83, -1.65);
  c.moveTo(.83, -2.8);
  c.lineTo(.83, -1.65);
  stitch(c, dye.light, .48);
  c.restore();
}
