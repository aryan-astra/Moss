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
  const wool = c.createLinearGradient(-1, -7, 2, 9);
  wool.addColorStop(0, dye.light);
  wool.addColorStop(.39, dye.wool);
  wool.addColorStop(1, dye.dark);
  return wool;
}

// Use a single path per thread color. The inset stitch follows its diamond
// as the row bends and narrows around the sides of the torso.
function diamonds(c, turn, step, size, color) {
  c.beginPath();
  for (let i = -2; i <= 2; i += step) {
    const x = i * 3.68 + 1.12 * turn, y = 1.61 - .024 * x * x;
    const w = size * (1.62 - .009 * x * x), h = size * 1.89;
    c.moveTo(x, y - h);
    c.lineTo(x + w, y);
    c.lineTo(x, y + h);
    c.lineTo(x - w, y);
    c.closePath();
  }
  fill(c, color);
}

function sweater(c, dye, turn, front) {
  // A dropped shoulder, a little fullness above the waistband, and a ribbed
  // hem. The patterned row follows the same curve as the waistband.
  c.beginPath();
  c.moveTo(-6.62, -7.18);
  c.bezierCurveTo(-10.1, -5.14, -11.81, 1.7, -8.06, 5.77);
  c.lineTo(-7.68, 7.08);
  c.bezierCurveTo(-4.48, 9.53, 4.48, 9.53, 7.68, 7.08);
  c.lineTo(8.06, 5.77);
  c.bezierCurveTo(11.81, 1.7, 10.1, -5.14, 6.62, -7.18);
  c.quadraticCurveTo(0, -9.23, -6.62, -7.18);
  c.closePath();
  fill(c, cloth(c, dye), .9);
  seam(c, 7.84, 5.46, 1.85, dye.light, .58);
  c.beginPath();
  for (let i = -4; i <= 4; i++) {
    const x = 1.62 * i, y = 7.26 - .031 * x * x;
    c.moveTo(x, y + .27);
    c.lineTo(.97 * x, y + 1.05);
  }
  stitch(c, dye.light, .54);
  seam(c, 9.36, 2.66, 2.03, dye.light, .68);
  seam(c, 9.07, -3.44, 2.01, cream, .72);
  diamonds(c, turn, 1, 1, cream);
  diamonds(c, turn, 2, .5, dye.trim);
  seam(c, 6.3, -6.47, 1.05 + .77 * front, dye.dark, 2.16);
  seam(c, 6.3, -6.71, 1.05 + .77 * front, dye.light, .8);
}

function tee(c, dye, turn, front) {
  // Raglan sleeves and two broad sailor stripes still read at desktop size.
  c.beginPath();
  c.moveTo(-5.64, -7.68);
  c.quadraticCurveTo(-9.7, -6.48, -10.46, -.93);
  c.lineTo(-8.86, .04);
  c.quadraticCurveTo(-8.71, 2.81, -7.58, 5.88);
  c.bezierCurveTo(-3.76, 8.35, 3.76, 8.35, 7.58, 5.88);
  c.quadraticCurveTo(8.71, 2.81, 8.86, .04);
  c.lineTo(10.46, -.93);
  c.quadraticCurveTo(9.7, -6.48, 5.64, -7.68);
  c.quadraticCurveTo(0, -8.41, -5.64, -7.68);
  c.closePath();
  fill(c, cloth(c, dye), .89);
  c.save();
  c.clip();
  seam(c, 9.28, -.73, 1.83, cream, 2.23);
  seam(c, 8.99, 3.02, 1.77, cream, 2.02);
  seam(c, 8.07, 5.13, 1.81, dye.light, .55);
  for (let s = -1; s <= 1; s += 2) {
    c.beginPath();
    c.moveTo(4.94 * s, -7.9);
    c.quadraticCurveTo(7.82 * s, -5.22, 8.86 * s, .04);
    stitch(c, dye.light, .76);
  }
  c.restore();
  seam(c, 5.31, -6.99, 1.56 + 1.24 * front, cream, 1.53);
  // A tiny heart sewn over one stripe turns out of sight on the back.
  if (front > 0) {
    c.save();
    c.translate(6.78 * turn + 2.83 * front, 1.06 - 1.3 * turn * turn);
    c.scale(Math.sqrt(front), 1);
    c.beginPath();
    c.moveTo(0, 2.1);
    c.bezierCurveTo(-4.91, -.53, -1.68, -3.48, 0, -1.51);
    c.bezierCurveTo(1.68, -3.48, 4.91, -.53, 0, 2.1);
    fill(c, dye.trim);
    c.beginPath();
    c.moveTo(-1.79, -.78);
    c.quadraticCurveTo(-1.71, -1.52, -1.03, -1.48);
    stitch(c, cream, .56);
    c.restore();
  }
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
  fill(c, dye.wool, .82);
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
  fill(c, dye.wool, .79);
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
  // Leave the seam across the top open where the sleeve meets the body.
  fill(c, far ? dye.dark : dye.wool, .77);
  c.translate(axis, end);
  seam(c, cuff - .27, -Math.min(.96, .36 * end), .56, knit ? dye.light : cream, knit ? .86 : 1.12);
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
  fill(c, dye.wool, .68);
  seam(c, 1.84, 1.21, .66, dye.dark, .67);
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
