import { luma, tint } from './look.js';

// The same walking rig supports stocky, long-haired and hairless cats.
// Leg and body offsets affect the skeleton, separate from the coat artwork.
const { PI, sin, cos, abs, max } = Math;
const tau = PI * 2;
const sides = [-1, 1];

export const breeds = {
  persian: {
    id: 'persian', fur: '#fff8ec', shade: '#d6c5df', stripe: '#9984b2', ink: '#544153',
    bib: '#fffcf4', sock: '#ffffff', eye: '#43bcae', collar: '#ad76c9',
    ruff: true, earSize: .77, width: 1.05, bulk: .91, leg: -1.1, tail: 3.52, tailColor: '#d6c5df',
  },
  sphynx: {
    id: 'sphynx', fur: '#f8b8b0', shade: '#cb7b8d', stripe: '#9d617d', ink: '#623148',
    bib: '#ffd6ba', sock: '#f8b8b0', eye: '#acd743', collar: '#257c93',
    earSize: 1.56, width: .88, bulk: -1.34, leg: 1.42, tail: 1.04,
  },
  bengal: {
    id: 'bengal', fur: '#edac57', shade: '#c67335', stripe: '#633326', ink: '#44211d',
    bib: '#ffedb3', sock: '#ffdd93', eye: '#7faa47', collar: '#217765',
    bands: true, width: .93, bulk: -.42, leg: 1.21, tail: 1.89,
  },
  ragdoll: {
    id: 'ragdoll', fur: '#f6e3cc', shade: '#ccb09e', stripe: '#735366', ink: '#483044',
    bib: '#fffbf2', sock: '#fffbf2', eye: '#51b3ff', collar: '#5582c8',
    ruff: true, earColor: '#735366', width: 1.02, bulk: .65, leg: -.27, tail: 3.15, tailColor: '#735366',
  },
  munchkin: {
    id: 'munchkin', fur: '#414361', shade: '#292743', stripe: '#8284a6', ink: '#191835',
    bib: '#fffbeb', sock: '#fffbeb', eye: '#a9ed73', collar: '#fa6a82',
    dark: true, width: .96, bulk: -.53, leg: -3.72, tail: 1.9,
  },
  shorthair: {
    id: 'shorthair', fur: '#889ec5', shade: '#596d95', stripe: '#49547a', ink: '#253254',
    bib: '#aec0dd', sock: '#9eb2d5', eye: '#ffac32', collar: '#ab364b',
    round: true, earSize: .82, width: 1.07, bulk: 1.03, leg: -.32, tail: 2.71,
  },
  bobtail: {
    id: 'bobtail', fur: '#fffbef', shade: '#e8c6a2', stripe: '#df713c', ink: '#3a2735',
    bib: '#ffffff', sock: '#fffbef', eye: '#74cfaa', collar: '#d94748',
    earSize: 1.08, width: .98, bulk: -.26, leg: .5,
  },
  fold: {
    id: 'fold', fur: '#dec0a0', shade: '#ad826e', stripe: '#825346', ink: '#583738',
    bib: '#fff2cf', sock: '#fff2cf', eye: '#e9ad58', collar: '#63988a',
    round: true, width: 1.07, bulk: 1.02, leg: -1.15, tail: 2.42,
  },
  tiger: {
    id: 'tiger', fur: '#ff913b', shade: '#d65b2c', stripe: '#49252a', ink: '#311924',
    bib: '#fff6db', sock: '#fff6db', eye: '#54cbd2',
    bands: true, roundEars: true, width: 1.05, bulk: .95, leg: .72, tail: 2.14,
  },
  lion: {
    id: 'lion', fur: '#f6b44f', shade: '#ce7530', stripe: '#923b2b', ink: '#592e2a',
    bib: '#fff0b7', sock: '#ffd989', eye: '#dd7a29',
    roundEars: true, width: 1, bulk: .72, leg: 1.02, tail: 1.3,
  },
};

// Keep original accent patches, bibs and jewellery. Contrast on the face
// follows the selected fur, independent of the original breed's markings.
export function paintedCoat(base, color) {
  if (!color || color === base.fur) return base;
  const dark = luma(color) < 106;
  const shade = dark ? tint('#999', color, '#888') : tint(base.shade, color, base.fur);
  const light = dark ? tint('#b6b6b6', color, '#888') : tint('#ccc', color, '#888');
  const coat = { ...base, fur: color, shade, light, lightInk: dark || base.id === 'ragdoll' };
  if (base.id === 'snorlax') coat.stripe = dark ? light : tint(base.stripe, color, base.fur);
  if (base.id === 'soot') {
    coat.bib = light;
    coat.sock = tint(base.sock, color, base.fur);
  } else if (base.sock === base.fur || base.id === 'shorthair') {
    coat.sock = tint(base.sock, color, base.fur);
  }
  if (base.id === 'persian') coat.tailColor = shade;
  return coat;
}

export function fill(c, color, width = 0) {
  c.closePath();
  c.fillStyle = color;
  c.fill();
  if (width) {
    c.lineWidth = width;
    c.stroke();
  }
}

