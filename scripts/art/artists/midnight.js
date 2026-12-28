import { luma, tint } from './look.js';
import { pawStep } from './gait.js';
import {
  catContact, dressCat, foldPaw, forearm, forepaw, leanForReach, liftArm, protectFace, raisedLeg,
  reachPose, shoulder, standForReach, wallStep, wristRoll,
} from './felines.js';
import { rise, supportWeight } from './reach.js';
import { mitten, sleeve } from './wardrobe.js';

const { PI, abs, cos, hypot, max, min, sin, sqrt } = Math;
const tau = 2 * PI;
const gold = '#ffca58';
const sides = [-1, 1];
const clamp = x => max(0, min(1, x));
const mix = (a, b, u) => a + u * (b - a);

function oval(c, [x, y], w, h = w, angle = 0) {
  c.beginPath();
  c.ellipse(x, y, w, h, angle, 0, tau);
  c.fill();
}

// Wrap a smooth, variable-width outline around a chain of joints. Both
// edges share a tangent at each join, including the very tip of the tail.
function contour(c, points, radii) {
  const top = [], bottom = [];
  const last = points.length - 1;
  for (let i = 0; i <= last; i++) {
    const [x, y] = points[i];
    const a = points[max(0, i - 1)], b = points[min(last, i + 1)];
    const dx = b[0] - a[0], dy = b[1] - a[1];
    const s = radii[i] / max(.001, hypot(dx, dy));
    top.push([x + dy * s, y - dx * s]);
    bottom.push([x - dy * s, y + dx * s]);
  }
  function edge(side) {
    for (let i = 1; i < last; i++) {
      const [x, y] = side[i], next = side[i + 1];
      c.quadraticCurveTo(x, y, (x + next[0]) / 2, (y + next[1]) / 2);
    }
    c.lineTo(...side[last]);
  }
  c.beginPath();
  c.moveTo(...top[0]);
  edge(top);
  c.lineTo(...bottom[last]);
  edge(bottom.reverse());
  c.closePath();
  c.fill();
}

