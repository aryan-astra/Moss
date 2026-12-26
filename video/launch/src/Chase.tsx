import { createMotion } from "getmoss/art/motion.js";
import {
  Burst,
  Dots,
  Picture,
  Plate,
  Pointer,
  Type,
  center,
  ink,
  lemon,
  milk,
  rose,
} from "./Art";
import { Pet } from "./Pet";
import { Yarn } from "./Yarn";
import { ease, FRONT, hop, keys, lerp, line, pop, useStage } from "./movement";

// The chase has its own path in each cut. Feed the ground-plane velocity
// to the same stride and turning model used by the web component.
function follow(t: number, w: number, h: number, size: number) {
  const tall = h > w;
  function position(s: number) {
    const outward = line(s, 0.08, 1.74);
    const home = line(s, 1.92, 3.15);
    const route = (v: number) => v * v * (3 - 2 * v);
    return {
      x:
        w *
        (-0.18 +
          (tall ? 0.93 : 0.98) * route(outward) -
          (tall ? 0.25 : 0.3) * route(home)),
      y:
        h * ((tall ? 0.742 : 0.799) - 0.092 * hop(outward) + 0.045 * hop(home)),
    };
  }
  const motion = createMotion();
  motion.pose.facing = 0;
  const steps = Math.ceil(t * 120);
  let p = position(0);
  for (let j = 1; j <= steps; j++) {
    const sec = j / 120,
      q = position(sec);
    const vx = (q.x - p.x) * 120,
      vy = (q.y - p.y) * 120;
    motion.step(1 / 120, {
      vx,
      vy,
      dx: 0,
      dy: 0,
      action: null,
      age: 0,
      size: (size * 69) / 66,
      speed: 1,
      side: 1,
    });
    p = q;
  }
  return { ...p, pose: { ...motion.pose } };
}

