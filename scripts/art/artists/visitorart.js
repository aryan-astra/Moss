import { border, tint } from './look.js';

const { abs, cos, hypot, max, min, PI, sin } = Math;
export const sides = [-1, 1];
export const ink = '#302239', cream = '#fff4da', honey = '#ffbf44';
export const unit = t => min(1, max(0, t));

// Main coat, shadow, markings and light. These four swatches also identify
// the fur for LiveFrame's native preset coats. Ink and accessories stay put.
const dyes = {
  quire:  ['#ffebcf', '#eab197', '#d76c65', '#fff8e9', '#ff7566', '#376179'],
  vesper: ['#57c6af', '#267b83', '#27485e', '#abf1c6', '#ffdf83', '#e59b45'],
  nib:    ['#829fc4', '#506991', '#38486c', '#c9dfeb', '#f5a0a1', '#7db9bb'],
  tamar:  ['#d98b43', '#ad532d', '#64322c', '#ffc77a', '#f39f80', '#d9a753'],
};

export function palette(pet, look = {}) {
  const [base, shade, stripe, light, ear, eye] = dyes[pet];
  const dye = color => tint(color, look.coatColor, base);
  return {
    coat: look.coatColor || base, shade: dye(shade), stripe: dye(stripe), light: dye(light),
    ear: look.earColor || ear, eye: look.eyeColor || eye, ears: look.earSize || 1, eyes: look.eyeSize || 1,
  };
}

export function paint(c, color, line = 0, edge = ink) {
  if (color) {
    c.fillStyle = color;
    c.fill();
    border(c, line, edge);
  } else if (line) {
    c.strokeStyle = edge;
    c.lineWidth = line;
    c.stroke();
  }
}

export function wash(c, top, bottom, light, main, shade) {
  const dye = c.createLinearGradient(0, top, 0, bottom);
  dye.addColorStop(0, light);
  dye.addColorStop(.54, main);
  dye.addColorStop(1, shade);
  return dye;
}

export function oval(c, x, y, w, h, color, line = 0, angle = 0) {
  c.beginPath();
  c.ellipse(x, y, w, h, angle, 0, 2 * PI);
  paint(c, color, line);
}

export function fold(c, color, line, ...points) {
  c.beginPath();
  c.moveTo(points[0], points[1]);
  for (let i = 2; i < points.length; i += 2) c.lineTo(points[i], points[i + 1]);
  c.closePath();
  paint(c, color, line);
}

export function arc(c, color, width, x, y, a, b, u, v) {
  c.beginPath();
  c.moveTo(x, y);
  c.quadraticCurveTo(a, b, u, v);
  paint(c, null, width, color);
}

export function star(c, x, y, r, color) {
  c.beginPath();
  c.moveTo(x, y - r);
  for (const s of [1, -1]) {
    c.quadraticCurveTo(x + .2 * s * r, y - .18 * s * r, x + s * r, y);
    c.quadraticCurveTo(x + .2 * s * r, y + .18 * s * r, x, y + s * r);
  }
  paint(c, color);
}

export function eye(c, v, x, y, scale, width) {
  const { p, iris, dye } = v;
  const shut = max(p.blink, v.rest, .8 * p.purr);
  const r = scale * dye.eyes * (iris ? 1.16 : 1);
  if (v.pet === 'tamar') oval(c, x, y, r * 1.38 * width, r * 1.52, cream);
  if (shut > .79) {
    const bend = p.purr || p.action === 'dance' ? -1.4 : 1.25;
    arc(c, ink, .83, x - r * width, y, x, y + bend, x + r * width, y);
    return;
  }
  c.save();
  c.translate(x + .27 * p.gazeX, y + .23 * p.gazeY);
  c.scale(r * width, r * 1.23 * (1 - shut));
  if (iris) iris(c, p, dye.eye);
  else {
    oval(c, 0, 0, 1, 1, ink);
    oval(c, .05, .54, .69, .31, dye.eye);
    oval(c, .12 * p.gazeX, .1 * p.gazeY, .64, .69, '#24192c');
    oval(c, -.32, -.4, .31, .26, '#fff');
    oval(c, .44, .49, .13, .11, cream);
  }
  c.restore();
}

