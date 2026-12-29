import { border, tint } from './look.js';
import { pawStep } from './gait.js';
import { contactPoint } from './footing.js';
import { limitReach, localHand, rise, supportWeight } from './reach.js';
import { garment, mitten } from './wardrobe.js';

const { PI, abs, sin, cos, max, min, sqrt } = Math;
const unit = n => max(0, min(1, n));
const mix = (a, b, t) => a + (b - a) * t;
const sides = [-1, 1];
const ink = '#281e31';
const orange = '#ffa038';
const ember = '#eb6423';
const coats = {
  puck: { penguin: true, light: '#516792', down: '#354771', shade: '#243052', wing: '#304066', belly: '#fff6df', eye: '#54bfff' },
  waffle: { chick: true, light: '#fff19a', down: '#ffe06a', shade: '#ffb841', wing: '#ffcd48', belly: '#fff1bb', eye: '#e68b37' },
  skipper: { pilot: true, light: '#ffffff', down: '#fffdf5', shade: '#eadfea', wing: '#fff9ef', belly: '#ffffff', eye: '#24ceda' },
};

function plumage(coat, color) {
  if (!color) return coat;
  const dye = swatch => tint(swatch, color, coat.down);
  return { ...coat, down: color, shade: dye(coat.shade), wing: dye(coat.wing), light: dye(coat.light) };
}

function fill(c, color, width = .93) {
  c.closePath();
  c.fillStyle = color;
  c.fill();
  border(c, width, ink);
}

function oval(c, x, y, w, h, color, width = 0) {
  c.beginPath();
  c.ellipse(x, y, w, h, 0, 0, 2 * PI);
  fill(c, color, width);
}

function arc(c, x, y, a, b, u, v, color, width) {
  c.beginPath();
  c.moveTo(x, y);
  c.quadraticCurveTo(a, b, u, v);
  c.strokeStyle = color;
  c.lineWidth = width;
  c.stroke();
}

// The fingertips stay together on the catch. Flapping travels through the
// shoulder and elbow so it can continue even when stride has stopped.
export function wingPose(p, pet) {
  const drag = p.drag > .01 ? p.drag : 0;
  const show = p.action === 'wave' || p.action === 'dance';
  const reach = show || p.jump ? 0 : max(p.paw, drag);
  const hit = min(reach, max(drag, p.attack ?? reach));
  const high = reach ? rise(p) : 0;
  const left = p.side === 1 ? 0 : supportWeight(p, -1);
  const right = p.side === -1 ? 0 : supportWeight(p, 1);
  const pair = min(left, right);
  const rate = pet === 'ayush' ? 29 : pet === 'lark' ? 23 : pet === 'puck' ? 10 :
    pet === 'waffle' ? 19 : pet === 'skipper' ? 16 : 14;
  const phase = p.time * rate;
  const flutter = sin(phase + .22 * sin(phase));
  const carry = high * drag * pair;
  const lift = high * (pet === 'puck' ? 2.42 : 3.12) + carry * (3.47 - .61 * sin(phase - .8));
  const music = (p.beat || 0) * (1 - max(reach, p.sleep));
  const aimX = p.aimX ?? 0, aimY = p.aimY ?? 0;
  const x = cos(p.facing), z = sin(p.facing);
  const display = show || p.action === 'speak';
  const lead = p.side || 1;
  const liftWing = p.action === 'wave' ? p.paw : 0;
  const guard = dir => dir * z + x * abs(x);
  return {
    reach, hit, high, pair, lift: lift + 1.4 * liftWing, carry, flutter, music, left, right, aimX,
    // Keep the same shoulder through a turn. The wrist leads the fan on
    // the outward sweep, then bends the primaries back on the return.
    display, lead, guard,
    flourish(s, ax, ay, dx, dy, bend) {
      const dance = p.action === 'dance', speaking = p.action === 'speak';
      const beat = dance ? s * cos(p.stride) : speaking ? sin(p.time * 12 + s) : p.sweep ?? 0;
      const open = dance ? .54 + .42 * beat : speaking ? .21 + .14 * beat :
        liftWing * (s === lead ? 1 : .13);
      const out = 11.5 - 2.78 * beat;
      const forward = 4.3 + 15.2 * x * x - 1.55 * beat;
      const [tx, ty] = localHand(p, s, ax, ay, out, forward, -10.9 - 3.45 * beat);
      // At three quarters the tip sweeps under the cheek before it rises
      // on the other side. Keep this arc continuous at the silhouette.
      const edge = unit((abs(tx - 3.8 * x) - 4) / 10);
      const height = mix(2.84, ty + 8.1 * x * x, edge * edge * (3 - 2 * edge));
      const [u, v] = limitReach(ax, ay, tx, height, pet === 'puck' ? 18.1 : 19.6);
      const wrist = (s * z + .63 * x) * (2.65 + 2.27 * beat);
      return [mix(dx, u - ax, open), mix(dy, v - ay, open), mix(bend, wrist, open), open];
    },
    // Convert the pointer into the same frame as the moving shoulder.
    target(dir, bx, by, angle, width = 1, height = 1) {
      const weight = dir < 0 ? left : right;
      if (!aimX && !aimY && p.side) {
        const [targetX, targetY] = localHand(p, dir, 0, 0, 20, 18.5, -1);
        return { dir, raise: reach * weight, hit: hit * weight, targetX, targetY };
      }
      const u = aimX - bx, v = aimY - 18 - by;
      const tx = (u * cos(angle) + v * sin(angle)) / width;
      const ty = (v * cos(angle) - u * sin(angle)) / height;
      // A short upward tap would end in the eye. Follow the cheek until
      // the crown clears the tip, or let two wings meet above the brow.
      const close = unit((14 - abs(tx)) / 8) * unit((-ty - 2) / 6) * unit((ty + 21) / 6);
      // A diagonal pull has room to lift beside the cheek before the
      // tips fold inward. Spread that turn over the height of the face.
      // A centered grip still needs to clear the eyes on a short tap.
      const lateral = unit((abs(aimX) - 5) / 13);
      const together = max(high, unit((-aimY - 2) / (3 + 12 * lateral)) * hit) * pair;
      const tuck = mix(together, together * together, lateral);
      const outside = guard(dir);
      return {
        dir, raise: reach * weight, hit: hit * weight,
        targetX: mix(tx, 10.8 * outside, close * (1 - pair)) * (1 - .7 * tuck) + dir * .33 * pair,
        targetY: mix(ty, min(ty, -22.42), together),
        together, flutter: carry * flutter, outside,
      };
    },
  };
}

