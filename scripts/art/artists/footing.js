const padWidth = 4.2;

// The stride curve cancels forward motion. A turning shoulder, a change in
// stride length or an off-axis approach can still pull a planted toe along.
// Remember its contact in screen space until toe-off, independently for
// each instance and each limb. x and y use the artist's drawing units.
export function createFooting() {
  const feet = [];
  let lastPet, lastTime, lastX, lastY, lastFacing;
  let settleUntil = -Infinity, nextStep = -Infinity;
  return (pet, pose, x, y) => {
    const { action, time, travel, facing } = pose;
    const walking = !action || action === 'walk' || action === 'run' || action === 'bound' || action === 'idle';
    // Swipe windup raises the reaching paw, not the supporting feet.
    const swipe = action === 'left' || action === 'right' || action === 'both' || action === 'drag';
    const grounded = (walking || swipe) && !pose.jump && !pose.climb && !pose.flying
      && (swipe || !pose.lift) && !(Math.abs(pose.spin) > .01) && !pose.dizzy;
    const continuous = pet === lastPet && time >= lastTime && time - lastTime <= .12
      && Math.hypot(x - lastX, y - lastY) <= 14;
    const turning = Math.abs(pose.turn) > .01 || (continuous && Math.abs(facing - lastFacing) > .001);
    if (!grounded || !continuous) {
      feet.length = 0;
      settleUntil = nextStep = -Infinity;
    }
    lastPet = pet;
    lastTime = time;
    lastX = x;
    lastY = y;
    lastFacing = facing;
    if (!grounded) return;
    const moving = travel > .035;
    const settling = !moving && !turning && !swipe;
    if (!settling) settleUntil = time + .48;
    else if (time >= settleUntil) {
      feet.length = 0;
      return;
    }

    // Most artists use pair 0 for hind feet, 1 for hands. Artists with
    // mirrored hands or additional legs can reserve each limb explicitly.
    const hand = action === 'left' ? -1 : action === 'right' ? 1 : 0;
    return (pair, side, toe, lift, reserved = swipe && pair && (!hand || side === hand)) => {
      const index = 2 * pair + (side > 0 ? 1 : 0);
      if (reserved) {
        feet[index] = null;
        return;
      }
      const pin = feet[index];
      const u = x + toe[0], v = y + toe[1];
      // At rest the phase can freeze mid-swing. Artists scale out the
      // lift with travel, so begin supporting that foot again on landing.
      if (moving && lift > 0) {
        // Carry the last correction through toe-off. Release it smoothly
        // on the upswing and never reapply it on the way down.
        if (!pin) return;
        if (lift < pin.lift) {
          feet[index] = null;
          return;
        }
        pin.duration = 0;
        pin.lift = lift;
        toe[0] += pin.dx * (1 - lift);
        toe[1] += pin.dy * (1 - lift);
      } else if (!pin || pin.lift) {
        feet[index] = { x: u, y: v, dx: 0, dy: 0, lift: 0, duration: 0 };
      } else {
        const dx = pin.x - u, dy = pin.y - v;
        const distance = Math.hypot(dx, dy);
        // Near full extension, take a short step to the new footprint.
        // Stagger feet while settling. A sudden reversal has priority
        // over the schedule so it cannot drag a leg across the body.
        const ready = time >= nextStep && !feet[index ^ 1]?.duration;
        if (!pin.duration && (distance > padWidth || (ready && distance > (settling ? .35 : 3.4)))) {
          pin.start = time;
          pin.duration = moving ? .075 : .11;
          pin.height = Math.min(1.3, distance * .46);
          nextStep = time + .045;
        }
        const t = pin.duration ? Math.min(1, (time - pin.start) / pin.duration) : 0;
        const rise = pin.duration ? 4 * pin.height * t * (1 - t) : 0;
        // Keep even a vertical correction inside one pad of the natural pose.
        const weight = (1 - t * t * (3 - 2 * t)) / Math.max(1, distance / (padWidth - rise));
        pin.dx = dx * weight;
        pin.dy = dy * weight - rise;
        toe[0] += pin.dx;
        toe[1] += pin.dy;
        if (t === 1) {
          pin.x = u;
          pin.y = v;
          pin.duration = 0;
        }
      }
    };
  };
}

// Some artists draw a foot with separate coordinates in a scaled space.
export function contactPoint(p, pair, side, x, y, lift, scale = 1, reserved) {
  const toe = [x * scale, y * scale];
  p.plant?.(pair, side, toe, lift, reserved);
  toe[0] /= scale;
  toe[1] /= scale;
  return toe;
}