export function oval(c, x, y, w, h, color, width, rotation = 0) {
  c.beginPath();
  c.ellipse(x, y, w, h, rotation, 0, tau);
  fill(c, color, width);
}

export function line(c, color, width) {
  c.strokeStyle = color;
  c.lineWidth = width;
  c.stroke();
}

// Animate the outline with a small lag behind the stride. Mane lobes have
// pointed roots and curved tips, while the long-haired cats have a soft ruff.
export function mane(c, p, coat, turn) {
  const lion = coat.id === 'lion';
  if (!lion && !coat.ruff) return;
  const phase = .24 * sin(p.time * 2.4) + .52 * p.travel * sin(p.stride - .63);
  const count = lion ? 12 : 11;
  const step = tau / count;
  const point = (angle, radius) => [sin(angle) * radius, -cos(angle) * radius];
  c.save();
  c.translate(-turn * (lion ? 2.41 : .93), lion ? -.35 : 1.06);
  c.scale(1, lion ? .96 : .84);
  const r = lion ? 13.15 : coat.id === 'persian' ? 12.06 : 11.24;
  c.beginPath();
  c.moveTo(...point(0, r));
  for (let i = 0; i < count; i++) {
    const a = i * step;
    const tip = r + (lion ? 4.25 : 2.84) + phase * sin(a * 3) + .93 * cos(5 * a);
    if (lion) {
      c.bezierCurveTo(...point(a + step * .06, tip), ...point(a + step * .56, tip + .55), ...point(a + step, r));
    } else {
      c.quadraticCurveTo(...point(a + step * .28, r + .3), ...point(a + step * .61, tip));
      c.quadraticCurveTo(...point(a + step * .81, r + 1.46), ...point(a + step, r));
    }
  }
  fill(c, lion ? coat.stripe : coat.fur, .98);
  c.clip();
  if (lion) {
    oval(c, 1.25 * turn, -1.94, 14.74, 14.76, '#c8532c');
    for (const s of sides) oval(c, s * 12.89, -1.21, .83, 3.93, '#e5763d', 0, s * .31);
  } else {
    oval(c, 0, 1.41, 12.17, 10.28, coat.shade);
  }
  c.restore();
}

export function specialEar(c, p, coat, s, turn, front, flick, depth) {
  c.save();
  const far = Math.max(0, s * turn);
  c.translate(s * (2.21 + abs(front) * 5.91) - 2.15 * turn, -6.61 + .64 * s * turn);
  c.scale(s * (1 - .41 * far), 1 - .18 * far);
  c.rotate(.14 * flick + .26 * p.sleep + .13 * p.purr + .21 * p.travel * sin(p.stride + s));
  const size = p.look?.earSize || 1, color = p.look?.earColor;
  if (size !== 1) c.scale(size, size);
  if (coat.roundEars) {
    oval(c, .5, -2.01, 3.68, 3.51, color || (coat.id === 'tiger' ? coat.stripe : coat.fur), .86);
    oval(c, .71, -2.18, 2.11, 2.11, coat.bib);
    c.globalAlpha = depth;
    oval(c, .52, -1.81, 1.64, 1.84, coat.id === 'tiger' ? '#e7987b' : coat.stripe);
  } else {
    // A fold hangs over the temple with a visible crease under the tip.
    c.beginPath();
    c.moveTo(-3.52, -.17);
    c.bezierCurveTo(-.34, -4.12, 5.67, -1.87, 3.75, 3.36);
    c.quadraticCurveTo(2.54, 5.11, -1.47, 1.11);
    fill(c, color ? tint('#666', color, '#888') : coat.shade, .87);
    c.beginPath();
    c.moveTo(-3.52, -.17);
    c.bezierCurveTo(.58, -3.72, 3.64, -.85, 3.29, 2.21);
    c.quadraticCurveTo(1.61, 1.63, -.31, .37);
    fill(c, color || coat.fur);
  }
  c.restore();
}

function rosette(c, coat, x, y, r) {
  oval(c, x, y, r * 1.13, r, coat.stripe, 0, -.48);
  oval(c, x + .21, y + .09, r * .61, r * .48, coat.shade, 0, -.49);
}

// As the spine points away the profile markings narrow to a sliver.
// Continue the pattern over the round rump, independent of the side swap.
export function saddle(c, coat, hip, radius, weight) {
  c.save();
  c.translate(...hip);
  c.scale(radius / 7, radius / 7);
  c.globalAlpha = weight;
  if (coat.id === 'bobtail') {
    oval(c, -2.42, -2.11, 3.14, 3.47, '#383449', 0, .36);
    oval(c, 2.67, .16, 3.52, 2.38, coat.stripe, 0, -.66);
  } else if (coat.id === 'bengal') {
    for (const s of sides) {
      rosette(c, coat, s * 3.42, -2.87, 1.54);
      rosette(c, coat, s * 4.45, .72, 1.18);
    }
  } else if (coat.bands || coat.id === 'fold') {
    for (const s of sides) {
      c.beginPath();
      c.moveTo(s * 1.98, -5.85);
      c.quadraticCurveTo(s * 4.83, -4.38, s * 5.54, -.56);
      c.quadraticCurveTo(s * 4.44, -2.61, s * 1.33, -3.96);
      fill(c, coat.stripe);
    }
  } else {
    oval(c, -2.08, -3.63, 2.23, .61, coat.light || coat.shade, 0, -.31);
  }
  c.restore();
}