// Keep the cursor on the first feather until its partner reaches it.
// Only an overlapping pair can support a contact between the two tips.
export function wingContact(c, pose, left, right) {
  if (left && right) {
    const separation = Math.hypot(left[0] - right[0], left[1] - right[1]);
    const lead = pose.left === pose.right ? (pose.aimX < 0 ? 0 : 1) : (pose.left > pose.right ? 0 : 1);
    const t = mix(lead, pose.right / (pose.left + pose.right), unit(2 - separation));
    c.anchor?.('paw', mix(left[0], right[0], t), mix(left[1], right[1], t), 0);
  } else {
    const tip = left || right;
    if (tip) c.anchor?.('paw', tip[0], tip[1], 0);
  }
}

// Pull the elbow around the cheek before unfolding the wrist. The shoulder
// rolls toward the sternum on a cross-body reach but stays on the chest.
export function reachWing(p, gesture, ax, ay, dx, dy, span) {
  const { dir, raise, hit, targetX, targetY, together = 0 } = gesture;
  const high = unit(-targetY / 15);
  const side = dir * sin(p.facing);
  const across = unit(-side * targetX / 11);
  const cock = raise - hit;
  const root = mix(side * 7.48 + cos(p.facing) * 2.25, dir * 7.94, together);
  ax = mix(ax, root, raise) - side * 6.7 * across * hit;
  ay = mix(ay, -.33 - 2.65 * high - 1.92 * together, raise) + .72 * across * hit;
  const angle = 2.38 + .16 * sin(12 * p.time + dir * .4);
  const [wx, wy] = localHand(p, dir, ax, ay, sin(angle) * 14.4, 10, cos(angle) * 14.4);
  const tx = ax + (1 - raise) * dx + cock * (wx - ax) + hit * (targetX - ax);
  const ty = ay + (1 - raise) * dy + cock * (wy - ay) + hit * (targetY - ay);
  const [x, y] = limitReach(ax, ay, tx, ty, span + 1.62 * together);
  const bend = side * (high * 6.34 - 1.5 - across * 4.5);
  return { ax, ay, dx: x - ax, dy: y - ay, bend };
}

// A folded wing has separate shoulder and wrist tangents. Trace both sides
// around a bowed elbow, then turn the tips inwards above the eyes. The last
// primary ends at the solved point even while the elbow pumps outwards.
export function claspWing(c, p, coat, gesture, joint) {
  const { ax, ay, dx, dy } = joint;
  const { dir, together = 0, flutter = 0, raise, outside = 0 } = gesture;
  const single = outside * unit((-dy - 7) / 10) * unit((10 - abs(dx)) / 8);
  const curve = mix(single, dir, together);
  if (!curve || dy > -5 || raise < .18) return false;
  const song = !!coat.crown, penguin = coat.penguin;
  const color = coat.ink || ink;
  const len = Math.hypot(dx, dy);
  const drive = penguin ? 1.11 * dir : song ? 2.07 : 1.58;
  const bow = min(.63 * len, (8.53 + drive * flutter) * abs(curve) * raise);
  const angle = Math.atan2(3.55 * bow, len);
  const a = cos(angle), b = sin(angle);
  const mid = .43 * len;
  const root = penguin ? 2.94 : 3.35, waist = penguin ? 2.63 : 3.03;
  const run = min(5.9, len * .31), end = min(2.8, len * .24);
  const w = penguin ? 1.64 : 2.35;
  const tx = len - a * end, ty = b * end;
  c.save();
  c.translate(ax, ay);
  c.rotate(Math.atan2(dy, dx));
  c.scale(1, Math.sign(curve));
  c.beginPath();
  c.moveTo(-root * b, root * a);
  c.bezierCurveTo(-root * b + run * a, root * a + run * b, mid - run, bow + waist, mid, bow + waist);
  c.bezierCurveTo(mid + run, bow + waist, tx + b * w - run * a, ty + a * w + run * b,
    tx + b * w, ty + a * w);
  if (penguin) {
    c.bezierCurveTo(len - .9 * a + w * b, .9 * b + w * a, len + .88 * b, .88 * a, len, 0);
    c.bezierCurveTo(len - .88 * b, -.88 * a, len - .9 * a - w * b, .9 * b - w * a, tx - b * w, ty - a * w);
  } else {
    const x = u => len + a * u, y = u => -b * u;
    c.quadraticCurveTo(x(.14) + 2.38 * b, y(.14) + 2.38 * a, x(-1.37) + .84 * b, y(-1.37) + .84 * a);
    c.bezierCurveTo(x(-.58) + .86 * b, y(-.58) + .86 * a, len + .48 * b, .48 * a, len, 0);
    c.bezierCurveTo(len - .48 * b, -.48 * a, x(-.58) - .86 * b, y(-.58) - .86 * a,
      x(-1.37) - .84 * b, y(-1.37) - .84 * a);
    c.quadraticCurveTo(x(.14) - 2.38 * b, y(.14) - 2.38 * a, tx - b * w, ty - a * w);
  }
  c.bezierCurveTo(tx - b * w - run * .62 * a, ty - a * w + run * .62 * b,
    mid + run * .57, bow - waist, mid, bow - waist);
  c.bezierCurveTo(mid - run * .54, bow - waist, root * b + run * .47 * a,
    -root * a + run * .47 * b, root * b, -root * a);
  c.bezierCurveTo(root * b - root * 1.3 * a, -root * a - root * 1.3 * b,
    -root * b - root * 1.3 * a, root * a - root * 1.3 * b, -root * b, root * a);
  const down = c.createLinearGradient(0, 0, len, 0);
  down.addColorStop(0, song ? coat.wing : coat.down);
  down.addColorStop(.47, coat.wing);
  down.addColorStop(1, song ? coat.tips : coat.shade);
  c.closePath();
  c.fillStyle = down;
  c.fill();
  border(c, .91, color);
  arc(c, -.8 * b, .8 * a, mid * .39 - b, bow + .66, mid, bow + .78,
    song ? coat.crown : penguin ? '#8194bd' : coat.light || '#fff', 1.25);
  c.translate(len, 0);
  c.rotate(-angle);
  if (p.mittens) mitten(c, p, -1.75, 0, 2.79, -PI / 2);
  else if (!penguin) {
    for (const i of sides) arc(c, -1.37, i * .84, -2.48, i * .92,
      -3.34, i * 1.06, color, .5);
  }
  c.restore();
  return true;
}