function crane(c, v, x, z) {
  const { dye, beat, p } = v;
  // The doubled corner at the crown flexes a little later than the beak.
  c.save();
  c.translate(-2 * x, -6);
  c.rotate(.18 * x + .08 * sin(4 * p.time) - .19 * beat);
  c.scale(dye.ears, dye.ears);
  fold(c, dye.ear, .84, -2.3, .1, -4, -4.6, 1, -2.7, 3.2, -5, 2.2, 1);
  fold(c, dye.stripe, 0, -3.1, -3.8, 1, -2.4, 1.7, .6);
  c.restore();
  const fur = wash(c, -8, 8, dye.light, dye.coat, dye.shade);
  fold(c, fur, 1, -9.4,-1, -6.8,-6.1, -.3,-8, 6.2,-6.4, 9.6,-1.5, 8.4,4.4, 1,7.5, -6.9,5.8);
  for (const s of sides) {
    fold(c, dye.light, 0, 8.9*s,-1.2, 6*s,-5.9, 2.1*s,-6.9, 4*s,-4.7);
    fold(c, dye.shade, 0, 8.9*s,-.1, 7.9*s,3.7, 4.8*s,5.1);
  }
  if (z < -.36) return;
  const tip = x * 6.2, open = v.talk;
  c.save();
  c.globalAlpha = unit((z+.36)/.13);
  c.translate(x * 7.2, 2);
  fold(c, '#cf543f', .65, -2.16,0, 2.16,0, tip,2.94 + 1.85*open);
  fold(c, honey, .65, -2.46,.15, 0,-1.46, 2.46,.15, tip,2.5 - open);
  fold(c, '#fff0a1', 0, -.9,-.32, 0,-.99, 1,.15, .6*tip,1.1);
  c.restore();
}

function antennae(c, v) {
  const { p, dye, beat } = v;
  for (const s of sides) {
    c.save();
    c.translate(3.6*s, -6);
    c.scale(s * dye.ears, dye.ears);
    c.rotate(.09 * sin(3 * p.time + s) + .15 * beat + .64 * v.rest);
    arc(c, ink, .93, 0,0, .6,-5.7, 5.3,-7.8);
    for (let i = 0; i < 3; i++) {
      const x = 1.1 + i * 1.44, y = -4 - 1.37 * i;
      oval(c, x + .94,y + .06, 1.77,.71, dye.ear,.51,-.39);
      oval(c, x - .34,y - .82, .71,1.59, dye.light,.51,.28);
    }
    oval(c, 5.6,-8, 1.19,1.26, dye.ear,.67);
    c.restore();
  }
}

function mammalEars(c, v, x) {
  const { p, beat, dye } = v;
  const mouse = v.pet === 'nib';
  for (const s of sides) {
    c.save();
    c.translate((mouse ? 7.4 : 7.1) * s - 1.7*x, -5.43);
    c.rotate(s * ((mouse ? .51 : .72) + .09 * sin(5*p.time+s) + .24 * beat + .32*v.rest));
    c.scale(s * dye.ears * (1 - .3 * max(0, s*x)), dye.ears);
    if (mouse) {
      c.beginPath();
      c.moveTo(-3.6,1.6);
      c.bezierCurveTo(-6,-2, -4.33,-12.51, 1.8,-11.1);
      c.bezierCurveTo(8.11,-9.81, 7.12,1.26, 1.3,2.8);
      c.closePath();
      paint(c, wash(c,-11,1,dye.light,dye.coat,dye.shade),.97);
      oval(c, .51,-4.19, 3.31,4.91, dye.ear,.68,.11);
      arc(c, '#fff1dd', .73, -.93,-7.5, -2.14,-6.34, -1.91,-4.82);
      oval(c, 1,-2.75, 1.63,2, '#ac3a602b');
    } else {
      oval(c, 0,-.54, 3.87,4.4, dye.stripe,1);
      oval(c, 0,-.54, 2.57,2.92, dye.ear);
      arc(c, dye.light,.7, -2.05,-3.1, -.21,-4.7, 1.87,-3.32);
    }
    c.restore();
  }
}

function roundHead(c, v, x, z) {
  const { dye, pet } = v;
  const moth = pet === 'vesper', mouse = pet === 'nib';
  if (moth) antennae(c, v);
  else mammalEars(c, v, x);
  const fur = wash(c,-9,9,dye.light,dye.coat,dye.shade);
  c.beginPath();
  c.moveTo(0,-9.1);
  c.bezierCurveTo(7.7,-9.1, 10.2,-4, 11.2,1.5);
  c.bezierCurveTo(12.1,6.44, 6.71,8.65, 0,8.65);
  c.bezierCurveTo(-6.71,8.65, -12.1,6.44, -11.2,1.5);
  c.bezierCurveTo(-10.2,-4, -7.7,-9.1, 0,-9.1);
  c.closePath();
  paint(c, fur, 1.02);
  c.save();
  c.clip();
  if (z > -.36) {
    c.globalAlpha = unit((z+.36)/.13);
    c.translate(x*7.1,0);
    if (moth) {
      oval(c, 0,1.63, 9.49,6.7, '#f7efcf');
      star(c, 0,-5.33, 2.39, '#fff6b3');
    } else if (mouse) {
      for (const s of sides) oval(c, s*3.71,5.81, 6.43,3.9, cream);
      oval(c, 0,4, 3.2,3.6, cream);
    } else {
      // Two separate tear bands flank a cream stripe from brow to muzzle.
      for (const s of sides) {
        oval(c, 6.9*s,1.67, 5.88,3.47, dye.stripe,0,.34*s);
        oval(c, 4.83*s,-3.07, 2.6,.98, cream,0,-s*.29);
      }
      oval(c, 0,2.61, 1.64,6.13, cream);
    }
  }
  c.restore();
  if (mouse) {
    c.beginPath();
    c.moveTo(-4.9,-6.93);
    c.quadraticCurveTo(-4.6,-10.3, -.8,-11.37);
    c.lineTo(-1.43,-9.6);
    c.quadraticCurveTo(.28,-10.75, 2.4,-10.1);
    c.lineTo(1.7,-9.19);
    c.quadraticCurveTo(3.54,-9.32, 4.79,-7.92);
    paint(c, dye.coat,.88);
  }
  oval(c, -4.13,-6.24, 1.84,.63, '#fff9e288',0,-.42);
  oval(c, -1.42,-6.88, .48,.42, '#fff9e288');
}

