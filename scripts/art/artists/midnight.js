import { luma, tint } from './look.js';
import { pawStep } from './gait.js';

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
  const { coatColor, earColor, eyeColor, eyeSize = 1, earSize = 1 } = p.look || {};
  const fur = coatColor || (iris ? '#17152e' : '#050508');
  const dark = luma(fur) < 106;
  const far = coatColor ? tint(dark ? '#999' : '#666', fur, '#888') : iris ? '#302b4a' : '#22202c';
  const { time, stride, travel, sprint, paw, side, sleep, drag, stretch, curl } = p;
  const { turn = 0, push = 0, jump = 0, attack = 0, aimX = 0, aimY = 0 } = p;
  const forward = cos(p.facing), depth = sin(p.facing);
  const gather = max(curl, sleep);
  const bow = max(stretch, drag) * (1 - gather);
  const sit = p.sit * (1 - gather) * (1 - bow);
  const move = travel * (1 - gather);
  const run = move * sprint;
  const walk = move - run;
  const bound = sin(stride - .8) * run;
  const breathe = (.38 + .17 * sleep) * sin(time * 2.35);
  // A close catch brings the chest upright over the back feet, leaving
  // space between the eyes and the raised pads at the pointer.
  const brace = (side ? 0 : paw) * (1 - drag) * (1 - move);
  const catchLift = attack * (1 - drag) * clamp(depth + .85) * clamp(1 - hypot(aimX, aimY) / 14);
  const spring = 2.6 * max(0, bound) + 2.1 * (paw - attack);
  const tuck = 3.8 * curl + 4.4 * jump;
  const length = 1 - .51 * sit - .26 * sleep - .65 * curl + .22 * bound;
  const sway = .75 * walk * sin(stride) + 2.1 * turn * move;
  const hipX = -7.7 * length + 5 * brace, chestX = 6.1 * length + .9 * push - 2.8 * brace;
  const hipZ = 14.1 - 6.55 * sit - 6.7 * gather + 2.8 * bow + .72 * push
    - .64 * walk * cos(2 * stride) + 1.4 * run * cos(stride) + spring;
  const chestZ = 14.65 + 2 * brace + 2.4 * catchLift - 6.9 * gather - 6.2 * bow - 1.1 * push + .6 * breathe
    + .64 * walk * cos(2 * stride) - 1.5 * run * cos(stride) + spring;
  const headZ = 22.8 + 1.75 * sit + 6.65 * catchLift - 14.5 * gather - 9.9 * bow - 3.6 * run
    + .5 * walk * cos(2 * stride - .6) + breathe + .74 * spring + .9 * paw;
  const project = (x, y, z) => [
    x * forward - y * depth,
    .62 * (x * depth + y * forward) - z - 8 * curl,
  ];
  const hip = project(hipX, -sway, hipZ);
  hip[0] -= 4.5 * curl + 3.5 * sleep;
  const chest = project(chestX, sway, chestZ);
  const head = project(11.3 * length - 4.5 * brace + 3 * bow + 1.5 * push + 1.7 * run,
    1.2 * sway - .8 * side * paw + .6 * p.gazeX, headZ);
  head[0] += 3.1 * curl + 1.1 * sleep;
  head[1] -= 3.6 * curl + 2 * paw + 2.8 * run * depth;

  c.save();
  c.lineCap = c.lineJoin = 'round';
  c.fillStyle = fur;

  function tail() {
    const rest = max(sit, gather);
    const drape = Math.tanh(3.4 * forward + 2.4 * depth);
    const swish = sin(2.35 * time - .4) + .65 * walk * sin(stride - .8);
    const drift = sin(2.35 * time - 1.2) + .65 * walk * sin(stride - 1.6);
    // Slow beats travel from the root to the tuft. A sprint unfurls the
    // hook into a low wave, while sitting lays it along the ground.
    function knot(reach, height, across, floorX, floorY) {
      // Open the curve sideways in an end-on view, where the animal's
      // spine foreshortens to a point. Keep a little space above the ears.
      const side = depth * abs(depth);
      const tx = hip[0] - reach * forward - across * side;
      const ty = hip[1] - height - .34 * reach * depth + 1.6 * side + 2 * clamp(p.dizzy);
      return [mix(tx, hip[0] + floorX * (1 - .72 * curl - .24 * sleep) * drape, rest),
        mix(ty, floorY - 10 * curl, rest)];
    }
    const trail = 1.4 * turn + .55 * p.tilt;
    const wave = sin(stride - 1.8) * run;
    const flick = 2 * drift + 3.8 * trail;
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
    contour(c, points, [2.55, 2.34, 2.06, 1.75, 1.45, 1.14, .91]);
    oval(c, points[6], .91);
  }

  function leg(front, flank) {
    const hand = -flank;
    const wave = front ? max(drag, !side || hand === side ? paw : 0) : 0;
    const hit = min(wave, max(drag, attack));
    const across = flank * 4.05;
    const rootX = front ? chestX : hipX;
    const rootZ = front ? chestZ : hipZ;
    const root = project(rootX, across * .55 + (front ? sway : -sway), rootZ);

    // The hind paw leads the forepaw on its side. As the stride lengthens,
    // the left/right pairs converge and the back flexes into a gallop.
    const beat = (front ? .21 + .26 * sprint : 0) + (flank > 0 ? .5 - .41 * sprint : 0);
    const step = pawStep(stride - tau * beat, p.strideDistance || 24 + 24 * sprint, .57 - .31 * sprint);
    const lift = step.lift * move;
    const reach = step.forward * move;
    const base = front ? 7.7 - 4.7 * sit + 7.7 * bow - 4 * gather : -7.6 + 6 * sit + 5.6 * gather + 7.6 * brace;
    const x = base + reach + (front ? -2 * push - 2.6 * jump : .7 * push + 3.5 * jump);
    const z = 2.21 + lift * (4.6 + 1.8 * sprint) + tuck + 2.55 * sleep;
    const toe = project(x, across, z);
    // Elbows fold backwards. The much larger hind thigh brings the knee
    // forward over a distinct backward-pointing hock before toe-off.
    const flex = 1 - .08 * abs(reach) + .24 * lift;
    const elbow = project(mix(rootX, x, .39) + (front ? -2.9 : 4.1) * flex,
      across * .88, mix(rootZ, z, .43) - 1.65 * sit);
    const ankle = project(mix(rootX, x, .81) - (front ? 1.1 : 3.3) * flex - 1.3 * step.roll * move,
      across, mix(rootZ, z, .79) + (front ? -.5 : .8) * flex);

    if (p.plant) {
      const tx = toe[0], ty = toe[1];
      p.plant(front, flank, toe, step.lift);
      elbow[0] += .39 * (toe[0] - tx);
      elbow[1] += .43 * (toe[1] - ty);
      ankle[0] += .81 * (toe[0] - tx);
      ankle[1] += .79 * (toe[1] - ty);
    }
    if (wave) {
      const grip = !side || drag > .01;
      const windX = hand * 14.1 + 2.6 * forward, windY = -16.2 - 2.5 * paw;
      const aimedX = aimX + (grip ? hand * 2.65 : 0), aimedY = aimY - 18;
      toe[0] = mix(toe[0], windX, wave) + (aimedX - windX) * hit;
      toe[1] = mix(toe[1], windY, wave) + (aimedY - windY) * hit;
      const bend = hand * (grip ? 3.6 : 5.3);
      for (const axis of [0, 1]) {
        elbow[axis] = mix(elbow[axis], mix(root[axis], toe[axis], .43) + (axis ? 3 : bend), wave);
        ankle[axis] = mix(ankle[axis], mix(elbow[axis], toe[axis], .73) + (axis ? -.1 : .22 * bend), wave);
      }
    }
    return { front, flank, hand, wave, root, elbow, ankle, toe, lift, roll: step.roll * move };
  }

  function limb({ front, flank, hand, wave, root, elbow, ankle, toe, lift, roll }) {
    const behind = flank * forward < 0;
    c.fillStyle = behind && wave < .01 ? far : fur;
    const radii = front ? [4.66, 3.69, 2.61, 2.34] : [5.4, 4.29, 2.77, 2.3];
    contour(c, [root, elbow, ankle, toe], radii);
    oval(c, root, radii[0]);
    const pad = 2.21 + .44 * wave;
    oval(c, toe, 2.62 + .14 * wave, pad, .48 * roll * forward);
    // A tapered crease keeps an arm legible against the matching chest.
    const contrast = max(wave, sit * max(0, depth));
    if (front && !behind && contrast > .02) {
      c.save();
      c.globalAlpha = (coatColor ? .54 : .28) * contrast;
      c.fillStyle = dark ? '#d9d4f2' : '#302b4a';
      const dx = -hand * 2.4;
      contour(c, [[root[0] + dx, root[1] + 1.2], [elbow[0] + dx, elbow[1]],
        [ankle[0] + dx, ankle[1]]], [0, .35, 0]);
      c.restore();
    }
    const weight = clamp(1 - 1.6 * lift - wave - jump - gather);
    c.anchor?.('foot', toe[0], toe[1] + pad, weight);
    if (front && hand === (side || 1)) c.anchor?.('paw', toe[0], toe[1], 0);
    c.fillStyle = fur;
  }

  // The forearm passes behind the chin. Only the paw crosses the face,
  // so a swipe on the opposite side won't obscure both eyes.
  function palm({ toe, wave }) {
    c.save();
    c.globalAlpha = wave;
    oval(c, toe, 2.76, 2.65);
    c.lineWidth = .43;
    c.strokeStyle = iris ? '#9183a9' : '#665c70';
    c.stroke();
    c.fillStyle = iris ? '#f78bab' : gold;
    oval(c, [toe[0], toe[1] + .62], 1.23, .9);
    for (const i of [-1, 0, 1])
      oval(c, [toe[0] + i * 1.22, toe[1] - 1.33 + abs(i) * .45], .48);
    c.restore();
  }

  function body() {
    const haunch = 7.08 + 2.46 * sit + 1.35 * gather;
    const rib = 6.82 + .68 * sit + .85 * gather;
    const waist = [mix(hip[0], chest[0], .52), mix(hip[1], chest[1], .52) - 1.14 + 1.15 * bound];
    const neck = [mix(chest[0], head[0], .48), mix(chest[1], head[1], .48)];
    contour(c, [hip, waist, chest], [haunch, 6.46 + gather, rib]);
    oval(c, hip, haunch, haunch - .52 * sit);
    oval(c, chest, rib);
    // A seated cat's shoulders disappear into the ruff. Carry the back
    // up to the nape in one long curve while its chest rounds forward.
    const spine = [mix(waist[0], neck[0], .56), mix(waist[1], neck[1], .56)];
    contour(c, [hip, spine, head], [haunch, 3.2 + 4.38 * sit, 7.15 + .48 * sit]);
    contour(c, [chest, neck, head], [rib, 6.35 + .94 * sit, 7.31 + .58 * sit]);
  }

  function face() {
    const yaw = p.facing + .13 * turn + forward * (.53 * sit + .3 * sleep + .13 * (1 - move));
    const look = cos(yaw), view = sin(yaw);
    c.save();
    c.translate(...head);
    c.anchor?.('head', 0, 0, 8.3);
    c.rotate(p.tilt + .044 * walk * sin(stride) + .25 * sleep + .07 * bound);
    if (iris) c.scale(1.07, 1.07);

    for (const sign of sides) {
      c.save();
      const flick = max(0, sin(time * 1.91 + sign)) ** 24;
      const back = (.36 * run + .2 * push) * sign * look;
      c.translate(sign * (1.3 + 4.05 * abs(view)) - look * 1.7, -3.7);
      c.scale(sign, 1);
      c.rotate(.12 + .22 * flick + .42 * gather - back);
      if (earSize !== 1) {
        const fold = clamp(4 * (p.dizzy || 0)) * max(0, earSize - 1);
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
    if (coatColor) c.fillStyle = fur;
    if (iris && view > 0) {
      c.save();
      c.translate(look * 6.6, -5.25);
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
      oval(c, [look * 6.6, 4.44], 1.44 * view, 1.16 + .82 * sin(23 * time));
    }
    // Eyes roll around the cheeks independently. At profile the far eye
    // vanishes and the near one foreshortens to a thin amber crescent.
    for (const sign of sides) {
      const angle = yaw - sign * .48;
      const visible = sin(angle);
      if (visible <= .01) continue;
      c.save();
      c.translate(7.74 * cos(angle) + .26 * p.gazeX * visible,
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

  const legs = [];
  for (const flank of sides) legs.push(leg(false, flank), leg(true, flank));
  tail();
  if (depth < -.44) face();
  for (const foot of legs) if (foot.wave < .01 && foot.flank * forward < 0) limb(foot);
  body();
  for (const foot of legs) if (foot.wave >= .01 || foot.flank * forward >= 0) limb(foot);
  if (depth >= -.44) face();
  for (const foot of legs) if (foot.wave >= .01) palm(foot);
  c.restore();
}