const flightProfiles = {
  lark:    { span: 21.5, stroke: 16.4, sweep: 12.3, coast: 2.93 },
  ayush:   { span: 18.9, stroke: 15.2, sweep: 10.7, coast: 3.82 },
  waffle:  { span: 15.6, stroke: 12.9, sweep:  9.1, coast: 3.43 },
  skipper: { span: 20.1, stroke: 15.8, sweep: 11.5, coast: 2.25 },
  ducky:   { span: 18.7, stroke: 15.2, sweep: 11.8, coast: 2.63 },
};

// Stride is the continuous wingbeat phase in flight. The wrist leads the
// tips on recovery, then opens the whole fan into a longer power stroke.
// Brief glides keep the wings extended without stopping the underlying beat.
export function wingStroke(p, pet, rest, reach) {
  const profile = flightProfiles[pet];
  if (!profile || p.action === 'dance' || p.action === 'wave') return null;
  const airborne = p.flying === true ? p.lift ?? 1 : p.flying ?? 0;
  const flight = unit(airborne) * (1 - max(reach, rest, p.jump || 0));
  if (!flight) return null;
  const { span, stroke, sweep, coast } = profile;
  const turn = p.turn || 0;
  const cruise = unit((-cos(p.time * coast) - .48) * 2.6);
  const glide = cruise * cruise * (3 - 2 * cruise) * unit(2 * flight - 1) *
    (1 - .72 * abs(turn)) * (.26 + .74 * p.sprint);
  const beat = p.stride + .19 * sin(p.stride);
  const flap = mix(sin(beat), .16 + .045 * sin(4 * p.time), glide);
  const wrist = cos(beat) * (1 - glide);
  const fold = max(0, wrist);
  const heave = mix(sin(beat - .79), .34 * sin(p.time * coast - .74), glide);
  const fan = flight * (.72 + .28 * max(glide, abs(turn)) - .3 * fold);
  const extent = span * (1 - .26 * flap * flap - .36 * fold + .04 * glide);
  const wind = sweep + 2.8 * flap + 1.98 * fold;
  const drop = -stroke * flap - 1.7;
  const bow = -3.51 - 4.48 * wrist;
  return {
    flight, heave, fan, spread: flight * (1 - .49 * fold),
    shoulder: flight * (.78 * flap + .54 * wrist),
    // Wing depth follows the anatomical side around the whole turn.
    project(x, side, depth, dx, dy, bend) {
      const far = max(0, depth);
      return [
        mix(dx, side * (extent + 4.1 * far) - x * (wind - 3.2 * depth - 1.8 * far), flight),
        mix(dy, drop - 3.25 * depth - 3.21 * far * max(0, flap) + side * 3.3 * turn, flight),
        mix(bend, side * bow + 3.16 * x, flight),
      ];
    },
  };
}

// Draw around the projected shoulder-to-tip chord. The primaries splay
// toward the trailing edge, then tuck behind the wrist on recovery. Using
// the projected span for the rake avoids mirroring the fan at vertical.
export function featherWing(c, p, coat, ax, ay, dx, dy, bend, spread, flight, depth, contact) {
  const length = Math.hypot(dx, dy);
  const outline = coat.ink || ink, down = coat.crown || coat.down;
  const tips = coat.tips || coat.shade;
  const far = unit(2.4 * depth) * flight;
  c.save();
  c.translate(ax, ay);
  c.rotate(Math.atan2(dy, dx));
  c.strokeStyle = outline;
  let roll = 0;
  if (length < 4.4) {
    c.beginPath();
    c.ellipse(.42 * length, 0, 3.15, 3.41, 0, 0, 2 * PI);
    c.fillStyle = coat.wing;
    c.fill();
    border(c, .94);
  } else {
    const root = 3.32 + .37 * spread;
    const width = 3.46 + 1.07 * spread + .54 * flight;
    const rake = max(-1, min(1, dx / 8)) * flight;
    const cut = (coat.crown ? 2.48 : 1.54) + 1.33 * spread;
    const split = max(length * .54, length - cut);
    const left = split + .62 * rake, right = split - .62 * rake;
    const wrist = min(.35 * length, max(-.35 * length, bend));
    const sweep = wrist * min(.46, 5.8 / length);
    roll = (1 - flight) * spread * Math.atan2(-sweep, length - split);
    const tangent = 1.04 * cos(roll), normal = 1.04 * sin(roll);
    const quill = 1.13 + .32 * spread;
    const tip = length - min(.29 * length, 2.08 + .77 * spread);
    const edge = 1.06 * wrist + .86 * rake;
    c.beginPath();
    c.moveTo(0, -root);
    c.bezierCurveTo(.35 * length, wrist - width - 1.18, .58 * length, edge - width,
      tip + rake, sweep - width + .66 * rake);
    c.bezierCurveTo(tip + rake + 2.28, sweep - width + .66 * rake, length + rake - .46,
      sweep - quill - .61, left, sweep - quill);
    c.bezierCurveTo(length - .62 + normal, -1.92, length + normal, -tangent, length, 0);
    c.bezierCurveTo(length - normal, tangent, length - .62 - normal, 1.92, right, sweep + quill);
    c.bezierCurveTo(length - rake - .46, sweep + quill + .61, tip - rake + 2.28, sweep + width + .66 * rake,
      tip - rake, sweep + width + .66 * rake);
    c.bezierCurveTo(.58 * length, edge + width, .35 * length, wrist + width + 1.18, 0, root);
    c.bezierCurveTo(-4.46, root, -4.46, -root, 0, -root);
    c.closePath();
    const feathers = c.createLinearGradient(-1, -2, length, 2);
    feathers.addColorStop(0, coat.crown ? coat.wing : down);
    feathers.addColorStop(.64 - .38 * far, coat.wing);
    feathers.addColorStop(1, tips);
    c.fillStyle = feathers;
    c.fill();
    if (far) {
      c.save();
      c.globalAlpha *= .16 * far;
      c.fillStyle = outline;
      c.fill();
      c.restore();
    }
    border(c, .94);
    for (const i of sides) {
      const start = i > 0 ? right : left;
      arc(c, start, sweep + i * quill, start * .86, wrist * .53 + i * 1.98,
        start * .72, wrist * .66 + i * 1.47, outline, .54);
    }
    // Shorter coverts overlap the roots of the long feathers.
    const row = split * (.47 + .12 * flight);
    const ridge = wrist * .64;
    c.beginPath();
    c.moveTo(-1.32, -1.68);
    c.quadraticCurveTo(row * .59, ridge * .56 - 3.74, row, ridge - 1.74);
    c.quadraticCurveTo(row + .51, ridge - 1, row - .78, ridge - .71);
    c.quadraticCurveTo(row + 1.98, ridge, row - .78, ridge + .71);
    c.quadraticCurveTo(row + .51, ridge + 1, row, ridge + 1.74);
    c.quadraticCurveTo(row * .59, ridge * .56 + 3.74, -1.32, 1.68);
    c.quadraticCurveTo(-2.93, 0, -1.32, -1.68);
    fill(c, down, 0);
    if (flight) {
      const light = coat.shine || coat.light || '#ffffff';
      const opacity = c.globalAlpha;
      c.globalAlpha = opacity * flight;
      arc(c, -.47, -.88, .93, -1.43, row * .6, ridge * .52 - 1.18, light, .77);
      c.globalAlpha = opacity;
    }
  }
  if (p.mittens) mitten(c, p, max(0, length - 1.83 * cos(roll)), -1.83 * sin(roll), 3.24, roll - PI / 2);
  if (contact) c.anchor?.('paw', length, 0, 0);
  c.restore();
}

