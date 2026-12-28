import { drawCompanion, sparkle } from './companions.js';
import { drawHeadphones } from './headphones.js';

const { PI, sin, cos, min, max } = Math;
const tau = PI * 2;
const frame = 69;
const rim = '#fffcf6';

function reaction(c, p) {
  c.lineJoin = c.lineCap = 'round';
  c.strokeStyle = rim;
  if (p.sleep > .8) {
    for (let i = 0; i < 2; i++) {
      const age = (p.time * .46 + i / 2) % 1;
      const x = 11 + 6 * age, y = -22 - 17 * age;
      const size = 3 + age * 2;
      c.globalAlpha = sin(PI * age);
      c.beginPath();
      c.moveTo(x, y - size);
      c.lineTo(x + size, y - size);
      c.lineTo(x, y);
      c.lineTo(x + size, y);
      c.strokeStyle = rim;
      c.lineWidth = 2.6;
      c.stroke();
      c.strokeStyle = '#72a8ee';
      c.lineWidth = 1.45;
      c.stroke();
    }
  } else if (p.action === 'busy' || p.action === 'speak') {
    const talking = p.action === 'speak';
    c.fillStyle = '#6683ee';
    c.lineWidth = 1.4;
    for (let i = 0; i < 3; i++) {
      const wave = .5 + .5 * sin(7 * p.time - i * 1.3);
      c.beginPath();
      if (talking) {
        const side = cos(p.facing) < 0 ? -1 : 1;
        const angle = (i - 1) * .59;
        const r = 6 + wave * 3;
        c.moveTo(side * (16 + 3 * cos(angle)), -31 + 3 * sin(angle));
        c.lineTo(side * (16 + r * cos(angle)), -31 + r * sin(angle));
        c.strokeStyle = rim;
        c.lineWidth = 4;
        c.stroke();
        c.strokeStyle = '#ec9853';
        c.lineWidth = 1.4;
      } else {
        c.arc((i - 1) * 5, -42 - 1.7 * wave, 1.2 + .5 * wave, 0, tau);
        c.fill();
      }
      c.stroke();
    }
  } else if (p.purr || p.dizzy > .3) {
    c.fillStyle = p.purr ? '#ff729e' : '#ffbf35';
    c.lineWidth = 1.45;
    for (let i = -1; i <= 1; i++) {
      const t = p.time * 6 + i * tau / 3;
      const x = 14 * cos(t), y = -42 + sin(t) * 2.6;
      if (p.purr) {
        c.beginPath();
        c.moveTo(x, y + 3);
        c.bezierCurveTo(x - 6.8, y - 1, x - 2.4, y - 5, x, y - 2);
        c.bezierCurveTo(x + 2.4, y - 5, x + 6.8, y - 1, x, y + 3);
      } else {
        sparkle(c, x, y, 3.7);
      }
      c.stroke();
      c.fill();
    }
  }
}

// Optional head output is in backing pixels, after every local transform.
export function createPainter(canvas, head) {
  head ??= {};
  const stamp = canvas.ownerDocument.createElement('canvas');
  const c = canvas.getContext('2d');
  const sprite = stamp.getContext('2d');

  // Measure the same painted contact used by the desktop. Transforming
  // the fingertip here includes any local bend, rotation or projection.
  let contact, load, groundX, groundY;
  sprite.anchor = (kind, x, y, weight) => {
    const foot = kind === 'foot' && weight > 0;
    const face = kind === 'head';
    if (!foot && !face && (kind !== 'paw' || !contact)) return;
    const m = sprite.getTransform();
    const px = m.a * x + m.c * y + m.e, py = m.b * x + m.d * y + m.f;
    if (face) {
      head.x = px;
      head.y = py;
      head.radius = weight * Math.hypot(m.a, m.b);
      head.angle = Math.atan2(m.b, m.a);
      return;
    }
    if (foot) {
      groundX += px * weight;
      groundY += py * weight;
      load += weight;
      return;
    }
    contact.x += px;
    contact.y += py;
    contact.count++;
  };

  function shadow(x, y, rx, ry, opacity) {
    c.save();
    c.translate(x, y);
    c.scale(rx, ry);
    c.globalAlpha = opacity;
    const shade = c.createRadialGradient(0, 0, 0, 0, 0, 1);
    shade.addColorStop(0, '#151522');
    shade.addColorStop(1, '#15152200');
    c.fillStyle = shade;
    c.fillRect(-1, -1, 2, 2);
    c.restore();
  }

  return (pet, p, variant, rise = 0) => {
    load = groundX = groundY = 0;
    head.radius = 0;
    contact = p.attack > 0 ? { x: 0, y: 0, count: 0 } : null;
    const { width, height } = canvas;
    if (!width || !height) return;
    const artHeight = rise > 0 ? width : height;
    if (stamp.width !== width || stamp.height !== artHeight) {
      stamp.width = width;
      stamp.height = artHeight;
    }
    const scale = min(width, artHeight) / frame;
    const center = width / 2, feet = artHeight / 2 + frame * .3 * scale;
    sprite.clearRect(0, 0, width, artHeight);
    sprite.save();
    sprite.translate(center, feet);
    const squash = p.squash || 0;
    sprite.scale(scale * (1 + .5 * squash), scale * (1 - squash));
    sprite.singleOutline = true;
    drawCompanion(sprite, p, pet, variant);
    sprite.restore();
    if (p.music && head.radius > 0) drawHeadphones(sprite, head, p, pet);

    // Form a single sticker edge around the silhouette, including overlapping limbs.
    // Composite at native resolution to keep the original ink strokes sharp.
    c.save();
    c.resetTransform();
    c.clearRect(0, 0, width, height);
    const border = scale * 1.05;
    for (let i = 0; i < 8; i++) {
      c.drawImage(stamp, cos(i * PI / 4) * border, sin(i * PI / 4) * border);
    }
    c.globalCompositeOperation = 'source-in';
    c.fillStyle = rim;
    c.fillRect(0, 0, width, height);
    c.globalCompositeOperation = 'source-over';
    c.drawImage(stamp, 0, 0);
    c.translate(center, feet);
    c.scale(scale, scale);
    c.save();
    c.globalCompositeOperation = 'destination-over';
    // One soft shadow, anchored to the feet at rest and the body in
    // motion. Changing support legs should never jerk it across the floor.
    const air = min(1, max(p.jump || 0, p.flying || 0, p.climb || 0));
    const blend = p.spin || p.dizzy ? 0
      : (1 - p.travel) * max(0, 1 - rise / 3) / ((1 + load) * scale);
    const x = (groundX - center * load) * blend;
    const y = (groundY - feet * load) * blend;
    if (air < 1) shadow(x, 1 + rise + max(-1.7, min(1.7, y)), 17, 3.825, .24 * (1 - air) ** 2);
    c.restore();
    reaction(c, p);
    c.restore();
    if (contact?.count) {
      return {
        x: (contact.x / contact.count - center) / scale,
        y: (contact.y / contact.count - (feet - 18 * scale)) / scale,
      };
    }
  };
}
