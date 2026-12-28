const clamp = x => Math.max(0, Math.min(1, x));

// A gesture belongs to the shoulder. Project its sideways and forward
// offsets through the same turn as the torso. A pointer is already in
// drawing coordinates and must never pass through this projection.
export function localHand(p, side, sx, sy, out, forward, dy) {
  const x = Math.cos(p.facing), z = Math.sin(p.facing);
  const across = side * out;
  return [sx + across * z + forward * x, sy + dy + .24 * (forward * z - across * x)];
}

// The sign marks the paw already in contact. Only its partner eases in.
// Use the same weight when averaging the two painted tips for the grip.
export function supportWeight(p, side) {
  if (p.action !== 'drag' && p.action !== 'both') return 1;
  return clamp(1 + side * (p.supportPaw || 0));
}

// Aim is relative to the torso. Start shifting weight as the paw lifts,
// then rear fully for a catch above the crown. A wall supplies its own pose.
export function rise(p) {
  const high = clamp((-(p.aimY || 0) - 4) / 14);
  const hit = Math.max(p.attack || 0, p.drag || 0);
  const wind = Math.max(0, (p.paw || 0) - hit);
  return high * high * (3 - 2 * high) * clamp(hit + .25 * wind) * (1 - clamp(p.climb || 0));
}

// Measure from the final shoulder, after the body has leaned. Ease the
// last eighth of extension from unit speed to zero without changing aim.
export function limitReach(sx, sy, tx, ty, span) {
  if (span <= 0) return [sx, sy];
  const dx = tx - sx, dy = ty - sy;
  const distance = Math.hypot(dx, dy);
  const slack = span / 8;
  if (distance <= span - slack) return [tx, ty];
  const remaining = Math.max(0, span + slack - distance);
  const scale = (span - remaining * remaining / (4 * slack)) / distance;
  return [sx + dx * scale, sy + dy * scale];
}

// Local gestures pass under the cheek in profile. Continue the ellipse
// along its tangent near the edge so the wrist can rise smoothly beside
// the face. Aimed overhead catches use their own path above the brow.
export function clearFace(sx, sy, tx, ty, span, cx, cy, rx, ry) {
  const [x, y] = limitReach(sx, sy, tx, ty, span);
  const cheek = u => {
    const dx = Math.abs(u - cx) / rx;
    const edge = .9;
    return cy + ry * (dx < edge ? Math.sqrt(1 - dx * dx)
      : (1 - edge * dx) / Math.sqrt(1 - edge * edge));
  };
  const chin = cheek(x);
  if (span <= 0 || y >= chin) return [x, y];
  if ((x - sx) ** 2 + (chin - sy) ** 2 <= span * span) return [x, chin];
  // The outer arc can lie beyond the elbow's reach. Slide the wrist down
  // the cheek until it meets the reach circle.
  let from = 0, to = 1, wristX = sx, wristY = sy + span;
  for (let i = 0; i < 9; i++) {
    const a = (from + to) / 2;
    const u = sx + a * (x - sx);
    const w = cheek(u);
    if ((u - sx) ** 2 + (w - sy) ** 2 <= span * span) {
      from = a;
      wristX = u;
      wristY = w;
    } else to = a;
  }
  return [wristX, wristY];
}