// Puck, Waffle and the two pilots share a pair of webbed feet. The sole
// follows the ground plane during stance. The ankle folds behind the hip
// in the air, then the toes spread just before the next footfall.
export function paddleGait(c, p, pet) {
  const penguin = pet === 'puck', duckling = pet === 'waffle';
  const wings = wingPose(p, pet);
  const { travel, sprint, stride, time, drag } = p;
  const x = cos(p.facing), z = sin(p.facing);
  const rest = max(p.sleep, p.curl);
  const sit = p.sit * (1 - p.stretch) * (1 - rest);
  const jump = p.jump ?? 0;
  const stroke = wingStroke(p, pet, rest, wings.reach);
  const flight = stroke?.flight ?? 0;
  const ground = travel * (1 - max(rest, jump, flight, wings.carry));
  const distance = p.strideDistance ?? (24 + 24 * sprint);
  const stance = (penguin ? .545 : .505) - sprint * .235;
  const phase = stride - PI * stance;
  const sway = ground * cos(phase);
  const bounce = (.5 + .5 * cos(phase * 2)) * ground;
  const bob = bounce * ((penguin ? 1.2 : duckling ? 2.1 : 1.75) + sprint) +
    flight * (4.12 - (stroke?.heave ?? 0)) + (p.action === 'dance' ? 1.75 * p.paw : 0);
  const turn = p.turn ?? 0, push = p.push ?? 0;
  const bank = turn * z * (.08 + .13 * flight);
  const roll = z * sway * (penguin ? .18 : duckling ? .119 : .097);
  const lean = roll + bank + x * (.076 * sprint + .14 * flight + .11 * push);
  const tuck = max(rest, jump, flight, wings.carry);
  const near = x < 0 ? 1 : -1;
  for (const s of [-near, near]) {
    const step = pawStep(stride + (s < 0 ? PI : 0), distance, stance);
    const lift = ground * step.lift;
    const carry = wings.carry * s * sin((penguin ? 10 : duckling ? 15 : 12) * time - .51);
    const reach = step.forward * ground + (penguin ? 2.1 : 1.2) * sit - 7.2 * flight;
    const hip = s * z * (penguin ? 5.1 : 4.33 - 1.35 * flight);
    const ankleX = hip + x * reach + 1.25 * carry + s * z * lift;
    const depth = (.62 * z * reach - .97 * s * x) * (1 - .68 * flight);
    const ankleY = -2.65 + depth - (penguin ? 3.28 : 4.32) * lift - 6.6 * tuck -
      4.4 * flight + flight * (stroke?.heave ?? 0) + 1.68 * carry;
    const [toe, y] = contactPoint(p, 0, s, ankleX + 1.27 * x, ankleY, max(tuck, step.lift));
    const heel = toe - 1.27 * x;
    c.anchor?.('foot', toe, y + 2.52, (1 - tuck) * (1 - lift));
    const knee = hip + .34 * (heel - hip) - x * (1.56 + 1.94 * lift);
    const joint = min(-6.65 - (bob + wings.lift) * .55, y - 2.35);
    const far = s * x > .45;
    c.beginPath();
    c.moveTo(hip - 1.45, -11.95 - bob - wings.lift);
    c.quadraticCurveTo(knee - 1.91, joint, heel - 1.19, y + .2);
    c.lineTo(heel + 1.16, y + .2);
    c.quadraticCurveTo(knee + 1.36, joint, hip + 1.42, -11.95 - bob - wings.lift);
    fill(c, far ? '#d36529' : ember, .8);
    c.save();
    c.translate(heel, y);
    c.rotate(.56 * x * step.roll * ground - .12 * s * z + .41 * carry + .96 * flight * x);
    c.translate(1.27 * x * (1 - flight), 0);
    c.scale((penguin ? 1.18 : 1.06) * (1 - .14 * lift - .24 * flight), .86 + .22 * lift + .2 * drag);
    const base = -1.22 * x * (1 - flight);
    c.beginPath();
    c.moveTo(base - 1.55, -1.1);
    c.quadraticCurveTo(base, -2.1, base + 1.55, -1.1);
    c.bezierCurveTo(4.7, .26, 4.1, 2.85, 1.54, 1.91);
    c.quadraticCurveTo(0, 3.92, -1.6, 1.91);
    c.bezierCurveTo(-4.2, 2.85, -4.75, .1, base - 1.55, -1.1);
    fill(c, far ? '#e87a26' : orange, .82);
    for (const i of sides) arc(c, i * 1.55, 1.9, i * 1.5, 1.6, i * 1.21, 1.1, '#b64b27', .49);
    if (!far) oval(c, -.93, -.13, .74, .37, '#ffe188');
    c.restore();
  }
  return { x, z, near, roll, lean, sway, ground, flight, stroke, bob, sit, rest, jump, turn, push, wings };
}

