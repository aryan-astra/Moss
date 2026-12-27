const clamp = x => Math.max(0, Math.min(1, x));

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
