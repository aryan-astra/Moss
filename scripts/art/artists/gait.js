const tau = 2 * Math.PI;

// Native gesture previews have an attack envelope but no pointer. A live
// web click can also land exactly on the origin of the drawing.
export function hasPawTarget(p) {
  return p.aimX != null && p.aimY != null && (p.aimX !== 0 || p.aimY !== 0
    || (p.attack > 0 && (p.action == null || p.action === 'idle')));
}

// Phase is in radians from touchdown. Distance is the body's travel in
// drawing units per cycle. Stance is the fraction spent on the ground.
export function pawStep(phase, distance, stance) {
  const cycle = phase / tau;
  const t = cycle - Math.floor(cycle);
  // Cancelling the body's forward motion plants the foot in world space.
  const ground = stance * .5 - t;
  if (t <= stance) return { forward: distance * ground, lift: 0, roll: 0 };

  // Recover one full stride in the air. Smoothstep has zero slope at both
  // ends, so the foot matches ground velocity at toe-off and touchdown.
  const swing = (t - stance) / (1 - stance);
  const advance = swing * swing * (3 - 2 * swing);
  return {
    forward: distance * (ground + advance),
    lift: Math.sin(Math.PI * swing) ** 2,
    roll: Math.sin(tau * swing),
  };
}
