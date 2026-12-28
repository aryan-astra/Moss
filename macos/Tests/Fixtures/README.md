# Behaviour fixtures

Traces from the web component, originally captured with getmoss 0.5.0.
The wave, grip, pat and dance samples use the revised shared motion.
Positions are in points with y down. Numbers are rounded to six decimals, so allow about 2e-6.
Thread points have five decimals. The `brain.json` test allows 0.01 points.

`fields` names the columns of each sample. `constant` holds columns that never change.

- `motion.json`: `createMotion` poses. Start with `defaults`. For each part: reset if `reset` is true,
  merge `set` into the state, call `swat(part.swat)` if present, then take `steps` steps of `dt`.
  The age of step i, counted from 1, is `age0 + i * dt`, or just `age0` when `hold` is true.
  State carries over to the next part. A null `distance` means it was not supplied.
  `step` counts from the start of the scenario. Angles are radians.
- `pursuit.json`: one `pursue` body per case, `start` is x, y, vx, vy. `target` is the stopping point.
  `retarget` applies just before that step. `distance` is the last return value, `total` the sum.
- `chase.json`: `pursue` and `createMotion` together, in the order the component runs them.
  A point sets the target before its frame and stops half a body away. Age restarts at each point
  and whenever the body moves.
- `stroke.json`: pointer samples `[x, milliseconds]`. `results` lists `[sample index, reaction]`.
  `near` is one value, or one for each sample.
- `look.json`: `normalizeLook`. Null in the output means undefined.
- `yarn-traces.json`: yarn ball. Each case starts parked after a resize to its own dimensions.
  Ops: `step count canBat`, `resize width height size homeY`, and `grab|drag|release|cancel x y milliseconds`.
  A sample is taken after each op and every few steps. `events` lists `[step, event]`.
  `thread` holds the 12 points after the ball's own, relative to its centre in radii, and is
  only recorded in some samples. The thread advances once per redraw: on each moving step and drag.
- `brain.json`: steps from the original element. `['e', ms, op, ...]` is input, `['t', ms, x, y]` a redraw
  with the drawn centre in points (often without x and y), `['s', clip]` a sound.
  During a strike, `['t', ms, x, y, targetX, targetY, attack]` records the body centre before
  leaning, its target and the stroke strength. Measure the paw on the current drawing. Its gap
  to the target should shrink by the smaller of that gap and 17 drawing units, times attack squared.

The files are data only. To regenerate, run the original `moss-pet.js` and its `art` modules
from the npm package through the same inputs.
