// Pose adapter for the Mac app. It hands complete poses to the shared
// artists, unlike desktop.js, which derives them from the Windows rig.
// The app supplies mossInput (one frame's numbers), mossBuffer (the drawing)
// and mossExtra (the reaction above it, painted without a sticker edge).
var mossFrame = (function () {
  var c = createRecorder(mossBuffer), r = createRecorder(mossExtra);
  var names = mossArt.petNames, sparkle = mossArt.sparkle;
  // PetAction followed by PetPose.Reach.
  var actions = ['pat', 'dizzy', 'wave', 'dance', 'jump', 'speak', 'roll', 'sleep', 'busy', 'idle',
    'left', 'right', 'both', 'drag'];
  var fields = ['time', 'facing', 'stride', 'strideDistance', 'travel', 'sprint', 'push', 'turn',
    'jump', 'squash', 'gazeX', 'gazeY', 'sleep', 'blink', 'tilt', 'paw', 'side', 'sit', 'stretch',
    'curl', 'spin', 'purr', 'dizzy', 'drag', 'attack', 'aimX', 'aimY', 'lift', 'sweep', 'supportPaw'];
  // The Mac follower stays on the ground. Other hosts supply flight and wall poses.
  var pose = { climb: 0, flying: 0, wallSide: 1, beat: 0, planned: false };
  var look = {}, footing = [], PI = Math.PI, tau = 2 * PI, sin = Math.sin, cos = Math.cos;
  var rim = '#fffcf6';

  function hex(rgb) { return rgb < 0 ? undefined : '#' + (0x1000000 + rgb).toString(16).slice(1); }

  // From getmoss art/paint.js.
  function reaction(p) {
    var i;
    if (p.sleep > .8) {
      for (i = 0; i < 2; i++) {
        var age = (p.time * .46 + i / 2) % 1;
        var x = 11 + 6 * age, y = -22 - 17 * age, size = 3 + age * 2;
        r.globalAlpha = sin(PI * age);
        r.beginPath();
        r.moveTo(x, y - size);
        r.lineTo(x + size, y - size);
        r.lineTo(x, y);
        r.lineTo(x + size, y);
        r.strokeStyle = rim;
        r.lineWidth = 2.6;
        r.stroke();
        r.strokeStyle = '#72a8ee';
        r.lineWidth = 1.45;
        r.stroke();
      }
    } else if (p.action === 'busy' || p.action === 'speak') {
      r.fillStyle = '#6683ee';
      r.strokeStyle = rim;
      r.lineWidth = 1.4;
      for (i = 0; i < 3; i++) {
        var wave = .5 + .5 * sin(7 * p.time - i * 1.3);
        r.beginPath();
        if (p.action === 'speak') {
          var side = cos(p.facing) < 0 ? -1 : 1, angle = (i - 1) * .59, reach = 6 + wave * 3;
          r.moveTo(side * (16 + 3 * cos(angle)), -31 + 3 * sin(angle));
          r.lineTo(side * (16 + reach * cos(angle)), -31 + reach * sin(angle));
          r.strokeStyle = rim;
          r.lineWidth = 4;
          r.stroke();
          r.strokeStyle = '#ec9853';
          r.lineWidth = 1.4;
        } else {
          r.arc((i - 1) * 5, -42 - 1.7 * wave, 1.2 + .5 * wave, 0, tau);
          r.fill();
        }
        r.stroke();
      }
    } else if (p.purr || p.dizzy > .3) {
      r.fillStyle = p.purr ? '#ff729e' : '#ffbf35';
      r.strokeStyle = rim;
      r.lineWidth = 1.45;
      for (i = -1; i <= 1; i++) {
        var t = p.time * 6 + i * tau / 3, u = 14 * cos(t), v = -42 + sin(t) * 2.6;
        if (p.purr) {
          r.beginPath();
          r.moveTo(u, v + 3);
          r.bezierCurveTo(u - 6.8, v - 1, u - 2.4, v - 5, u, v - 2);
          r.bezierCurveTo(u + 2.4, v - 5, u + 6.8, v - 1, u, v + 3);
        } else {
          sparkle(r, u, v, 3.7);
        }
        r.stroke();
        r.fill();
      }
    }
  }

  // Both drawings are in units of the 69 by 69 artboard, from its top left.
  return function () {
    var b = mossInput, pet = names[b[0]], slot = b[3], i = 0;
    pose.action = b[2] < 0 ? null : actions[b[2]];
    for (; i < fields.length; i++) pose[fields[i]] = b[13 + i];
    pose.outfit = b[43];
    pose.mittens = b[44] === 1;
    pose.thread = b[45];
    pose.look = undefined;
    if (b[7]) {
      if (look.coat !== b[8] || look.eye !== b[9] || look.ear !== b[10] ||
          look.eyeSize !== b[11] || look.earSize !== b[12]) look = {
        coat: b[8], eye: b[9], ear: b[10], eyeSize: b[11], earSize: b[12],
        coatColor: hex(b[8]), eyeColor: hex(b[9]), earColor: hex(b[10])
      };
      pose.look = look;
    }
    // Every live pet remembers its own planted paws. Stills have no slot.
    pose.plant = undefined;
    if (slot >= 0) {
      if (b[4] || !footing[slot]) footing[slot] = mossArt.createFooting();
      pose.plant = footing[slot](pet, pose, b[5], b[6]);
    }
    c.reset();
    // Sticker adds a single paper edge after the whole silhouette is painted.
    c.singleOutline = true;
    c.translate(34.5, 55.2);
    c.scale(1 + .5 * pose.squash, 1 - pose.squash);
    mossArt.drawCompanion(c, pose, pet, b[1] ? 'anime' : 'original');
    r.reset();
    r.translate(34.5, 55.2);
    reaction(pose);
    r.finish();
    return c.finish();
  };
})();
