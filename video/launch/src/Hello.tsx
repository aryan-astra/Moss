import { AbsoluteFill } from "remotion";
import {
  Plate,
  Bloom,
  Brand,
  Burst,
  Dots,
  Heart,
  Pointer,
  Radiate,
  Spark,
  Type,
  center,
  ink,
  lemon,
  melon,
  milk,
  rose,
  sans,
} from "./Art";
import { Portrait } from "./Pet";
import { beat, clamp, ease, keys, lerp, line, pop, useStage } from "./movement";

export function Hello() {
  const { w, h, t, tall } = useStage();
  const reveal = ease(t, 2.45, 3.26);
  const camera = lerp(tall ? 72 : 106, tall ? 17.9 : 18.8, reveal);
  const x = lerp(0.5 * w, tall ? 0.5 * w : 0.734 * w, reveal);
  const y = lerp(
    h * 0.47 + 19.6 * (tall ? 72 : 106),
    h * (tall ? 0.812 : 0.79),
    reveal,
  );
  const back = clamp((t - 2.79) * 4.7);
  const look = keys(
    t,
    [
      0, 0.12, 0.47, 0.68, 1.17, 1.38, 1.71, 1.94, 2.45, 3.3, 4, 4.6, 5.65,
      6.15,
    ],
    [0, 0, -0.98, -0.98, -0.98, 0.85, 0.85, 0, -0.5, 0, 0, -0.94, -0.94, 0.5],
  );
  const blink = Math.max(
    beat(t, 0.43, 0.17),
    beat(t, 1.67, 0.18),
    beat(t, 2.88, 0.21),
    beat(t, 5.33, 0.16),
  );
  const arrowX =
    w *
    keys(
      t,
      [
        0, 0.14, 0.54, 0.95, 1.34, 1.75, 2.48, 3.32, 3.84, 4.43, 5.15, 5.9,
        6.48,
      ],
      [
        -0.13,
        -0.13,
        0.13,
        0.14,
        0.83,
        0.85,
        0.63,
        tall ? 0.79 : 0.86,
        tall ? 0.76 : 0.86,
        tall ? 0.29 : 0.587,
        tall ? 0.29 : 0.587,
        tall ? 0.77 : 0.882,
        1.15,
      ],
    );
  const arrowY =
    h *
    keys(
      t,
      [0, 0.54, 1.3, 1.81, 2.32, 3.29, 3.89, 4.5, 5.1, 5.84, 6.48],
      [
        0.58,
        0.32,
        0.65,
        0.33,
        0.25,
        tall ? 0.57 : 0.26,
        tall ? 0.59 : 0.26,
        tall ? 0.58 : 0.515,
        tall ? 0.55 : 0.45,
        tall ? 0.61 : 0.35,
        0.72,
      ],
    );
  return (
    <Plate color="#050508">
      <AbsoluteFill style={{ background: lemon, opacity: back }}>
        <Radiate
          x={x}
          y={h * (tall ? 0.64 : 0.56)}
          color="#ffef985c"
          spin={t * 3}
        />
        <Dots time={t} />
        {[
          [0.043, 0.85, 222, melon],
          [0.94, 0.95, 327, milk],
          [0.07, 0.078, 140, milk],
          [0.96, 0.13, 142, rose],
        ].map(([a, b, s, c], i) => (
          <Bloom
            key={i}
            x={+a * w}
            y={+b * h}
            size={+s * pop(t, 2.92 + i * 0.08)}
            color={String(c)}
            core={i % 2 ? melon : milk}
            angle={t * 11 * (i % 2 ? 1 : -1)}
          />
        ))}
        <div
          style={{
            ...center(x, y + 50),
            width: camera * 33,
            height: camera * 4,
            borderRadius: "50%",
            background: "#9551223b",
          }}
        />
      </AbsoluteFill>
      <Portrait
        id="midnight"
        age={t > 3.61 ? t - 3.61 : t}
        act={t > 3.61 && t < 5.06 ? "wave" : "idle"}
        x={x}
        floor={y}
        size={camera * 40}
        pose={{
          time: t,
          blink,
          tilt:
            0.032 * Math.sin(3 * t) +
            0.11 * beat(t, 1.77, 0.8) -
            0.1 * beat(t, 4.6, 0.65),
          gazeX: look,
          gazeY: lerp(-0.4, 0.21, reveal),
          facing: Math.PI / 2 - look * 0.17,
        }}
      />
      {t > 2.92 ? (
        <>
          <Brand
            x={w * (tall ? 0.5 : 0.318)}
            y={h * (tall ? 0.256 : 0.425)}
            size={tall ? 345 : 365}
            age={t - 3.02}
          />
          <Type
            name="The invitation"
            x={w * (tall ? 0.5 : 0.32)}
            y={h * (tall ? 0.383 : 0.655)}
            size={tall ? 68 : 65}
            face={sans}
            tracking={-0.045}
            weight={720}
            enter={pop(t, 3.35, 0.5)}
          >
            A pet for your cursor.
          </Type>
          <Burst
            age={t - 3.21}
            x={x}
            y={y - camera * 18}
            r={565}
            palette={[milk, melon, ink]}
            count={16}
          />
          <Spark
            x={w * (tall ? 0.159 : 0.56)}
            y={h * (tall ? 0.47 : 0.23)}
            size={95 * pop(t, 3.6) * (1 + 0.16 * Math.cos(t * 4))}
            angle={18 + t * 8}
          />
          <Spark
            x={w * (tall ? 0.84 : 0.893)}
            y={h * (tall ? 0.689 : 0.6)}
            size={68 * pop(t, 3.25)}
            color={milk}
            angle={t * 12}
          />
          <Heart
            x={w * (tall ? 0.29 : 0.583)}
            y={h * (tall ? 0.51 : 0.39) - 24 * Math.sin(t * 4)}
            size={95 * beat(t, 4.22, 1.25)}
            rot={-18}
            fill={melon}
          />
        </>
      ) : null}
      <Pointer
        x={arrowX}
        y={arrowY}
        rotate={-12 + 13 * Math.sin(t * 4)}
        click={t - 2.49}
        size={lerp(145, 112, reveal)}
      />
    </Plate>
  );
}

export function Iris({
  at,
  duration,
  color,
  reverse = false,
}: {
  at: number;
  duration: number;
  color: string;
  reverse?: boolean;
}) {
  const { t, w, h } = useStage();
  const p = line(t, at, at + duration);
  if (p === 0 || p === 1) return null;
  const r = 1.22 * Math.max(w, h);
  return (
    <div
      style={{
        ...center(
          w * lerp(reverse ? 1.75 : -0.75, reverse ? -0.75 : 1.75, p),
          h / 2,
        ),
        width: r,
        height: r,
        background: color,
        borderRadius: "50%",
      }}
    />
  );
}
