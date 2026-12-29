// Pose adapter for the native follower. LiveArt maps the artist IDs once,
// and actions follow Act. Native heading starts screen-down.
var mossBuffer = new Float64Array(65536);
var mossFrame = (function () {
  var c = createRecorder(mossBuffer);
  var names = mossArt.petNames;
  var footing = mossArt.createFooting();
  var actions = ['idle','walk','run','bound','sit','busy','lie','sleep','wake','stretch',
    'left','right','both','drag','roll','purr','tumble','speak','dance','groom','sniff',
    'wave','pounce','yawn','shake','build','jump','land','kick','pat','dizzy'];
  var pi = Math.PI, sin = Math.sin, cos = Math.cos;
  function clamp(t) { return Math.max(0, Math.min(1, t)); }
  function ease(t) { return .5 - .5 * cos(pi * clamp(t)); }
  function hex(rgb) { return rgb < 0 ? undefined : '#' + (0x1000000 + rgb).toString(16).slice(1); }

  return function () {
    var b = mossBuffer, pet = names[b[0]], style = b[1] ? 'anime' : 'original';
    var act = actions[b[2]], still = b[13], t = still ? 0 : b[3], u = clamp(b[4]);
    var side = b[12] < 0 ? -1 : 1, phase = still ? 0 : b[6];
    var yaw = pi / 2 - b[5], beat = still ? 0 : b[16];
    var air = still ? 0 : clamp(b[14]), climb = b[15] === 1 || b[15] === 3 || b[15] === 5 ? air : 0;
    var gait = act === 'walk' || act === 'run' || act === 'bound';
    var following = b[19] > 0;
    // Live headings track a screen-space path. Undo the rig's foreshortening
    // before rotating the feet so a diagonal step lands on that same path.
    // Studio headings already specify a viewing angle.
    if (following) yaw = Math.atan2(sin(yaw) / (.62 + .38 * climb), cos(yaw));
    var turn = still ? 0 : Math.max(-1, Math.min(1, -b[8]));
    // Keep the feet cycling under an independent forelimb stroke. Raw
    // pointer distances may be several monitors long, so cap the reach.
    var swipe = act === 'left' || act === 'right' || act === 'both';
    var grip = act === 'drag';
    var travel = !still && (gait || swipe || grip) ? Math.max(gait ? .24 : 0, ease(b[7] / 81), air) : 0;
    if (!still && following && b[21] >= 0) travel = Math.max(climb, clamp(b[21]));
    // The follower includes pivot steps in its travel weight. Clover's
    // feet can replant on a turn without launching the whole rabbit.
    if (pet === 'clover' && following && (gait || act === 'idle')) travel = Math.min(travel, ease(b[7] / 50));
    var radius = Math.sqrt(b[17] * b[17] + b[18] * b[18]);
    // Only Inky can uncoil a full arm. The hermit crab and axolotl share
    // the resident's room but move on their own shorter legs.
    var limit = Math.max(1, radius / (pet === 'inky' ? 40 : 23));
    var ax = (swipe || grip) ? b[17] / limit : 0;
    var ay = (swipe || grip) ? b[18] / limit : 0;
    var attack = 0, support = grip || act === 'both' ? b[36] : 0;
    // The artists' legacy sleep channel folds the entire body onto the
    // floor. Only Lie needs it. A seated nap moves the neck and eyelids.
    var pulse = sin(pi * u), sway = 0, stretch = 0, paw = 0, spin = 0, lie = 0;
    var doze = clamp(b[38]), yawn = 0;
    var tilt = .046 * sin(2 * t) + .16 * turn - .05 * b[11];
    var gaze = b[9], squash = 0, lift = 0, curl = 0, purr = 0;
    var baseFacing = yaw;
    switch (act) {
      case 'left': case 'right': case 'both': case 'drag':
        side = act === 'left' ? -1 : act === 'right' ? 1 : 0;
        // Use a single stroke through pickup, hold and release. The
        // original paw keeps the weight until the other paw catches up.
        var release = grip ? 1 : ease((1 - u) / .45);
        // A live pickup has a dedicated 135 ms clock. A sampled Studio
        // drag lasts 1.6 s and should reach its mark early in the clip.
        paw = grip ? ease(u / (following ? .58 : .17)) : ease(u / .24) * release;
        attack = grip ? ease(u / (following ? .82 : .28)) : ease((u - .11) / .275) * release;
        if (!still) {
          // Buttons select a shoulder, even when viewed from behind. Wind
          // up on that side, then lean into the actual pointer at impact.
          var hand = side || support;
          var shoulder = hand * sin(yaw) + (1 - Math.abs(hand)) * cos(yaw);
          var intent = radius > 0 ? b[17] / Math.max(1, radius) : shoulder;
          tilt += .15 * (intent * attack - shoulder * (paw - attack));
          squash = .054 * (paw - attack) - .024 * attack;
        }
        break;
      case 'wave':
        // Keep one foot bearing weight while the other rises. Wing artists
        // use the opening angle for each stroke. Paws and tentacles already
        // curl at the wrist, so keep them aloft throughout the greeting.
        var raise = ease((u - .07) / .17) * ease((.94 - u) / .16);
        var lean = ease(u / .21) * ease((1 - u) / .15);
        var stroke = clamp((u - .24) / .54);
        var sweep = still ? 0 : cos(6 * pi * stroke * (1 + .14 * (1 - stroke))) * (1 - .36 * ease(stroke));
        paw = raise;
        var lateral = side * sin(yaw);
        tilt -= lateral * lean * (.14 + .035 * sweep);
        if (!still) {
          var dip = ease(u / .085) * ease((.19 - u) / .105) + .48 * ease((u - .86) / .08) * ease((1 - u) / .06);
          var nod = ease((u - .12) / .15) * ease((.48 - u) / .21);
          squash = .046 * dip - .027 * nod;
          turn += side * .15 * lean;
          gaze += lateral * .21 * dip;
        }
        break;
      case 'jump':
        // Flex before takeoff and absorb the landing. The window supplies
        // the flight arc, while the shared rig tucks the legs in the air.
        var age = .58 * u;
        var compression = age < .1 ? age / .1 : (age - .46) / .12;
        squash = still ? 0 : .14 * sin(pi * clamp(compression));
        break;
      case 'kick': case 'pounce':
        stretch = pulse * .9; paw = pulse;
        squash = .19 * sin(2 * pi * u) * cos(pi * u);
        lift = act === 'pounce' && !following ? 4 * pulse : 0; break;
      case 'land': squash = .25 * pulse; break;
      case 'dance':
        side = 0;
        if (!still) {
          phase = 16 * pi * u; yaw += .5 * sin(phase * .5); tilt += .17 * cos(phase * .5) * sin(yaw);
          paw = .5 - .5 * cos(phase); travel = 1;
        }
        break;
      case 'lie': lie = .72 * ease(u * 3); break;
      case 'stretch': stretch = pulse; break;
      case 'busy':
        if (!still) { gaze += .32 * cos(4 * pi * u); tilt += .11 * sin(4 * pi * u); }
        break;
      case 'roll': case 'tumble': spin = side * 2 * pi * ease(u); curl = pulse; break;
      case 'pat': case 'purr': purr = pulse; tilt += .17 * side * pulse; squash = .1 * pulse; break;
      case 'shake': sway = .24 * pulse * sin(10 * pi * u); yaw += sway; tilt -= sway; break;
      case 'build': case 'groom':
        paw = pulse * (.65 - .35 * cos(8 * pi * u)); tilt -= side * paw * .24; break;
      case 'sniff': stretch = .36 * pulse; yaw += pulse * .3 * sin(4 * pi * u); break;
      case 'speak': squash = .075 * sin(4 * pi * u); tilt += .17 * pulse; break;
      case 'yawn': yawn = ease(u / .42) * ease((1 - u) / .48); break;
    }
    if (climb) {
      paw = Math.max(paw, climb * (.6 + .4 * cos(phase)));
      tilt += .1 * climb * sin(phase);
    }
    if (following && !still && radius > 0 && (swipe || grip)) {
      // A live follower can turn into a catch. Use the lateral component
      // so a pointer passing behind it cannot flip the turn by 39 degrees.
      // Studio supplies the viewing angle independently of its target.
      var look = Math.atan2(Math.max(ay, .45 * Math.min(radius, 23)), ax);
      yaw += .34 * sin(look - yaw) * attack;
    }
    var sit = act === 'sit' || act === 'idle' || act === 'pat' || act === 'wave' ||
      act === 'sleep' || act === 'yawn' ? 1 : act === 'wake' ? 1 - ease(u) : swipe ? (1 - travel) * (1 - paw) : 0;
    // Outings ease onto the seat and back out without a walking stride.
    if ((following || act === 'sit' || act === 'wake') && b[22] >= 0) sit = clamp(b[22]);
    if (following && b[23] >= 0) lie = clamp(b[23]);
    // During acceleration the follower already integrated this stride.
    // Deriving sprint from raw velocity again would let planted feet slide.
    var sprint = following ? clamp((b[19] - 24) / 24) : travel * ease((b[7] / 2.36 - 48) / 108);
    if (still) sprint = 0;
    // Let the eyes find the target first. The moving hand has its own
    // windup, so it never has to lift all four feet off the ground.
    var lead = !still && (swipe || grip) && radius > 1 ? paw * .78 : 0;
    var range = Math.max(1, Math.sqrt(ax * ax + ay * ay));
    // Let the chin lift into the yawn, then sink a little with each
    // exhale. Keep the artist clock continuous so breathing never jumps.
    var speech = b[40] > 0 && b[40] <= 1 ? b[40] : 0;
    var nod = (1.75 - .31 * sin(1.56 * t)) * doze - .92 * yawn - (still ? 0 : .52 * speech);
    tilt = tilt * (1 - doze) + (.15 * sin(yaw) + .2 * cos(yaw)) * nod / 1.75;
    gaze *= 1 - doze;
    beat = swipe || grip || climb || air ? 0 : clamp(beat) * (1 - Math.max(lie, doze));
    var pose = {
      action: act, time: t, facing: yaw, baseFacing: baseFacing, stride: phase, travel: travel,
      sprint: sprint, strideDistance: 24 + 24 * sprint, turn: turn, push: still ? 0 : b[20],
      jump: act === 'jump' ? air : 0, climb: climb, flying: b[15] === 2 ? air : 0,
      lift: act === 'jump' ? 0 : air, wallSide: b[12] < 0 ? -1 : 1, planned: !following,
      gazeX: (cos(yaw) * .65 + .42 * gaze) * (1 - lead) + lead * ax / range,
      gazeY: (sin(yaw) * .3 - .26 * climb) * (1 - lead) + lead * ay / range,
      sleep: lie, doze: doze, nod: nod, speech: speech, yawn: act === 'yawn' ? yawn : undefined,
      blink: Math.max(clamp(doze + yawn), b[10]), tilt: tilt + .05 * beat,
      aimX: ax, aimY: ay, attack: attack, overhead: clamp(b[39]),
      paw: paw, side: side, sit: sit, supportPaw: support, beat: beat, sweep: sweep,
      outfit: b[33], mittens: b[34] === 1, thread: b[35],
      stretch: stretch, curl: curl, spin: still ? 0 : spin, purr: purr,
      dizzy: act === 'dizzy' ? 2.5 * (1 - u) : 0,
      drag: grip || act === 'both' ? attack * (1 - Math.abs(support)) : 0
    };
    // This context is shared with independent Studio and gallery renders.
    // A preview must never release or replace a live paw contact.
    if (b[24] && !still) pose.plant = footing(pet, pose, b[25], b[26]);
    if (b[32] === 1) pose.look = {
      coatColor: hex(b[27]), eyeColor: hex(b[28]), earColor: hex(b[29]),
      eyeSize: b[30], earSize: b[31]
    };
    c.reset();
    // A renderer that outlines the finished silhouette can omit the borders
    // of overlapping parts. The user's outline switch controls the final rim.
    c.singleOutline = b[37] === 1;
    c.translate(110, 145 - (still ? 0 : 2.3 * lift));
    c.scale(2.36 * (1 + squash * .5), 2.36 * (1 - squash));
    mossArt.drawCompanion(c, pose, pet, style);
    return c.finish();
  };
})();