// The flippers sweep in opposition to the feet. A duck instead unfolds
// its primaries, flexing the wrist on the return stroke.
export function pondWing(c, p, coat, motion, s, gesture, contact) {
  const { x, z, sway, flight, stroke, jump, ground, rest, turn, wings } = motion;
  const penguin = coat.penguin;
  const side = s * z, hand = z < 0 ? -s : s;
  const pulse = ground * sin(2 * p.stride - .89);
  const open = max(jump, p.stretch);
  const sweep = x * abs(x) * (penguin ? .56 : 1.1) - side *
    (.21 + (penguin ? .36 + .49 * p.sprint : .62) * ground + (penguin ? .19 : .38) * pulse);
  const folded = mix(sweep + s * x * .43 * sway, .62 * side + x, rest);
  const counter = penguin ? .33 * s * sway + .19 * turn * ground : 0;
  const angle = mix(folded + counter - side * .22 * wings.music, -hand * 2.34, open);
  let ax = 8.82 * side + .58 * x, ay = -2.15 - 1.75 * s * x;
  let length = (penguin ? 11.18 : 9.72) * (1 - .19 * rest) + 1.95 * open;
  let dx = -sin(angle) * length, dy = cos(angle) * length;
  let bow = side * (.78 * ground + 1.6 * open);
  let fan = max(stroke?.spread ?? 0, open);
  if (wings.display) [dx, dy, bow, fan] = wings.flourish(s, ax, ay, dx, dy, bow);
  if (stroke) {
    [dx, dy, bow] = stroke.project(x, side, s * x, dx, dy, bow);
    ay -= stroke.shoulder;
  }
  if (gesture) {
    const reach = reachWing(p, gesture, ax, ay, dx, dy, penguin ? 17.8 : coat.chick ? 18.3 : 19.6);
    ({ ax, ay, dx, dy } = reach);
    if (claspWing(c, p, coat, gesture, reach)) return [ax + dx, ay + dy];
    fan = gesture.raise;
    bow = mix(bow, reach.bend, gesture.raise);
  } else if (wings.high) {
    dx = mix(dx, hand * (3.8 + 1.3 * wings.flutter), wings.high);
    dy = mix(dy, 6.3, wings.high);
  }
  if (!penguin) {
    featherWing(c, p, coat, ax, ay, dx, dy, bow, fan, flight, s * x, contact && !wings.reach);
    return [ax + dx, ay + dy];
  }
  length = Math.hypot(dx, dy);
  c.save();
  c.translate(ax, ay);
  c.rotate(Math.atan2(-dx, dy));
  c.scale(s, 1);
  const bend = -s * min(.36 * length, max(-.36 * length, bow));
  c.beginPath();
  c.moveTo(-3.12, .9);
  c.bezierCurveTo(-3.54, -4.86, 3.71, -4.01, 3.64, .94);
  if (length < 4.2) {
    c.bezierCurveTo(3.7, 4.84, -3.32, 4.64, -3.12, .9);
  } else {
    c.bezierCurveTo(4.42 + bend, length * .41, 2.51 + .24 * bend, length, 0, length);
    c.bezierCurveTo(-2.33 + .24 * bend, length, -3.51 + bend, length * .42, -3.12, .9);
  }
  const surface = c.createLinearGradient(0, -1, 0, length);
  surface.addColorStop(0, coat.down);
  surface.addColorStop(.55, coat.wing);
  surface.addColorStop(1, coat.shade);
  fill(c, surface);
  arc(c, -2.12, .17 * length, -2.1 + 1.08 * bend, .61 * length,
    -.31 + .62 * bend, .73 * length, '#172740', 1.13);
  arc(c, .05, -.8, 1.58, -.78, 1.91, .74, '#8194bd', .78);
  if (p.mittens) mitten(c, p, 0, max(0, length - 1.9), 2.92);
  if (contact && !wings.reach) c.anchor?.('paw', 0, length, 0);
  c.restore();
  return [ax + dx, ay + dy];
}

export function paddleTail(c, coat, x, z, wag, fan) {
  const penguin = coat.penguin;
  const back = max(0, -z);
  c.save();
  c.translate(-x * (6.5 + 1.42 * fan), 1 - 1.4 * z);
  // On the far heading the tail points down toward the viewer. Project
  // its axis before rotating, so the three tips stay visible across north.
  const direction = penguin ? -1.95 * x : Math.atan2(-x, .42 + .98 * z - .24 * fan);
  c.rotate(direction + .14 * wag);
  c.scale(1 + .56 * fan, penguin ? .66 : 1 + .35 * fan - .36 * back * (1 - fan));
  c.beginPath();
  c.moveTo(-3.75, 0);
  c.quadraticCurveTo(-5, -8.75, -1.92, -6.95);
  c.quadraticCurveTo(.05, -11.15, 1.99, -6.88);
  c.bezierCurveTo(5.45, -8.9, 4.74, -.64, 2.4, 1.68);
  c.quadraticCurveTo(-1.74, 4.35, -3.75, 0);
  fill(c, coat.wing, .9);
  arc(c, -.96, -5.71, -.1, -2.4, 2.36, -3.6, coat.shade, .94);
  c.restore();
}

// The scarf ends trail the neck on turns, then settle on the back.
function scarf(c, p, x, color) {
  const flutter = .4 * sin(3.1 * p.time) + p.travel * sin(2 * p.stride - .66);
  c.save();
  c.translate(-6.74 * x, -4.4);
  c.rotate(1.12 * x + .14 * flutter + p.tilt * .6);
  c.beginPath();
  c.moveTo(-2.23, 0);
  c.quadraticCurveTo(-3.68, 5, -1.7 + flutter, 10);
  c.lineTo(.19 + flutter, 8.48);
  c.lineTo(2.28 + flutter, 10);
  c.quadraticCurveTo(1.52, 6, 2.11, 0);
  fill(c, color, .86);
  arc(c, -1.61 + flutter, 6.2, .33 + flutter, 5.98, 1.34 + flutter, 5.69, '#fff0a4', .92);
  c.restore();
}