function muzzle(c, v, x) {
  const { pet, p, dye, talk } = v;
  const coati = pet === 'tamar', mouse = pet === 'nib';
  const sniff = p.action === 'sniff' ? sin(21 * p.time) : 0;
  c.save();
  c.translate(7.34*x, 3.42);
  if (coati) {
    const dx = x * 7.79, dy = 4.42 + .62*sniff - 2.05 * abs(x) - 1.12*v.up;
    const reach = hypot(dx,dy);
    c.save();
    c.rotate(Math.atan2(-dx,dy));
    c.beginPath();
    c.moveTo(-3.95,-.08);
    c.quadraticCurveTo(0,-4.31, 3.95,-.08);
    c.quadraticCurveTo(4.42,.42*reach, 1.63,reach);
    c.quadraticCurveTo(0,reach+1.47, -1.63,reach);
    c.quadraticCurveTo(-4.42,.42*reach, -3.95,-.08);
    paint(c,cream,.71);
    oval(c, 0, .45*reach, 1.59,.4*reach, dye.light);
    c.restore();
    if (talk) oval(c, dx,dy+1.45, 1.22,talk*1.89, '#ff9586',.57);
    c.translate(dx,dy);
    oval(c, 0,0, 2.47,1.85, ink);
    oval(c, -.61,-.64, .87,.39, '#b9a3aa',0,-.27);
  } else {
    if (talk > .01) {
      oval(c, 0,1.52, 1.73,1.83*talk, ink,.38);
      oval(c, 0,1.54 + .94*talk, 1,.58*talk, '#ff8684');
    }
    if (mouse) {
      for (const s of sides) {
        arc(c,ink,.59, 0,1.03, s*.81,2.68, s*2.11,1.31);
        const visible = unit(1 - 1.52*s*x);
        if (!visible) continue;
        for (const j of [-1,1]) {
          arc(c,ink,.37, 4.17*s,1+j*.49, 8*s,.26+j*1.1, s*(5.2+8.48*visible),1.1+j*(2.58+v.beat));
        }
      }
      oval(c, 0,-.23 + sniff*.42, 1.58,1.07, '#e87983',.62);
      oval(c, -.46,-.58 + sniff*.42, .46,.23, cream);
    } else arc(c,ink,.78, -1.48,.11, 0,2.28, 1.48,.11);
  }
  c.restore();
}

export function face(c, v, hx, hy) {
  const { p, iris, pet, turn, rest } = v;
  const bird = pet === 'quire', coati = pet === 'tamar';
  const yaw = p.facing + .13 * p.turn + .12 * (p.gazeY * v.x - p.gazeX * v.z);
  const x = cos(yaw), z = sin(yaw);
  c.save();
  c.translate(hx, hy);
  c.rotate(p.tilt + .27*rest + .06*turn - .11*v.up*x + .13*p.purr);
  if (iris) c.scale(1.04,1.04);
  c.anchor('head',0,0,bird ? 9.32 : 10.85);
  if (bird) crane(c,v,x,z);
  else roundHead(c,v,x,z);
  c.globalAlpha = unit((z+.36)/.13);
  for (const s of sides) {
    const visible = unit((z + .55 - .95*x*s) * 2.3);
    if (visible < .08) continue;
    const u = (bird ? 6.46 : 7.08)*x + s*(bird ? 3.68 : 4.38) * (.49+.51*abs(z));
    const width = visible * (1 - .19*max(0,s*x));
    if (!coati) oval(c,u+s*.94*width,2.8,1.57*width,.82, '#ff907f');
    eye(c, v, u, .23, bird ? 1.54 : coati ? 1.58 : 1.74, width);
  }
  if (!bird && z > -.36) muzzle(c,v,x);
  c.restore();
}