// Paint inside the moving skull clip. Markings closest to the nose travel
// furthest when the cat looks around, while the cap wraps behind the ears.
export function mask(c, coat, turn, front) {
  const accent = coat.stripe;
  const dx = 6.83 * turn;
  if (coat.id === 'persian' || coat.id === 'fold') {
    oval(c, -.6 + dx * .39, -9.35, 11.42, 4.85, coat.shade);
    if (coat.id === 'fold') {
      for (const s of sides) oval(c, dx * .48 + s * 2.13, -7.6, 1.16, 2.61, accent, 0, .36 * s);
    }
  } else if (coat.id === 'bobtail') {
    oval(c, -7 + 2.51 * turn, -5.97, 6.54, 7.49, '#383449', 0, .45);
    oval(c, 7 + 2.51 * turn, -6.74, 5.86, 10.76, accent, 0, -.28);
    oval(c, 10 + 1.04 * turn, 3.53, 2.38, 1.43, accent, 0, -.32);
  } else if (coat.id === 'ragdoll' || coat.id === 'munchkin') {
    if (coat.id === 'ragdoll') oval(c, dx * .35, -3.5, 12.52, 9.43, accent);
    if (front > -.25) {
      c.save();
      c.translate(dx * 1.21, 0);
      c.scale(.32 + .68 * max(0, front), 1);
      c.beginPath();
      c.moveTo(-8.68, 7.4);
      c.bezierCurveTo(-5.3, 3.22, -1.58, 4.91, 0, -5.8);
      c.bezierCurveTo(1.12, 4.41, 6.24, 3.76, 8.68, 7.4);
      c.lineTo(0, 11);
      fill(c, coat.bib);
      c.restore();
    }
  } else if (coat.id === 'sphynx') {
    oval(c, 8.15 + 2.11 * turn, -7.26, 6.73, 6.88, accent);
    for (const y of [-6.83, -5.19]) {
      c.beginPath(); c.moveTo(dx - 3.67, y);
      c.quadraticCurveTo(dx, y - 1.21, dx + 3.67, y);
      line(c, coat.shade, .53);
    }
  } else if (coat.id === 'shorthair') {
    oval(c, dx * .54, -9.71, 10.42, 4.54, coat.light || '#9db3d8');
    oval(c, 0, 7.51, 9.33, 2.04, coat.bib);
  } else if (coat.id === 'lion' || coat.id === 'tiger') {
    c.save();
    for (const s of sides) {
      const visible = front - s * turn * .45;
      if (visible <= 0) continue;
      c.globalAlpha = Math.min(1, visible * 2.14);
      const u = dx + s * (3.85 + front * .86);
      oval(c, u, -2.13, 3.05, 1.58, coat.bib, 0, s * -.21);
      if (coat.id === 'tiger') oval(c, u, 4.81, 7.53, 2.42, coat.bib);
    }
    c.restore();
  } else if (coat.id === 'bengal') {
    for (const s of sides) rosette(c, coat, s * 9.25 + 1.03 * turn, -3.72, 1.2);
  }
}

export function flank(c, coat, r) {
  if (coat.id === 'bengal') {
    for (let i = 0; i < 3; i++) {
      rosette(c, coat, -3.2 + 4.65 * i, -r + 2.4 - .8 * (i % 2), 1.76);
      rosette(c, coat, -1.34 + 4.47 * i, -r + 6.19, 1.32);
    }
  } else if (coat.id === 'bobtail') {
    oval(c, -2.41, -3.81, 5.94, 6.81, '#383449');
    oval(c, 4.41, -6.55, 4.74, 6.12, coat.stripe);
  } else if (coat.id === 'sphynx') {
    oval(c, -2.39, -5.31, 5.18, 5.52, coat.stripe);
    oval(c, 3.3, -2.3, 1.44, 1.62, coat.shade);
  } else if (coat.id === 'ragdoll' || coat.id === 'persian') {
    oval(c, 0, -r + .21, 8.92, 4.95, coat.shade);
    oval(c, .1, -r + 1.68, 2.53, .74, coat.fur);
  } else if (coat.id === 'fold') {
    for (let i = -1; i <= 1; i++) oval(c, 4.5 * i, -r, 1.27, 4.83, coat.shade, 0, .32);
  } else {
    oval(c, .23, -r + 1.82, 3.05, .66, coat.light || coat.bib, 0, -.09);
    oval(c, -3.84, -r + 2.54, .7, .47, coat.light || coat.bib);
  }
}