function torso(c, p, coat, x, z, wag, ribbon, fan) {
  const penguin = coat.penguin, chick = coat.chick;
  const width = (penguin ? 10.05 : 9.55) + (penguin ? .88 : chick ? 2.02 : 2.7) * abs(x);
  const back = max(0, min(1, -z * 3));
  if (ribbon && back < 1) scarf(c, p, x, ribbon);
  if (back < 1) paddleTail(c, coat, x, z, wag, fan);
  const h = penguin ? 9.91 : chick ? 9.27 : 8.92;
  const w = width, rear = -2.52 * x;
  const down = c.createLinearGradient(0, -8, 0, h);
  down.addColorStop(0, coat.shade);
  down.addColorStop(.46, coat.down);
  down.addColorStop(1, coat.shade);
  c.save();
  c.beginPath();
  c.moveTo(0, -10.25);
  c.bezierCurveTo(w * .68, -10.25, w - rear * .25, -3, w, 2.2);
  c.bezierCurveTo(w, h - 2.18, .59 * w, h, 0, h);
  c.bezierCurveTo(-.59 * w, h, -w, h - 2.18, -w, 2.2);
  c.bezierCurveTo(-w - rear * .25, -3, -.68 * w, -10.25, 0, -10.25);
  fill(c, down, .98);
  c.clip();
  const chest = max(0, min(1, .48 + z * .67));
  if (chest > .01) oval(c, x * (width - 1.6 - 6.7 * chest), 1.1,
    chest * 7.68, (h - 1.75) * sqrt(chest), coat.belly);
  c.restore();
  if (p.outfit) garment(c, p, 0, .21, w, h, 0, z);
  if (back > 0) {
    c.save();
    c.globalAlpha = back;
    paddleTail(c, coat, x, z, wag, fan);
    if (ribbon) scarf(c, p, x, ribbon);
    c.restore();
  }
  if (ribbon) {
    oval(c, x * 1.15, -2.02, 8.79, 4.11, ribbon, .88);
    arc(c, -4.85, .22, -.2, 1.98, 4.86, .22, '#fff1b5', .52);
    if (z > 0) {
      c.save();
      c.translate(6.84 * x, .44);
      c.scale(sqrt(z), 1);
      oval(c, 0, 0, 1.76, 1.76, '#ffbb4f', .59);
      oval(c, -.32, -.33, .76, .78, '#fff5b6');
      c.restore();
    }
  }
}

function bill(c, p, x, z, penguin) {
  // At the horizon, slide the bill around the cheek until just the tip shows.
  const visible = min(1, 1 + z * 1.77);
  if (visible < .01) return;
  const call = p.action === 'speak' ? .63 + .32 * sin(23 * p.time) : p.yawn || p.speech || 0;
  const quack = max(.87 * p.paw, p.purr, p.stretch, .64 * p.drag, call) *
    (1 - rise(p) * (.34 + .26 * cos((penguin ? 9 : 17) * p.time)));
  c.save();
  c.translate(x * (11.64 - (1 - visible) * .6), 4.36 + z * .07 + p.gazeY);
  c.scale(visible * (1 - .08 * abs(x)), .88 * sqrt(visible));
  const span = penguin ? 2.12 : 4.22;
  oval(c, 0, .89 + quack * .57, span * .87, 1.32 + .89 * quack, quack > .2 ? '#682538' : ember, .73);
  if (quack > .2) oval(c, 0, 1.57 + quack, span * .49, .66 * quack, '#ff868a');
  c.beginPath();
  c.moveTo(-span, .17);
  c.bezierCurveTo(-span * .98, -1.29, -span * .56, -2.03, 0, -2.03);
  c.bezierCurveTo(span * .56, -2.03, span * .98, -1.29, span, .17);
  if (penguin) {
    c.quadraticCurveTo(x * 1.6, 3.41, -span, .17);
  } else {
    c.bezierCurveTo(.6 * span, 1.73, -.6 * span, 1.73, -span, .17);
  }
  fill(c, orange, .76);
  if (penguin) oval(c, -.45, -.88, .65, .28, '#ffdf7b');
  else for (const s of sides) oval(c, s * 1.23 + x * .76, -.67, .37, .29, '#a04a23');
  c.restore();
}

function eyespot(c, p, coat, iris, yaw, s) {
  const angle = yaw - s * .565;
  const light = sin(angle);
  if (light <= .01) return;
  const joy = max(p.purr, p.stretch);
  const blink = max(p.blink, p.sleep, joy * 1.65, p.curl);
  const penguin = coat.penguin;
  const glint = iris ? '#fa859c' : '#fca188';
  c.save();
  c.translate((iris ? 10 : 10.34) * cos(angle) + .48 * p.gazeX * light,
    .28 + p.gazeY * .91 - .4 * light + (coat.pilot ? .66 : 0));
  c.scale(sqrt(light), 1);
  oval(c, 1.16 * s, 3.39, iris ? 1.92 : 1.24, iris ? .8 : .53, glint);
  if (iris) {
    for (const i of sides) arc(c, 1.09 * s + .48 * i, 3.28, 1.01 * s + .48 * i, 3.42,
      .89 * s + .48 * i, 3.62, '#ffc8bd', .31);
  }
  const eyeSize = p.look?.eyeSize ?? 1;
  c.scale(eyeSize, eyeSize);
  if (blink > .8) {
    arc(c, -1.96, .39, 0, joy > .45 ? -2.58 : 2.12, 1.96, .39, ink, .94);
  } else if (p.dizzy > .35 && p.dizzy < 1.85) {
    arc(c, -1.37, -1.14, 0, 0, 1.37, 1.14, ink, .9);
    arc(c, -1.37, 1.14, 0, 0, 1.37, -1.14, ink, .9);
  } else {
    const surprise = 1 + .11 * max(0, p.paw - (p.attack ?? 0), rise(p));
    c.scale(surprise, (1 - blink) * surprise);
    if (iris) {
      if (!penguin) {
        c.beginPath();
        c.moveTo(s * 1.62, -2.09);
        c.quadraticCurveTo(s * 3.09, -1.55, s * 3.91, -2.43);
        c.quadraticCurveTo(s * 3.69, -.7, s * 1.84, -.17);
        fill(c, ink, 0);
      }
      c.scale(2.65, 3.04);
      iris(c, p, coat.eye);
    } else {
      oval(c, 0, 0, 2.11, 2.52, ink);
      if (p.look?.eyeColor) {
        oval(c, 0, .06, 1.77, 2.16, p.look.eyeColor);
        oval(c, .12 * p.gazeX, -.16, .95, 1.34, ink);
      } else {
        oval(c, .16, 1.13, 1.29, .82, penguin ? '#516999' : '#945049');
      }
      oval(c, -.6, -.93, .74, .79, '#ffffff');
      oval(c, .79, .63, .36, .35, '#fff9ed');
    }
  }
  c.restore();
}

