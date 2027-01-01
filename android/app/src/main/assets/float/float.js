import { createFooting, normalizeLook, petNames } from '../pet/art/companions.js';
import { createMotion } from '../pet/art/motion.js';
import { createPainter } from '../pet/art/paint.js';
import { nextReaction } from './reactions.js';

const canvas = document.querySelector('canvas');
const paint = createPainter(canvas);
const model = createMotion();
const prefersStill = matchMedia('(prefers-reduced-motion: reduce)');
let footing = createFooting();
let previous, reaction;
let idle = 0, spring = Infinity, impulse = 0;
let lookX = 0, lookY = 0, gripSide = 1;
let swivel = Infinity, turn = 1;
let appearance;
let options, deferred;

function suspend() {
  // Never replay a missed tap, turn or shake after unlocking the display.
  previous = reaction = deferred = null;
}

document.addEventListener('visibilitychange', () => {
  if (document.hidden) suspend();
  else if (deferred) {
    const sample = deferred;
    deferred = null;
    window.mossFrame(sample);
  }
});
window.addEventListener('pagehide', suspend);

// WindowManager owns movement and cadence. Each sample describes the ground
// under the paws in display dp, even while the window itself is being dragged.
window.mossFrame = (sample, settings) => {
  // The service sends the complete settings only on first paint and edits.
  // Replace them as a unit so clearing a custom color restores the default.
  if (settings) options = settings;
  if (sample.paused) return suspend();
  if (document.hidden) {
    // A resume sample can arrive before the WebView becomes visible. Keep
    // just the last one, since a static pet won't get a second idle frame.
    suspend();
    deferred = sample;
    return;
  }
  const frame = { ...options, ...sample };
  const { size, time, x, y, vx, vy, dragging } = frame;
  const last = previous;
  const pet = petNames.includes(frame.pet) ? frame.pet : 'moss';
  const variant = frame.variant === 'anime' ? 'anime' : 'original';
  const reduced = frame.reducedMotion || prefersStill.matches;
  const music = !!frame.music && frame.reactToMusic !== false;
  frame.reduced = reduced;
  frame.music = music;
  previous = frame;
  const changed = !last || frame.pet !== last.pet || time < last.time;
  const reset = changed || reduced !== last.reduced;
  const edited = changed || frame.coatColor !== last.coatColor || frame.eyeColor !== last.eyeColor
    || frame.earColor !== last.earColor || frame.eyeSize !== last.eyeSize || frame.earSize !== last.earSize;
  if (edited) appearance = normalizeLook(frame);
  if (reset) {
    model.reset();
    idle = lookX = lookY = 0;
    spring = swivel = Infinity;
  }
  const elapsed = reset ? 0 : time - last.time;
  const resize = changed || size !== last.size;
  const rotated = !reset && frame.rotation !== last.rotation;
  const turned = !reset && frame.reactToTurns !== false &&
    (rotated || frame.deviceTurn !== last.deviceTurn);
  if (resize || reset || rotated) footing = createFooting();
  if (resize) {
    const pixels = Math.round(size * 1.55 * devicePixelRatio);
    canvas.width = canvas.height = pixels;
  }
  // Match the shared 69-unit artboard exactly. A change of size or a resume
  // after hiding the display must never count as a stride.
  const units = 69 / (size * 1.55);
  const distance = !elapsed || resize || rotated ? 0 : Math.hypot(x - last.x, (y - last.y) / .62) * units;
  const speed = Math.hypot(vx, vy);
  const moving = speed * units > 3 && (frame.roam || dragging || distance > 0);
  const oldReaction = reaction;
  reaction = nextReaction(reaction, frame, reset ? null : last, reduced);
  const tapped = reaction?.action === 'pat' && reaction !== oldReaction;
  const grabbed = !reset && dragging && !last.dragging;
  const dropped = !reset && !dragging && last.dragging;
  // A display rotation changes the coordinate system under the pet. Look
  // into the turn instead of running across the new screen in one frame.
  // Physical rotation and the subsequent display layout can arrive in
  // adjacent frames. Give each gesture just one head tilt.
  if (dragging || frame.reactToTurns === false) swivel = Infinity;
  else if (turned && !reduced && swivel > .48) {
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
  idle = moving || dragging || reaction || dropped || turned ? 0 : idle + elapsed;
  // Let the gaze settle while listening without banking a nap for the
  // instant playback stops.
  if (music) idle = Math.min(idle, 2.1);
  if (tapped || grabbed || dropped) {
    impulse = grabbed ? -.1 : dropped ? .18 : .14;
    spring = 0;
  } else spring += elapsed;

  const pose = model.pose;
  if (reduced) {
    if (!resize && !reset && !edited && !!reaction === !!oldReaction && last.variant === frame.variant
        && last.music === music && last.outfit === frame.outfit && last.mittens === frame.mittens
        && last.thread === frame.thread) return;
    model.reset();
    if (reaction) {
      pose.action = 'pat';
      pose.purr = 1;
    }
  } else {
    // Keep the eyes on the path for a beat after stopping. During pickup
    // both forepaws close in front of the chest and the back legs trail.
    const aim = size * .46 * Math.max(0, 1 - idle / 2);
    const grip = dragging || model.attacking;
    const age = reaction ? time - reaction.start : idle;
    const walkingPat = reaction?.action === 'pat' && moving;
    const dt = Math.min(.5, elapsed);
    // Settled poses use time-based easing and have no stride to integrate.
    // Don't replay 30 simulation ticks for a single half-second nap frame.
    const steps = idle > 2.1 && !grip ? 1 : Math.max(1, Math.ceil(dt * 60));
    const state = {
      pet, music,
      vx: moving ? vx : 0, vy: moving ? vy : 0, distance: moving ? distance / steps : 0,
      dx: grip ? .17 * size * gripSide : aim * lookX, dy: grip ? .3 * size : aim * lookY,
      size: size * 1.55 / 1.65, speed: 1, action: walkingPat ? null : reaction?.action ?? null,
      age, dragging, pressed: dragging, side: dragging ? 0 : 1,
    };
    for (let i = 0; i < steps; i++) model.step(dt / steps, state);
    if (walkingPat) pose.purr = Math.sin(Math.PI * age / 1.2);
    if (swivel < 1) pose.tilt += turn * .36 * Math.sin(2 * Math.PI * swivel) * (1 - swivel);
    if (spring < .8) pose.squash += impulse * Math.exp(-8 * spring) * Math.sin(23 * spring);
    pose.squash -= .04 * pose.drag;
  }
  // On a phone the pet is picked up directly. Keep the paws under the
  // chin, with less of a forward bow than a pet chasing a desktop pointer.
  const drawing = pose.drag > .001 ? { ...pose, drag: pose.drag * .24 } : pose;
  drawing.look = appearance;
  drawing.music = music;
  drawing.outfit = frame.outfit;
  drawing.thread = frame.thread;
  drawing.mittens = frame.mittens;
  drawing.plant = footing(pet, drawing, x * units, y * units);
  paint(pet, drawing, variant);
};
