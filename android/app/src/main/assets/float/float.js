import { createFooting, normalizeLook, petNames } from '../pet/art/companions.js';
import { createMotion } from '../pet/art/motion.js';
import { createPainter } from '../pet/art/paint.js';
import { createSounds } from '../pet/art/sound.js';

const canvas = document.querySelector('canvas');
const paint = createPainter(canvas);
const model = createMotion();
const sounds = createSounds();
const prefersStill = matchMedia('(prefers-reduced-motion: reduce)');
let footing = createFooting();
let previous, still, suspended = false;
let idle = 0, pat = Infinity, spring = Infinity, impulse = 0;
let lookX = 0, lookY = 0, gripSide = 1;
let swivel = Infinity, turn = 1;
let appearance;

function suspend() {
  sounds.pause();
  suspended = true;
}

document.addEventListener('visibilitychange', () => {
  if (document.hidden) suspend();
});
window.addEventListener('pagehide', suspend);

// WindowManager owns movement and cadence. Each sample describes the ground
// under the paws in display dp, even while the window itself is being dragged.
window.mossFrame = frame => {
  const { size, time, x, y, vx, vy, dragging, sound, paused } = frame;
  const last = previous;
  previous = { ...frame };
  const pet = petNames.includes(frame.pet) ? frame.pet : 'midnight';
  const variant = frame.variant === 'anime' ? 'anime' : 'original';
  const reduced = frame.reducedMotion || prefersStill.matches;
  const changed = !last || frame.pet !== last.pet || time < last.time;
  const edited = changed || frame.coatColor !== last.coatColor || frame.eyeColor !== last.eyeColor
    || frame.earColor !== last.earColor || frame.eyeSize !== last.eyeSize || frame.earSize !== last.earSize;
  if (edited) appearance = normalizeLook(frame);
  if (changed || (last.sound && !sound)) sounds.pause();
  if (changed) {
    model.reset();
    idle = lookX = lookY = 0;
    pat = spring = swivel = Infinity;
  }
  const freeze = paused || document.hidden;
  if (freeze && !suspended) suspend();
  const elapsed = changed || suspended ? 0 : time - last.time;
  const resize = changed || size !== last.size;
  const rotated = !changed && frame.rotation !== last.rotation;
  const turned = !changed && frame.reactToTurns !== false &&
    (rotated || frame.deviceTurn !== last.deviceTurn);
  if (resize || suspended || rotated) footing = createFooting();
  if (resize) {
    const pixels = Math.round(size * 1.55 * devicePixelRatio);
    canvas.width = canvas.height = pixels;
  }
  if (freeze && !resize && !edited && frame.variant === last.variant) return;
  suspended = freeze;

  // Match the shared 69-unit artboard exactly. A change of size or a resume
  // after hiding the display must never count as a stride.
  const units = 69 / (size * 1.55);
  const distance = !elapsed || resize || rotated ? 0 : Math.hypot(x - last.x, (y - last.y) / .62) * units;
  const speed = Math.hypot(vx, vy);
  const moving = speed * units > 3 && (frame.roam || dragging || distance > 0);
  const tapped = !freeze && !changed && frame.tap !== last.tap;
  const grabbed = !freeze && !changed && dragging && !last.dragging;
  const dropped = !freeze && !changed && !dragging && last.dragging;
  // A display rotation changes the coordinate system under the pet. Look
  // into the turn instead of running across the new screen in one frame.
  // Physical rotation and the subsequent display layout can arrive in
  // adjacent frames. Give each gesture just one head tilt.
  if (turned && !freeze && !reduced && !dragging && swivel > .48) {
    turn = rotated ? ((frame.rotation - last.rotation + 4) % 4 === 3 ? -1 : 1) : Math.sign(frame.deviceTurn);
    swivel = 0;
    lookX = .62 * turn;
    lookY = .7;
  } else swivel += elapsed;
  if (moving) {
    lookX = vx / speed;
    lookY = vy / speed;
  }
  if (grabbed) gripSide = lookX < 0 ? -1 : 1;
  idle = moving || dragging || tapped || dropped || turned ? 0 : idle + elapsed;
  pat = dragging ? Infinity : tapped ? 0 : pat + elapsed;
  if (tapped || grabbed || dropped) {
    impulse = grabbed ? -.1 : dropped ? .18 : .14;
    spring = 0;
    if (sound && !dropped) sounds.play(pet, tapped ? 'pat' : 'both');
  } else spring += elapsed;

  const pose = model.pose;
  if (reduced) {
    if (!resize && !edited && still === (pat < 1.2) && last.variant === frame.variant) return;
    still = pat < 1.2;
    model.reset();
    if (still) {
      pose.action = 'pat';
      pose.purr = 1;
    }
  } else if (!freeze) {
    still = undefined;
    // Keep the eyes on the path for a beat after stopping. During pickup
    // both forepaws close in front of the chest and the back legs trail.
    const aim = size * .46 * Math.max(0, 1 - idle / 2);
    const grip = dragging || model.attacking;
    const stroking = pat < 1.2 && !moving;
    const dt = Math.min(.5, elapsed);
    const steps = Math.max(1, Math.ceil(dt * 60));
    const state = {
      vx: moving ? vx : 0, vy: moving ? vy : 0, distance: moving ? distance / steps : 0,
      dx: grip ? .17 * size * gripSide : aim * lookX, dy: grip ? .3 * size : aim * lookY,
      size: size * 1.55 / 1.65, speed: 1, action: stroking ? 'pat' : null,
      age: stroking ? pat : idle, dragging, pressed: dragging, side: dragging ? 0 : 1,
    };
    for (let i = 0; i < steps; i++) model.step(dt / steps, state);
    if (pat < 1.2 && moving) pose.purr = Math.sin(Math.PI * pat / 1.2);
    if (swivel < 1) pose.tilt += turn * .36 * Math.sin(2 * Math.PI * swivel) * (1 - swivel);
    if (spring < .8) pose.squash = impulse * Math.exp(-8 * spring) * Math.sin(23 * spring);
    pose.squash -= .04 * pose.drag;
  }
  // On a phone the pet is picked up directly. Keep the paws under the
  // chin, with less of a forward bow than a pet chasing a desktop pointer.
  const drawing = pose.drag > .001 ? { ...pose, drag: pose.drag * .24 } : pose;
  drawing.look = appearance;
  drawing.plant = footing(pet, drawing, x * units, y * units);
  paint(pet, drawing, variant);
};