// Positive depth faces the viewer. Anatomical left and right keep their
// timing when they trade places in the painter's order on a turn.
export function drawCat(c, p, iris) {
  p = reachPose(p);
  const { coatColor, earColor, eyeColor, eyeSize = 1, earSize = 1 } = p.look || {};
  const fur = coatColor || (iris ? '#17152e' : '#050508');
  const dark = luma(fur) < 106;
  const far = coatColor ? tint(dark ? '#999' : '#666', fur, '#888') : iris ? '#302b4a' : '#22202c';
  const { time, stride, travel, sprint, paw, side, sleep, drag, stretch, curl } = p;
  const { turn = 0, push = 0, jump = 0, aimX = 0, aimY = 0, climb = 0, beat = 0 } = p;
  const attack = max(p.attack || 0, drag);
  const forward = cos(p.facing), depth = sin(p.facing);
  const gather = max(curl, sleep);
  const bow = stretch * (1 - gather);
  const sit = p.sit * (1 - gather) * (1 - bow) * (1 - .72 * attack);
  const move = travel * (1 - gather) * (1 - climb);
  const run = move * sprint;
  const walk = move - run;
  const bound = sin(stride - .8) * run;
  const breathe = (.38 + .17 * sleep) * sin(time * 2.35);
  // The chest follows the wrist, while the haunches stay above the
  // supporting toes. Dragging uses the same grip as a two-paw catch.
  const rear = rise(p);
  const stand = standForReach(p, rear);
  const low = attack * clamp((aimY - 2) / 14);
  const lean = attack * aimX / max(9, hypot(aimX, aimY));
  const guard = attack * clamp((7 - aimY) / 9);
  const spring = 2.27 * max(0, bound) - .88 * (paw - attack) * (1 - climb);
  const tuck = 3.8 * curl + 4.4 * jump;
  const length = (1 - .51 * sit - .26 * sleep - .65 * curl + .22 * bound)
    * (1 - .73 * stand - .58 * climb);
  const sway = .72 * walk * sin(stride) + 1.92 * turn * move;
  const hipX = -7.7 * length, chestX = 6.1 * length + .9 * push + 1.43 * climb;
  const hipZ = 12.97 - 5.42 * sit - 5.57 * gather + 2.63 * bow + .72 * push
    - .56 * walk * cos(2 * stride) + 1.27 * run * cos(stride) + spring + 1.01 * stand - 1.42 * climb;
  const chestZ = 13.4 + 1.25 * sit + 10.93 * stand + 5.15 * climb - 5.65 * gather - 4.95 * bow
    - 1.83 * low - 1.1 * push + .6 * breathe + .64 * walk * cos(2 * stride) - 1.41 * run * cos(stride) + spring;
  const headZ = 21.45 + 3.1 * sit + 2.84 * guard + 5.55 * stand - 1.35 * rear + 5.32 * climb - 1.64 * low
    - 13.15 * gather - 8.55 * bow - 3.3 * run + .5 * walk * cos(2 * stride - .6) + breathe + .74 * spring;
  // Compress the standing footprint in end-on views. Only the moving
  // stride uses the follower's full .62 floor projection.
  const project = (x, y, z, step = 0) => [
    x * forward - y * depth,
    (.34 * x + .28 * step) * depth + .46 * y * forward - z - 8 * curl,
  ];
  const hip = project(hipX, -sway, hipZ);
  hip[0] -= 4.5 * curl + 3.5 * sleep;
  const chest = project(chestX, sway, chestZ);
  const head = project(10.62 * length - 3.24 * guard + 3 * bow + 1.5 * push + 1.7 * run,
    1.2 * sway + .6 * p.gazeX, headZ);
  head[0] += 3.1 * curl + 1.1 * sleep - 1.83 * forward * climb;
  leanForReach(p, chest, head, lean, rear);
  head[1] -= 3.6 * curl + .61 * paw + 1.84 * run * depth - 1.28 * rear * depth * depth;

  c.save();
  c.lineCap = c.lineJoin = 'round';
  c.fillStyle = fur;

  function tail() {
    const rest = max(sit, gather);
    const drape = Math.tanh(3.4 * forward + 2.4 * depth);
    const swish = sin(2.35 * time - .4) + .72 * move * sin(stride - .8);
    const drift = sin(2.35 * time - 1.2) + .72 * move * sin(stride - 1.6);
    const diagonal = clamp(-2 * forward * depth);
    const lift = (1 - stand) * (1 - .37 * diagonal) * (1 - 1.7 * climb);
    // Slow beats travel from the root to the tuft. A sprint unfurls the
    // hook into a low wave, while sitting lays it along the ground.
    function knot(reach, height, across, floorX, floorY) {
      // Open the curve sideways in an end-on view, where the animal's
      // spine foreshortens to a point. Keep a little space above the ears.
      const side = depth * abs(depth);
      const tx = hip[0] - reach * forward - across * side * (1.02 - .46 * diagonal)
        + (height * .24 + reach * .12) * (turn + .23 * drift);
      const ty = hip[1] - height * lift - .24 * reach * depth + 1.6 * side + 2 * clamp(p.dizzy);
      return [mix(tx, hip[0] + floorX * (1 - .72 * curl - .24 * sleep) * drape, rest),
        mix(ty, floorY - 10 * curl, rest)];
    }
    const trail = 1.4 * turn + .55 * p.tilt;
    const wave = sin(stride - 1.8) * run;
    const flick = 2 * drift + 2.6 * trail + 1.6 * beat;
    const points = [
      hip,
      knot(5, 1.8, 3, -5.6, -2.2),
      knot(9, 5.3 - 3.8 * run, 9 + trail * 2, -10, -1.1),
      knot(11 + 3 * run + swish, 11.5 - 10.5 * run + 1.8 * wave,
        15 + 3 * trail + swish, -16.4, -.6),
      knot(10 + 7 * run + swish, 16.6 - 14 * run + 2.8 * wave,
        16 + 3.2 * trail + 2.6 * swish, -20.2 + .9 * drift, -2.7 + swish),
      knot(8 + 10.6 * run + drift, 19 - 14 * run + 2.1 * wave + .8 * drift,
        14.4 + flick, -20.5 + drift, -5.8 + 1.6 * drift),
      knot(5.5 + 13 * run + drift, 18.5 - 10 * run + 1.5 * wave + 1.2 * drift,
        11.8 + flick, -18.2 + 1.6 * drift, -6.9 + 2 * drift),
    ];
    if (stand) {
      // The tail drops as the body rises, with the tip curling back up.
      for (let i = 1; i < points.length; i++) {
        const u = i / (points.length - 1);
        points[i][0] = mix(points[i][0], hip[0] - (20.5 * u + u * flick) * drape, stand);
        points[i][1] += stand * (8.5 * sin(2.26 * u) + u * swish);
      }
    }
    contour(c, points, [2.55, 2.34, 2.06, 1.75, 1.45, 1.14, .91]);
    oval(c, points[6], .91);
  }

  const hub = [chest[0] + 1.28 * forward * stand, chest[1] + 1.42 - 2.61 * rear];
  function leg(front, flank) {
    const hand = -flank;
    const wave = front ? max(drag, !side || hand === side ? paw : 0) * (1 - climb) * supportWeight(p, hand) : 0;
    const folded = front ? clamp(stand * 1.72) : 0;
    const root = front ? shoulder(hub, p.facing, hand, 2.98 + 1.1 * stand + 1.33 * rear)
      : [hip[0] + hand * depth * 3.22, hip[1] + .83 - hand * forward * 1.14];

    // The hind paw leads the forepaw on its side. As the stride lengthens,
    // the left/right pairs converge and the back flexes into a gallop.
    const offset = (front ? .21 + .26 * sprint : 0) + (flank > 0 ? .5 - .41 * sprint : 0);
    const step = pawStep(stride - tau * offset, p.strideDistance || 24 + 24 * sprint, .57 - .31 * sprint);
    const lift = step.lift * move;
    const reach = step.forward * move;
    const stance = front ? 7.54 - 4.54 * sit + 7.7 * bow - 4 * gather
      : -7.32 + 5.72 * sit + 5.32 * gather + 4.82 * stand;
    const x = stance + reach + (front ? -1.51 * push - 2.6 * jump : .7 * push + 3.5 * jump);
    const z = 2.21 + lift * (3.62 + 1.88 * sprint) + tuck + 2.55 * sleep;
    const across = flank * ((front ? 3.77 : 5.14 + .71 * sit) + .55 * lift);
    const toe = project(x, across, z, reach);
    p.plant?.(front, hand, toe, step.lift);
    if (folded) foldPaw(root, toe, hand * depth, folded);
    if (wave) forepaw(p, root, head, toe, hand, wave, rear, hub);
    const wall = climb ? wallStep(p, root, toe, hand, front) : 0;
    const { around, edge } = liftArm(root, toe, head, hip, chest, p.facing, hand, wave, rear, 12.57);

    // The foreleg hinges back and the haunch rolls forward over a second
    // bend at the hock. Keep the joint on the same side through a reversal.
    const dx = toe[0] - root[0], dy = toe[1] - root[1];
    const span = hypot(dx, dy);
    const stop = clamp((16.8 - span) / 7);
    const flex = (.29 + .71 * stop) * (1 + .42 * lift + .28 * wall) * (front ? 1 : 1 - .4 * stand);
    const raised = max(wave, folded, climb);
    const joint = (t, distance) => [root[0] + dx * t + dy * distance / max(.01, span),
      root[1] + dy * t - dx * distance / max(.01, span)];
    const [knee, wrist] = front ? forearm(root, toe, p.facing, hand, raised, flex, around, edge)
      : [(3.16 * forward + hand * .79 * depth) * flex,
        -2.54 * forward * flex - 1.04 * step.roll * move * forward];
    const thigh = front ? .5 : .39;
    const elbow = joint(thigh, knee);
    const ankle = joint(.78, wrist);
    let roll = front && p.mittens ? Math.atan2(-dx, dy) :
      mix(.48 * step.roll * move * forward, .46 * Math.tanh(dx / 6) + hand * depth * .19, wave) - 1.12 * forward * climb;
    if (wave > .1 || folded > .1) roll = wristRoll(dx, dy, wrist, roll, wave, p.mittens);
    const behind = (front ? depth : -depth) + 1.36 * flank * forward < 0 || (front && depth < -.44);
    const clear = hypot((toe[0] - head[0]) / 9.41, (toe[1] - head[1]) / 6.58);
    const present = wave >= .01 && clear >= 1;
    return { front, hand, wave, root, elbow, ankle, toe, lift, roll, folded, behind,
      knee, wrist, thigh: thigh * span, present, foreground: present && !behind && wave > .15 };
  }

  function limb({ front, hand, wave, root, elbow, ankle, toe, lift, roll, folded, behind, knee, wrist, thigh }) {
    c.fillStyle = behind ? far : fur;
    const raised = max(wave, folded);
    const dx = toe[0] - root[0], dy = toe[1] - root[1], span = hypot(dx, dy);
    if (raised > .1) {
      c.save();
      c.translate(...root);
      c.rotate(Math.atan2(-dx, dy));
      const scale = behind ? .88 : 1;
      raisedLeg(c, span, knee, wrist, thigh, 3.18 * scale, 1.96 * scale,
        dark ? '#9183a9' : '#302b4a', .62 * raised);
      c.restore();
    } else {
      const radii = front ? [4.05, 3.41, 2.44, 2.25] : [5.02, 4.01, 2.56, 2.22];
      contour(c, [root, elbow, ankle, toe], radii);
      oval(c, root, radii[0]);
    }
    const pad = 2.21 + .44 * wave;
    oval(c, toe, 2.82 + .14 * wave, pad, roll);
    // A tapered crease keeps an arm legible against the matching chest.
    const contrast = max(wave, folded, sit * max(0, depth), move * max(0, depth) * .44);
    if (!c.singleOutline && front && !behind && raised <= .1 && contrast > .02) {
      c.save();
      c.globalAlpha = (coatColor ? .54 : .28) * contrast;
      c.fillStyle = dark ? '#d9d4f2' : '#302b4a';
      const dx = -hand * 2.4;
      contour(c, [[root[0] + dx, root[1] + 1.2], [elbow[0] + dx, elbow[1]],
        [ankle[0] + dx, ankle[1]]], [0, .35, 0]);
      c.restore();
    }
    const weight = clamp(1 - 1.6 * lift - wave - jump - gather - folded - climb);
    c.anchor?.('foot', toe[0], toe[1] + pad, weight);
    if (front && p.outfit) {
      c.save();
      c.translate(...root);
      c.rotate(Math.atan2(-dx, dy));
      sleeve(c, p, 0, 0, 3.78, span, knee, behind);
      c.restore();
    }
    if (front && p.mittens && wave < .01) mitten(c, p, ...toe, 2.74, roll);
    c.fillStyle = fur;
  }

  // The pad turns toward the viewer during a wave or catch.
  function palm({ root, toe, wave, roll }) {
    if (p.mittens) {
      mitten(c, p, ...toe, 2.74 + .22 * wave, roll);
      return;
    }
    c.save();
    c.translate(...toe);
    c.rotate(roll);
    c.globalAlpha = wave;
    oval(c, [0, 0], 2.87, 2.65);
    c.lineWidth = .5;
    c.strokeStyle = dark ? '#9183a9' : '#665c70';
    c.stroke();
    if (depth > .01) {
      c.globalAlpha = wave * clamp(depth * 1.56) * (1 - clamp((toe[1] - root[1] - 5) / 7));
      c.fillStyle = iris ? '#f78bab' : gold;
      oval(c, [0, .62], 1.23, .9);
      for (const i of [-1, 0, 1])
        oval(c, [i * 1.22, -1.33 + abs(i) * .45], .48);
    }
    c.restore();
  }

  function body() {
    const haunch = 7.52 + 2.02 * sit + .91 * gather;
    const rib = 7.12 + .38 * sit + .55 * gather;
    const waist = [mix(hip[0], chest[0], .52), mix(hip[1], chest[1], .52) - 1.14 + 1.15 * bound];
    const neck = [mix(chest[0], head[0], .48), mix(chest[1], head[1], .48)];
    contour(c, [hip, waist, chest], [haunch, 6.09 + gather, rib]);
    oval(c, hip, haunch, haunch - .52 * sit);
    oval(c, chest, rib);
    // A seated cat's shoulders disappear into the ruff. Carry the back
    // up to the nape in one long curve while its chest rounds forward.
    const spine = [mix(waist[0], neck[0], .56), mix(waist[1], neck[1], .56)];
    contour(c, [hip, spine, head], [haunch, 3.2 + 4.38 * sit, 7.15 + .48 * sit]);
    contour(c, [chest, neck, head], [rib, 6.35 + .94 * sit, 7.31 + .58 * sit]);
  }

  function face() {
    const yaw = p.facing + .13 * turn + forward * (.21 * sit + .3 * sleep + .09 * (1 - move) + .26 * stand);
    const look = cos(yaw), view = sin(yaw);
    c.save();
    c.translate(...head);
    c.anchor?.('head', 0, 0, 8.3);
    c.rotate(p.tilt + .044 * walk * sin(stride) + .25 * sleep + .07 * bound + .058 * lean);
    c.scale(1 - .11 * look * look, 1);
    if (iris) c.scale(1.07, 1.07);

    for (const sign of sides) {
      c.save();
      const flick = max(0, sin(time * 1.91 + sign)) ** 24;
      const back = (.36 * run + .2 * push) * sign * look;
      c.translate(sign * (1.3 + 4.05 * abs(view)) - look * 1.7, -3.7);
      const farEar = clamp(sign * look);
      c.scale(sign * (1 - .37 * farEar), 1 - .17 * farEar - .14 * rear);
      c.rotate(.12 + .22 * flick + .42 * gather - back + (.12 + .04 * sign) * beat + .31 * rear);
      if (earSize !== 1) {
        const fold = max(rear, climb, clamp(4 * (p.dizzy || 0))) * max(0, earSize - 1);
        c.scale(earSize, earSize - fold);
      }
      if (earColor) c.fillStyle = earColor;
      c.beginPath();
      c.moveTo(-5, -2.3);
      c.bezierCurveTo(-3.4, -5, -.8, -11.6, .66, -11.6);
      c.bezierCurveTo(2.22, -11.6, 3.64, -3.12, 2.86, 1.66);
      c.fill();
      if (view > 0) {
        c.globalAlpha = min(1, view * 2);
        c.fillStyle = iris ? '#e994b3' : earColor || coatColor ? tint('#aaa', earColor || fur, '#888') : '#252334';
        c.beginPath();
        c.moveTo(-2.6, -4);
        c.quadraticCurveTo(.75, -12.6, 1.2, -8.5);
        c.quadraticCurveTo(2, -4.55, 1.6, -2);
        c.fill();
      }
      c.restore();
    }
    if (coatColor) {
      const sheen = c.createLinearGradient(0, -8, 0, 8);
      sheen.addColorStop(0, tint('#aaa', fur, '#888'));
      sheen.addColorStop(.37, fur);
      sheen.addColorStop(.8, fur);
      sheen.addColorStop(1, tint('#777', fur, '#888'));
      c.fillStyle = sheen;
    }
    oval(c, [0, 0], 8.93, 8.18);
    c.clip();
    if (coatColor) c.fillStyle = fur;
    if (iris && view > 0) {
      c.save();
      c.translate(look * 5.79, -5.25);
      c.scale(view, 1);
      c.fillStyle = gold;
      oval(c, [0, 0], 1.78);
      c.fillStyle = fur;
      oval(c, [.76, -.6], 1.46);
      c.translate(0, 9.4);
      c.strokeStyle = dark ? '#ffcdcf' : '#392237';
      c.lineWidth = .46;
      c.beginPath();
      c.moveTo(-1.48, 0);
      c.quadraticCurveTo(-.74, 1.2, 0, 0);
      c.quadraticCurveTo(.74, 1.2, 1.48, 0);
      c.stroke();
      c.restore();
    }
    if (p.action === 'speak' && view > 0) {
      c.fillStyle = '#fc92a0';
      oval(c, [look * 5.79, 4.44], 1.44 * view, 1.16 + .82 * sin(23 * time));
    }
    // Eyes roll around the cheeks independently. At profile the far eye
    // vanishes and the near one foreshortens to a thin amber crescent.
    for (const sign of sides) {
      const angle = yaw - sign * .48;
      const visible = sin(angle);
      if (visible <= .01) continue;
      c.save();
      c.translate((7.74 - 1.8 * look * look) * cos(angle) + .26 * p.gazeX * visible,
        (iris ? 1 : 1.7) - visible * .55 + .74 * p.gazeY);
      c.scale(sqrt(visible), 1);
      if (iris) {
        c.fillStyle = '#f78bab';
        oval(c, [.72 * sign, 3.25], 1.27, .57);
      }
      if (eyeSize !== 1) c.scale(eyeSize, eyeSize);
      c.lineWidth = .84;
      c.strokeStyle = eyeColor || gold;
      c.beginPath();
      if (sleep > .47 || p.blink > .64 || p.purr > .12 || stretch > .45) {
        c.moveTo(-1.9, 0);
        c.quadraticCurveTo(0, p.purr ? -2.6 : 1.7, 1.9, 0);
        c.stroke();
      } else if (p.dizzy > .35 && p.dizzy < 1.85) {
        c.moveTo(-1, -1);
        c.lineTo(1, 1);
        c.moveTo(1, -1);
        c.lineTo(-1, 1);
        c.stroke();
      } else if (iris) {
        c.scale(2.36, 2.69 * (1 - p.blink));
        iris(c, p, eyeColor || gold);
      } else {
        c.ellipse(0, 0, 2.01, 2.14 * (1 - p.blink), 0, 0, tau);
        // The original silhouette doubles as the pupil only on black fur.
        if (coatColor) {
          c.fillStyle = '#100c1c';
          c.fill();
        }
        if ((eyeColor || coatColor) && dark === (luma(eyeColor || gold) < 106)) {
          c.save();
          c.lineWidth = 1.24;
          c.strokeStyle = dark ? '#ffefd5' : '#382939';
          c.stroke();
          c.restore();
        }
        c.stroke();
        c.fillStyle = '#fff4c2';
        oval(c, [-.63 + .6 * p.gazeX, -.74 + .5 * p.gazeY], .42 * (1 - p.blink));
      }
      c.restore();
    }
    c.restore();
  }

  const legs = [leg(false, 1), leg(false, -1), leg(true, 1), leg(true, -1)];
  const contact = catContact(p, legs[2].toe, legs[3].toe);
  c.anchor?.('paw', contact[0], contact[1], 0);
  tail();
  for (const foot of legs) if (foot.behind) limb(foot);
  if (depth < -.44) face();
  body();
  if (p.outfit && p.outfit !== 3) dressCat(c, p, hip, chest, depth, .32 + sit);
  for (const foot of legs) if (!foot.behind && !foot.foreground) limb(foot);
  if (p.outfit === 3) dressCat(c, p, hip, chest, depth, .32 + sit);
  if (depth >= -.44) face();
  const near = forward > 0 ? 2 : 3;
  for (const foot of [legs[5 - near], legs[near]]) {
    if (foot.foreground) {
      c.save();
      protectFace(c, head, 8.51, 6.96);
      limb(foot);
      c.restore();
    }
    if (foot.present) palm(foot);
  }
  c.restore();
}