export function Chase() {
  const { t, tall, w, h } = useStage();
  const walkSize = tall ? 409 : 452;
  const patZoom = ease(t, 3.08, 3.75) - ease(t, 5.15, 5.95);
  const pull = ease(t, 5.15, 6.05);
  const ballIn = pop(t, 5.55, 0.58);
  const chase = follow(Math.min(3.4, t), w, h, walkSize);
  const size =
    walkSize + patZoom * (tall ? 308 : 191) + pull * (tall ? 32 : 58);
  const x =
    chase.x + (tall ? 0 : 270) * patZoom - w * (tall ? 0.192 : 0.23) * pull;
  const floor = chase.y + (tall ? 35 : 62) * patZoom;
  const base = tall ? w * 2.76 : w * 1.08;
  const bgW = base * (1 + 0.18 * patZoom),
    bgH = h * (1.06 + 0.16 * patZoom);
  const fingerX = x + size * (0.05 + 0.125 * Math.sin((t - 3.38) * 9));
  const fingerY = floor - size * (0.727 + 0.025 * Math.sin((t - 3.38) * 18));
  const lead = lerp(1, -1, ease(t, 1.54, 1.95));
  const cursorX = lerp(
    Math.min(w - 100, chase.x + lead * walkSize * (lead > 0 ? 0.619 : 0.79)),
    fingerX,
    ease(t, 2.74, 3.55),
  );
  const cursorY = lerp(
    chase.y -
      walkSize *
        (0.52 + 0.12 * Math.sin(t * 4) + 0.54 * hop(line(t, 1.52, 2.05))),
    fingerY,
    ease(t, 2.74, 3.55),
  );
  const radius = tall ? 74 : 87;
  const parkX = w * (tall ? 0.786 : 0.746),
    parkY = floor - radius + 12;
  const strikeX =
    w * (tall ? 0.308 : 0.27) +
    (walkSize + (tall ? 32 : 58)) * 0.4 +
    radius * 0.84;
  const strikeY =
    h * (tall ? 0.742 : 0.799) - (walkSize + (tall ? 32 : 58)) * 0.3;
  const throwing = line(t, 6.75, 8),
    bat = line(t, 8, 9.45);
  const ballX = lerp(parkX, strikeX, throwing) + (w * 0.702 - strikeX) * bat;
  const ballY =
    lerp(parkY, strikeY, throwing) -
    hop(throwing) * (tall ? 348 : 294) +
    (h + radius - strikeY) * bat -
    hop(bat) * (tall ? 623 : 506);
  const ballPointer = ease(t, 5.04, 6.05);
  const pointerX =
    lerp(cursorX, parkX - 5, ballPointer) + w * 0.65 * ease(t, 6.8, 7.55);
  const pointerY =
    lerp(cursorY, parkY - 21, ballPointer) -
    (tall ? 351 : 271) * ease(t, 6.8, 7.55);
  const isPat = t >= 3.58 && t < 4.78;
  const isHit = t >= 7.85 && t < 8.3;
  const side = keys(
    t,
    [3.34, 3.7, 5.1, 5.99, 7.6, 7.9, 8.34, 8.9],
    [1.18, FRONT, FRONT, 0.9, 0.86, 1.16, 1.05, 0.75],
  );
  const look =
    lerp(-0.98, 0.91, ease(t, 2.9, 3.75)) -
    1.7 * ease(t, 3.88, 4.32) +
    1.75 * ease(t, 4.55, 5.45);
  const headingIn = pop(t, 0.05, 0.52) * (1 - ease(t, 2.92, 3.26));
  return (
    <Plate color="#9cdbff">
      <Picture
        file="summer.webp"
        x={(w - bgW) / 2 - 40 * Math.sin(1.1 * t)}
        y={(h - bgH) * 0.7}
        w={bgW}
        h={bgH}
      />
      <Dots time={t} colors={[milk, lemon]} count={24} />
      {t < 3.27 ? (
        <Type
          name="Pointer follow"
          x={w * 0.5}
          y={h * (tall ? 0.24 : 0.205)}
          size={tall ? 142 : 156}
          stroke={milk}
          lift="#193a4d42"
          rot={-2}
          enter={headingIn}
        >
          {tall ? "Move your\ncursor." : "Move your cursor."}
        </Type>
      ) : null}
      {t > 3 && t < 5.63 ? (
        <Type
          name="Head pat"
          x={w * (tall ? 0.5 : 0.27)}
          y={h * (tall ? 0.22 : 0.42)}
          size={tall ? 149 : 170}
          stroke={milk}
          lift="#193a4d42"
          rot={-5}
          enter={pop(t, 3.1) * (1 - ease(t, 5.06, 5.52))}
        >
          {tall ? "Give a pat." : "Give\na pat."}
        </Type>
      ) : null}
      {t > 5.27 ? (
        <Type
          name="Yarn toss"
          x={w * 0.5}
          y={h * (tall ? 0.245 : 0.206)}
          size={tall ? 133 : 153}
          stroke={milk}
          lift="#193a4d42"
          rot={2}
          enter={pop(t, 5.44) * (1 - ease(t, 8.72, 9.15))}
        >
          {tall ? "Toss the\nyarn." : "Toss the yarn."}
        </Type>
      ) : null}
      {t < 3.35 ? (
        <Pet
          id="midnight"
          x={x}
          floor={floor}
          size={size}
          age={0}
          pose={chase.pose}
        />
      ) : (
        <Pet
          id="midnight"
          x={x}
          floor={floor}
          size={size}
          act={isPat ? "pat" : isHit ? "swat" : "idle"}
          age={isPat ? t - 3.58 : isHit ? t - 7.85 : t - 3.35}
          angle={side}
          reach={[16, -12]}
          pose={{
            time: t,
            gazeX: look,
            gazeY:
              t > 6.3 ? ((ballY - floor + size * 0.5) / size) * 0.42 : -0.28,
            tilt: isPat ? 0.075 * Math.sin(9 * t) : 0.03 * Math.sin(t * 3),
            sit: 1 - 0.93 * (ease(t, 7.57, 7.89) - ease(t, 8.24, 8.62)),
          }}
        />
      )}
      {t > 5.5 ? (
        <>
          <div
            style={{
              ...center(ballX, parkY + radius * 0.96),
              width: radius * 2.3,
              height: radius * 0.38,
              scale: ballIn,
              background:
                "radial-gradient(ellipse closest-side,#39143149,transparent)",
            }}
          />
          <Yarn
            x={ballX}
            y={ballY}
            r={radius * Math.max(0.001, ballIn)}
            tailAngle={
              -156 + 159 * ease(t, 8.02, 8.75) + 65 * ease(t, 8.84, 9.45)
            }
            spin={-throwing * 285 + bat * 364}
          />
        </>
      ) : null}
      <Burst
        age={t - 3.59}
        x={x}
        y={fingerY - 84}
        r={208}
        palette={[milk, rose, lemon]}
        count={7}
      />
      <Burst
        age={t - 8}
        x={strikeX - radius * 0.83}
        y={strikeY}
        r={232}
        count={11}
        palette={[milk, lemon, ink]}
      />
      <Pointer
        x={pointerX}
        y={pointerY}
        size={112}
        hand={t > 3.36 && t < 6.82}
        rotate={t < 3.35 ? 20 * lead : 13 * Math.sin(3 * t)}
        click={t < 5 ? t - 3.58 : t - 6.75}
      />
    </Plate>
  );
}
