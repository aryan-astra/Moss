// The stride curve cancels forward motion. A turning shoulder, a change in
// stride length or an off-axis approach can still pull a planted toe along.
// Remember its contact in screen space until toe-off, independently for
// each instance and each limb. x and y use the artist's drawing units.
export function createFooting() {
  const feet = [];
  let lastPet, lastTime, lastX, lastY;
  return (pet, pose, x, y) => {
    const { action, time, travel } = pose;
    const walking = !action || action === 'walk' || action === 'run' || action === 'bound' || action === 'idle';
    const active = walking && travel > .05 && !pose.paw && !pose.jump && !pose.climb
      && !pose.lift && !(Math.abs(pose.spin) > .01) && !pose.dizzy && !(pose.drag > .01);
    if (!active || pet !== lastPet || time < lastTime || time - lastTime > .12
        || Math.hypot(x - lastX, y - lastY) > 14) feet.length = 0;
    lastPet = pet;
    lastTime = time;
    lastX = x;
    lastY = y;
    if (!active) return;

    const blend = Math.min(1, (travel - .05) / .45);
    return (pair, side, toe, lift) => {
      const index = 2 * pair + (side > 0 ? 1 : 0);
      const pin = feet[index];
      const u = x + toe[0], v = y + toe[1];
      if (lift > 0) {
        // Carry the last correction through toe-off. Release it smoothly
        // on the upswing and never reapply it on the way down.
        if (!pin) return;
        if (lift < pin.lift) {
          feet[index] = null;
          return;
        }
        pin.lift = lift;
        toe[0] += pin.dx * (1 - lift) * blend;
        toe[1] += pin.dy * (1 - lift) * blend;
      } else if (!pin || pin.lift) {
        feet[index] = { x: u, y: v, dx: 0, dy: 0, lift: 0 };
      } else {
        const dx = pin.x - u, dy = pin.y - v;
        // In a hairpin the body can cross its own track. Let the paw pivot
        // within a pad's width instead of stretching the leg across the body.
        const scale = 1 / Math.max(1, Math.hypot(dx, dy) / 4.2);
        pin.dx = dx * scale;
        pin.dy = dy * scale;
        toe[0] += pin.dx * blend;
        toe[1] += pin.dy * blend;
        pin.x = x + toe[0];
        pin.y = y + toe[1];
      }
    };
  };
}

// Some artists draw a foot with separate coordinates in a scaled space.
export function contactPoint(p, pair, side, x, y, lift, scale = 1) {
  const toe = [x * scale, y * scale];
  p.plant?.(pair, side, toe, lift);
  toe[0] /= scale;
  toe[1] /= scale;
  return toe;
}