function goggles(c, p, yaw) {
  const z = sin(yaw);
  const lift = .27 * sin(2 * p.stride - .5) * p.travel + p.purr * .78 +
    .39 * rise(p) * sin(16 * p.time - .81) + .55 * (p.beat || 0);
  const size = p.look?.earSize ?? 1;
  const rim = p.look?.earColor;
  const belt = -4.58 - lift - (size - 1) * 2.79;
  arc(c, -10.1, belt, 0, belt - 4 * z, 10.1, belt, ink, 2.64);
  arc(c, -10.1, belt, 0, belt - 4 * z, 10.1, belt, tint('#994d30', rim, '#f9b744'), 1.37);
  for (const s of sides) {
    const position = yaw - .58 * s;
    const visible = sin(position);
    if (visible <= -.25) continue;
    c.save();
    c.translate(9.29 * cos(position), belt - .98 - 1.09 * visible);
    c.scale(sqrt(min(1, .25 + visible)) * size, .92 * size);
    oval(c, 0, 0, 3.99, 3.94, rim || '#f9b744', .84);
    oval(c, 0, .1, 3.05, 3.08, '#146070', .57);
    oval(c, -.2, -.46, 2.58, 2.35, '#2dc6bb');
    oval(c, .38, 1.83, 1.34, .54, '#5bedda');
    arc(c, -1.93, -.11, -1.96, -1.59, -.61, -2.06, '#e9ffed', .81);
    oval(c, 1.54, -.76, .38, .44, '#e9ffed');
    arc(c, .72, 1.29, 1.36, 1.04, 1.64, .42, '#89ffeb', .32);
    c.restore();
  }
}

function crest(c, p, x, sway, coat) {
  const size = p.look?.earSize ?? 1;
  const color = p.look?.earColor || coat.down;
  const base = -1.6 * x;
  const tip = base - 2.22 * x - 1.45 * p.sprint * x + .8 * sway + .43 * sin(4 * p.time);
  const a = base - 3.26, b = base + 3.56;
  const top = u => -10.41 + .061 * u * u;
  c.beginPath();
  c.save();
  c.translate(base, -10.41);
  c.scale(sqrt(size), size);
  c.translate(-base, 10.41);
  c.moveTo(a, top(a));
  c.bezierCurveTo(base - 3.69, -11.41, tip - 5.95, -15.76, tip - .53, -12.77);
  c.bezierCurveTo(tip - 1.61, -15.27, tip + .03, -14.68, tip + 1.82, -12.78);
  c.quadraticCurveTo(tip + 4.04, -13.69, b, top(b));
  if (!c.singleOutline) {
    c.lineWidth = 1.58;
    c.strokeStyle = ink;
    c.stroke();
  }
  c.lineTo(base, -7.75);
  c.fillStyle = color;
  c.fill();
  arc(c, tip - 1.79, -12.5, tip - .21, -11.65, base - .3, -10.14, tint('#ffba3e', p.look?.earColor || p.look?.coatColor, coats.waffle.down), .72);
  c.restore();
}

function blossom(c, p, yaw) {
  const show = sin(yaw + .86);
  if (show < .01) return;
  c.save();
  c.translate(9.3 * cos(yaw + .86), -7.09);
  c.scale(sqrt(show), 1);
  c.rotate(.17 * sin(3 * p.time) - .6 * p.tilt);
  for (let i = 0; i < 5; ++i) {
    c.rotate(2 * PI / 5);
    oval(c, 0, -1.91, 1.44, 1.57, '#ff8996', .55);
  }
  oval(c, 0, 0, 1.51, 1.51, '#ffdf63', .62);
  oval(c, -.45, -.45, .39, .39, '#fff7dc');
  c.restore();
}

// Clamp the two cheeks to the head's horizon independently. The heart
// above the bill becomes a single white crescent in profile.
function mask(c, yaw, look) {
  // The auricular patches form the two upper lobes of Puck's heart mask.
  const size = look?.earSize ?? 1;
  const view = Math.atan2(cos(yaw), sin(yaw));
  const edge = a => sin(min(PI / 2, max(-PI / 2, a)));
  const left = 11.35 * edge(view - 1.31), right = 11.35 * edge(view + 1.31);
  const width = right - left;
  if (width < .08) return;
  const middle = 11.35 * edge(view);
  const h = min(1, width * .34);
  const low = 1.45 + 10.16 * sqrt(width / 22);
  const crown = 1.45 - (5.13 + (size - 1) * 2.35) * h;
  c.save();
  c.globalAlpha = h;
  c.beginPath();
  c.moveTo(.87 * middle, crown);
  c.bezierCurveTo(.45 * middle + .34 * right, crown - 4.77 * h * size,
    .98 * right, crown - 1.34 * h, right, 1.45);
  c.bezierCurveTo(right, low, left, low, left, 1.45);
  c.bezierCurveTo(.98 * left, crown - 1.34 * h,
    .45 * middle + .34 * left, crown - 4.77 * h * size, .87 * middle, crown);
  let patches = '#fff8ec';
  if (look?.earColor) {
    patches = c.createLinearGradient(0, crown - 2.4, 0, 1.45);
    patches.addColorStop(0, look.earColor);
    patches.addColorStop(.48, look.earColor);
    patches.addColorStop(1, '#fff8ec');
  }
  fill(c, patches, 0);
  c.restore();
}

