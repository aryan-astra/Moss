import { useLayoutEffect, useRef } from "react";
import { drawCompanion, petNames } from "getmoss/art/companions.js";
import {
  Bloom,
  Burst,
  Plate,
  Type,
  ink,
  milk,
  melon,
  lemon,
  sea,
  iris,
  rose,
} from "./Art";
import { beat, ease, FRONT, noise, perform, pop, useStage } from "./movement";

// The entire roster shares one drawing surface. Each resident still
// keeps a unique phase, stance and timing offset within the wave.
export function Cast() {
  const { w, h, t, tall } = useStage();
  const ref = useRef<HTMLCanvasElement>(null);
  const cols = tall ? 5 : 10,
    rows = 40 / cols;
  const margin = tall ? 54 : 69;
  const band = tall ? 234 : 208;
  const cw = (w - margin * 2) / cols,
    ch = (h - band - (tall ? 223 : 100)) / rows;
  useLayoutEffect(() => {
    const ctx = ref.current!.getContext("2d")!;
    ctx.clearRect(0, 0, w, h);
    petNames.forEach((pet, i) => {
      const col = i % cols,
        row = Math.floor(i / cols);
      const delay =
        0.27 +
        Math.abs(row - (rows - 1) / 2) * 0.13 +
        Math.abs(col - (cols - 1) / 2) * 0.155;
      const age = t - delay;
      if (age < 0) return;
      const bounce = beat(t, 1.61 + col * 0.083 + row * 0.035, 0.53);
      const s =
        pop(t, delay, 0.472) *
        (1 - 0.98 * ease(t, 3.22 + 0.07 * noise(i), 3.5));
      const size = s * Math.min(ch, cw) * 0.84;
      const x = margin + (col + 0.5) * cw,
        y =
          (tall ? 112 : 50) +
          (row + 0.5) * ch +
          (row >= rows / 2 ? band : 0) +
          0.371 * size -
          22 * bounce;
      const pose = perform({
        age: age + noise(i + 18),
        act: i % 4 === 2 ? "wave" : i % 4 === 3 ? "dance" : "idle",
        angle: FRONT + (col - cols * 0.5) * -0.105,
        pose: {
          tilt: 0.065 * Math.sin(t * 6 + i),
          gazeX: Math.sin(t * 3 + i) * 0.54,
        },
      });
      ctx.save();
      ctx.translate(x, y);
      ctx.scale(size / 40, size / 40);
      ctx.fillStyle = "#172b3916";
      ctx.beginPath();
      ctx.ellipse(0, 1, 15, 2.28, 0, 0, 2 * Math.PI);
      ctx.fill();
      drawCompanion(
        ctx,
        pose,
        pet,
        i % 5 === 1 || i % 7 === 0 ? "anime" : "original",
      );
      ctx.restore();
    });
  }, [cols, rows, w, h, band, cw, ch, margin, t, tall]);
  const intro = pop(t, 0, 0.32);
  const zoom =
    intro *
    (1 +
      (tall ? 0.08 : 0.7) * (1 - ease(t, 0.31, 0.94)) +
      0.04 * beat(t, 1.96, 0.31)) *
    (1 - ease(t, 3.25, 3.48));
  return (
    <Plate color={milk}>
      <canvas
        width={w}
        height={h}
        ref={ref}
        style={{ position: "absolute", inset: 0 }}
      />
      <Type
        name="The entire cast"
        x={w / 2}
        y={h / 2 - 5}
        size={tall ? 177 : 202}
        weight={665}
        fill={ink}
        lift={lemon}
        enter={zoom}
      >
        40 pets.
      </Type>
      {([melon, lemon, iris, sea, rose, milk] as string[])
        .slice(0, tall ? 2 : 6)
        .map((c, i) => {
          const d = Math.floor(i / 2);
          const x = w * 0.5 + (i % 2 ? 1 : -1) * (tall ? 409 : 450 + 149 * d);
          return (
            <Bloom
              key={i}
              x={x}
              y={h * 0.5}
              size={
                (tall ? 89 : 117 - d * 15) *
                Math.max(0, pop(t, 0.57 + 0.12 * d)) *
                (1 - ease(t, 3.2, 3.5))
              }
              color={c === milk ? melon : c}
              core={c === lemon ? melon : ink}
              angle={t * 45 * (i % 2 ? -1 : 1)}
            />
          );
        })}
      <Burst
        age={t - 0.03}
        x={w * 0.5}
        y={h * 0.5}
        r={590}
        count={19}
        palette={[lemon, melon, iris, sea]}
      />
    </Plate>
  );
}