function head(c, p, coat, iris, yaw, sway) {
  const x = cos(yaw), z = sin(yaw);
  const penguin = coat.penguin;
  c.anchor?.('head', 0, 0, 11.6);
  c.beginPath();
  c.moveTo(0, -10.41);
  c.bezierCurveTo(7.58, -10.41, 12.08, -5.42, 12.08, 1.18);
  c.bezierCurveTo(12.08, 6.89, 7.68, 10.37, 0, 10.37);
  c.bezierCurveTo(-7.68, 10.37, -12.08, 6.89, -12.08, 1.18);
  c.bezierCurveTo(-12.08, -5.42, -7.58, -10.41, 0, -10.41);
  const plumage = c.createLinearGradient(-3, -10.4, 2, 9.61);
  plumage.addColorStop(0, coat.light);
  plumage.addColorStop(.57, coat.down);
  plumage.addColorStop(1, coat.shade);
  fill(c, plumage, .99);
  if (coat.chick) crest(c, p, x, sway, coat);
  c.beginPath();
  c.moveTo(-11.41, 2.45);
  c.bezierCurveTo(-9, 9.87, 9, 9.87, 11.41, 2.45);
  c.bezierCurveTo(9.96, 12.17, -9.96, 12.17, -11.41, 2.45);
  fill(c, coat.shade, 0);
  if (penguin) {
    mask(c, yaw, p.look);
    oval(c, -2.38, -8.65, .65, .43, '#768fbd');
  }
  arc(c, -7.94, -6.24, -6.46, -7.83, -4.44, -8.15, penguin ? '#667caa' : '#fff6ca', .82);
  if (coat.pilot) goggles(c, p, yaw);
  if (coat.chick && iris) blossom(c, p, yaw);
  for (const s of sides) eyespot(c, p, coat, iris, yaw, s);
  bill(c, p, x, z, penguin);
}

export function drawPond(c, p, eyes, pet) {
  const coat = plumage(coats[pet], p.look?.coatColor);
  const penguin = pet === 'puck', chick = pet === 'waffle';
  const { time, travel, sprint, sleep, stretch, gazeX, gazeY } = p;
  const drag = p.drag > .01 ? p.drag : 0;
  const aimX = p.aimX ?? 0, aimY = p.aimY ?? 0;
  c.save();
  c.lineCap = c.lineJoin = 'round';
  const motion = paddleGait(c, p, pet);
  const { x, z, near, sway, sit, rest, flight, turn, push } = motion;
  const { reach, hit, high, lift, music, right, left, carry, flutter } = motion.wings;
  const wind = reach - hit;
  const lean = hit * aimX / 23 - .54 * wind * p.side * z;
  const idle = (1 - max(rest, stretch, travel, p.paw, drag, p.purr, p.doze || 0)) *
    max(0, sin((chick ? 1.7 : 1.28) * time - .94)) ** 10;
  const peek = idle * sin((chick ? 11 : 6) * time);
  const breath = (.31 + .17 * sleep) * sin((chick ? 3.5 : 2.71) * time);
  const press = p.purr * (1.1 - .64 * sin(time * 10));
  const bodyX = motion.roll * 8.55 + lean * 3.41;
  const bodyY = -14.48 - motion.bob + breath + 1.88 * sit + 5.18 * rest +
    .42 * press + hit * (1 - high) - wind * (1 - travel) - lift;
  const twist = motion.lean + lean * .16 + idle * (chick ? .13 * x : -.06) +
    carry * flutter * (penguin ? .084 : chick ? .056 : .031);
  const squash = .08 * rest + .039 * press + .032 * (motion.ground - motion.bob * (1 - flight));
  const width = 1 + .7 * squash, height = 1 - squash;
  const ribbon = eyes && !chick && !p.outfit ? (penguin ? '#3dbadb' : '#fe5e53') : null;
  c.translate(bodyX, bodyY);
  c.rotate(twist);
  c.scale(width, height);

  // Keep the same shoulder through a turn. Free wings stay behind the
  // face while the feathers slide around the cheek.
  const arm = flight && !reach && z < 0 ? -motion.wings.lead : motion.wings.lead;
  const active = s => reach * (s > 0 ? right : left);
  const front = unit((.64 - abs(x)) / .23);
  if (front < 1 && !active(-near)) pondWing(c, p, coat, motion, -near, null, arm === -near && front === 0);
  const wake = flight * (motion.stroke?.heave ?? 0);
  torso(c, p, coat, x, z, sway - 1.33 * turn + .8 * music - .63 * carry * flutter + .56 * wake,
    ribbon, motion.stroke?.fan ?? 0);
  if (front && !active(-near)) {
    c.save();
    c.globalAlpha = front;
    pondWing(c, p, coat, motion, -near, null, arm === -near);
    c.restore();
  }
  const out = max(stretch, motion.jump);
  if (out < .24 && !active(near)) pondWing(c, p, coat, motion, near, null, arm === near);

  c.save();
  const neck = (penguin ? 1.57 : chick ? 3.52 : 4.42) + 1.2 * sprint + 1.76 * sleep + 2.14 * flight;
  const yaw = p.facing + .26 * (gazeY * x - gazeX * z) + .11 * x * sit - .22 * lean * z +
    .17 * turn + (chick ? .1 : .37) * peek + .68 * high * x;
  const dodge = hit * unit(-aimY / 17);
  const nod = (chick ? 2.3 : -.72) * idle + (chick ? .95 : .26) * peek + (p.nod || 0);
  c.translate(neck * x * (1 - .63 * dodge) + .71 * gazeX - 1.15 * lean - 5.21 * (right - left) * dodge * z,
    -12.26 + breath + 5.47 * rest - 1.45 * stretch * (1 - travel) + press + nod + .91 * flight - .51 * wake +
    .42 * gazeY + .44 * motion.ground * sin(2 * p.stride - 1) - 1.24 * hit + 1.89 * high + .6 * music);
  c.rotate(p.tilt - .48 * motion.roll + sleep * .38 + .15 * p.purr * sin(7 * time) +
    .069 * x * sprint + .12 * push * x + (chick ? .17 * idle : -.2 * peek) -
    high * (.17 * (right - left) + .09 * x) - .068 * music - .16 * flight * x - .14 * turn * z * flight);
  if (eyes) c.scale(1.048, 1.048);
  if (penguin) c.scale(.965, 1.031);
  if (chick) c.scale(1.025, .99);
  head(c, p, coat, eyes, yaw, sway + 1.5 * turn + music + .91 * carry * flutter);
  c.restore();

  if (out >= .24 && !active(near)) pondWing(c, p, coat, motion, near, null, arm === near);
  if (reach) {
    const touch = dir => {
      const target = motion.wings.target(dir, bodyX, bodyY, twist, width, height);
      if (target.raise) return pondWing(c, p, coat, motion, dir, target);
    };
    wingContact(c, motion.wings, touch(-1), touch(1));
  }
  c.restore();
}
